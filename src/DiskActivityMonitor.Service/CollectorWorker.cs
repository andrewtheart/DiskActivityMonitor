using System.Diagnostics;
using DiskActivityMonitor.Core;
using DiskActivityMonitor.Core.Alerts;
using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Localization;
using DiskActivityMonitor.Core.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DiskActivityMonitor.Service;

/// <summary>
/// Long-running collector. Samples physical-disk and per-process I/O counters on a fixed
/// interval, aggregates them into one-minute buckets, persists them to SQLite, and evaluates
/// alert rules. Designed to run as a Windows Service or a foreground console process.
/// </summary>
public sealed class CollectorWorker : BackgroundService
{
    private readonly ILogger<CollectorWorker> _log;
    private readonly MonitorRepository _repo;
    private readonly ConfigStore _configStore;

    private readonly DiskPerformanceSampler _diskSampler = new();
    private IProcessIoReader _procReader = new ProcessIoReader();
    private readonly AlertEngine _alertEngine;
    private readonly IDiskControllerErrorReader _controllerErrorReader;
    private readonly Func<ILogger<CollectorWorker>, IProcessIoReader?> _etwFactory;
    private readonly Func<IProcessIoReader> _fallbackFactory;
    private DateTime? _lastEtwRestartUtc;

    // Attribution status and fallback alert not yet written; a failed write is retried each sample.
    private (DateTime SinceUtc, string? Interruption)? _pendingAttribution;
    private (DateTime SwitchedUtc, DateTime StoppedUtc, string Reason)? _pendingFallbackAlert;
    private bool _attributionWriteFailing;

    // I/O taken during recovery (what a stopped reader had counted, and its replacement's first sample),
    // held until the sample's minute flush is done so it lands in the same minute as the rest of the sample.
    private readonly Dictionary<string, (long Read, long Write)> _recoveredProcDeltas = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Process, string Path), (long Read, long Write)> _recoveredFileDeltas = new(FileTargetKeyComparer.Instance);
    private DateTime _recoveredMinuteUtc;

    /// <summary>
    /// An ETW session that stops again within this long of being restarted is not restarted again:
    /// the collector switches to the Win32 counters until the service restarts.
    /// </summary>
    internal static readonly TimeSpan EtwRestartWindow = TimeSpan.FromHours(1);

    private readonly Dictionary<string, (long Read, long Write)> _diskAccum = new();
    private readonly Dictionary<string, (long Read, long Write)> _procAccum = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Process, string Path), (long Read, long Write)> _fileAccum = new(FileTargetKeyComparer.Instance);

    // Attached disks that went unmeasured in at least one sampling interval of the current minute,
    // with the latest reason; and how many flushed minutes in a row each has gone unmeasured.
    private readonly Dictionary<string, string> _diskGaps = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _diskGapStreaks = new(StringComparer.Ordinal);

    // Drives every sampling interval should read: the latest scan's drives, plus drives that a failed
    // or partly unresolved scan could not account for. Before the first scan succeeds, these are the
    // drives the database last recorded as attached. A drive missing from this set is not expected.
    private Dictionary<string, DiskInfo> _expectedDisks = new(StringComparer.Ordinal);

    /// <summary>Consecutive unmeasured minutes before a disk's counter outage is logged.</summary>
    internal const int SustainedDiskGapMinutes = 2;

    private DateTime _currentMinuteUtc;
    private DateTime _lastPruneUtc = DateTime.MinValue;
    private DateTime _lastDiskScanUtc = DateTime.MinValue;
    private DateTime _lastCheckpointUtc = DateTime.MinValue;
    private List<DiskInfo> _disks = new();
    // Windows disk number (the counter instance's leading token) -> persistent drive id, from the latest scan.
    private Dictionary<string, string> _diskIdsByNumber = new(StringComparer.Ordinal);
    private bool _diskRescanPending;

    public CollectorWorker(ILogger<CollectorWorker> log, ConfigStore configStore, MonitorRepository repo)
        : this(log, configStore, repo, new DiskControllerErrorReader(), EtwProcessIoReader.TryStart)
    {
    }

    internal CollectorWorker(
        ILogger<CollectorWorker> log,
        ConfigStore configStore,
        MonitorRepository repo,
        IDiskControllerErrorReader controllerErrorReader,
        Func<ILogger<CollectorWorker>, IProcessIoReader?>? etwFactory = null,
        Func<IProcessIoReader>? fallbackFactory = null)
    {
        _log = log;
        _configStore = configStore;
        _repo = repo;
        _controllerErrorReader = controllerErrorReader;
        _etwFactory = etwFactory ?? (_ => null);
        _fallbackFactory = fallbackFactory ?? (() => new ProcessIoReader());
        _alertEngine = new AlertEngine(repo);
    }

    /// <summary>The reader currently attributing I/O to processes.</summary>
    internal IProcessIoReader ProcessReader => _procReader;

    /// <summary>The clock for process-attribution recovery and its alert (tests replace it).</summary>
    internal Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            _repo.EnsureSchema();
            _configStore.StartWatching();
            ExpectDisksFromLastRun();
            RescanDisks();
            _log.LogInformation("Disk Activity Monitor collector started. Tracking {Count} disk(s); data at {Db}.",
                _configStore.Current.MonitoredDisks(_disks).Count, Paths.DatabasePath);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Fatal error during collector startup.");
            throw;
        }

        // Prefer accurate ETW-based per-process file-write attribution; fall back to the Win32
        // I/O counters (an upper bound that mixes pipe/device I/O) when ETW is unavailable.
        var etw = _etwFactory(_log);
        if (etw is not null)
            _procReader = etw;
        _procReader.IgnoreVolumes(UnmonitoredVolumes(_configStore.Current));
        _log.LogInformation("Per-process I/O attribution: {Mode}.", _procReader.Description);
        PublishProcessAttribution(DateTime.UtcNow, interruption: null);

        // Surface already-active conditions (including historical Disk event 11 errors)
        // immediately after startup instead of waiting for the first minute rollover.
        RunStartupMonitoring(DateTime.UtcNow);

        var sw = Stopwatch.StartNew();
        while (!stoppingToken.IsCancellationRequested)
        {
            var cfg = _configStore.Current;
            var interval = TimeSpan.FromSeconds(Math.Clamp(cfg.SampleIntervalSeconds, 1, 60));
            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                // The interval is measured after any reader recovery, so the disk counters, which
                // average over the time since their previous read, are scaled by the same span.
                RunSample(() =>
                {
                    double elapsed = sw.Elapsed.TotalSeconds;
                    sw.Restart();
                    return elapsed;
                }, cfg);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error during sampling iteration.");
            }
        }

        // Flush whatever is pending so we do not lose the final partial minute.
        FlushOnShutdown();

        // Final checkpoint so the database is left fully consolidated on disk.
        try { _repo.Checkpoint(); }
        catch (Exception ex) { _log.LogWarning(ex, "Error checkpointing the WAL on shutdown."); }

        _diskSampler.Dispose();
        _procReader.Dispose();
        _log.LogInformation("Disk Activity Monitor collector stopped.");
    }

    internal void SampleOnce(double elapsedSeconds, AppConfig cfg) => RunSample(() => elapsedSeconds, cfg);

    /// <summary>
    /// Replaces a stopped process reader first, so a database write that keeps failing later in the
    /// sample can never keep a dead ETW session in place. Only then takes the interval's length from
    /// <paramref name="takeElapsedSeconds"/>, so the time recovery took is inside the interval the disk
    /// counters average over. Pending attribution writes are retried whatever happens.
    /// </summary>
    internal void RunSample(Func<double> takeElapsedSeconds, AppConfig cfg)
    {
        ReplaceStoppedProcessReader(cfg);
        try
        {
            SampleIntervalCounters(takeElapsedSeconds(), cfg);
        }
        finally
        {
            PublishPendingProcessAttribution(cfg);
        }
    }

    private void SampleIntervalCounters(double elapsedSeconds, AppConfig cfg)
    {
        var nowUtc = DateTime.UtcNow;
        var minuteUtc = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, 0, DateTimeKind.Utc);

        if (_currentMinuteUtc == default)
            _currentMinuteUtc = minuteUtc;

        // Minute rolled over -> persist the completed bucket and run periodic maintenance.
        if (minuteUtc != _currentMinuteUtc)
        {
            FlushBuckets(cfg, _currentMinuteUtc);
            _currentMinuteUtc = minuteUtc;
            RunPeriodicTasks(cfg, nowUtc);
        }

        // Accumulate this interval's bytes.
        var failedNumbers = new List<string>();
        var diskDeltas = MapToDiskIds(_diskSampler.SampleBytes(elapsedSeconds, failedNumbers));
        ForgetFailedDiskNumbers(failedNumbers);
        ProcessDiskDeltas(nowUtc, elapsedSeconds, diskDeltas, cfg);

        // I/O taken during recovery belongs to this sample's minute, like the rest of the sample.
        AddRecoveredProcessIo();

        ConfigureProcessReader(cfg);
        AccumulateProcessDeltas(_procReader, _procAccum, _fileAccum);
    }

    private void ConfigureProcessReader(AppConfig cfg)
    {
        _procReader.ConfigureFileTargets(cfg.TrackFileTargets, cfg.FileTargetTrackingLimit);
        _procReader.IgnoreVolumes(UnmonitoredVolumes(cfg));
    }

    /// <summary>Reads which disks hold each drive letter (tests replace it).</summary>
    internal Func<IReadOnlyDictionary<string, int[]>> ReadVolumeDisks { get; set; } = VolumeDisks.Read;

    /// <summary>
    /// The drive letters found only on drives that are not monitored. A volume that also spans a
    /// monitored drive is still counted.
    /// </summary>
    internal IReadOnlyCollection<string> UnmonitoredVolumes(AppConfig cfg)
    {
        var unmonitored = _disks.Where(disk => !cfg.IsDiskMonitored(disk)).Select(disk => disk.DeviceNumber).ToHashSet();
        return unmonitored.Count == 0
            ? []
            : ReadVolumeDisks()
                .Where(volume => volume.Value.All(number => unmonitored.Contains(number)))
                .Select(volume => volume.Key)
                .ToList();
    }

    /// <summary>Writes the final partial minute, including I/O a failed last sample left staged.</summary>
    internal void FlushOnShutdown()
    {
        try
        {
            var cfg = _configStore.Current;
            bool recovered = _recoveredProcDeltas.Count > 0 || _recoveredFileDeltas.Count > 0;
            if (recovered && _currentMinuteUtc != _recoveredMinuteUtc)
            {
                // A failed sample never flushed the older minute: write it first, without the I/O
                // recovery took, which belongs to the minute the recovery happened in.
                FlushBuckets(cfg, _currentMinuteUtc);
                _currentMinuteUtc = _recoveredMinuteUtc;
                // Every sample in that minute failed at the flush, before reading any disk counter.
                foreach (string diskId in _expectedDisks.Keys)
                    _diskGaps[diskId] = "the collector stopped before it read the disk counters in this minute";
            }
            AddRecoveredProcessIo();
            FlushBuckets(cfg, _currentMinuteUtc);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Error flushing buckets on shutdown.");
        }
    }

    private void AddRecoveredProcessIo()
    {
        foreach (var (name, bytes) in _recoveredProcDeltas)
            Accumulate(_procAccum, name, bytes.Read, bytes.Write);
        _recoveredProcDeltas.Clear();
        foreach (var (key, bytes) in _recoveredFileDeltas)
        {
            _fileAccum.TryGetValue(key, out var cur);
            _fileAccum[key] = (cur.Read + bytes.Read, cur.Write + bytes.Write);
        }
        _recoveredFileDeltas.Clear();
    }

    private static void AccumulateProcessDeltas(
        IProcessIoReader reader,
        Dictionary<string, (long Read, long Write)> processes,
        Dictionary<(string Process, string Path), (long Read, long Write)> files)
    {
        foreach (var (name, bytes) in reader.SampleDeltas())
            Accumulate(processes, name, bytes.Read, bytes.Write);

        foreach (var delta in reader.SampleFileTargetDeltas())
        {
            var key = (delta.ProcessName, delta.Path);
            files.TryGetValue(key, out var cur);
            files[key] = (cur.Read + delta.Read, cur.Write + delta.Write);
        }
    }

    /// <summary>
    /// When the process reader has stopped on its own (the ETW session died), keeps what it had
    /// already counted, logs the failure, and restarts ETW. If ETW cannot start, or stopped again
    /// within <see cref="EtwRestartWindow"/> of its last restart, switches to the Win32 counters
    /// for the rest of the service's run and raises an alert. The new mode, and when process I/O
    /// went unrecorded (from the reader's own stop time until the replacement was ready, both read
    /// from <see cref="UtcNow"/>'s clock), is published for the tray and CLI either way.
    /// </summary>
    internal void ReplaceStoppedProcessReader(AppConfig cfg)
    {
        if (_procReader.Failure is not ProcessIoReaderFailure failure)
            return;

        DateTime detectedUtc = UtcNow();
        _recoveredMinuteUtc = new DateTime(detectedUtc.Year, detectedUtc.Month, detectedUtc.Day, detectedUtc.Hour, detectedUtc.Minute, 0, DateTimeKind.Utc);
        IProcessIoReader stopped = _procReader;
        try { AccumulateProcessDeltas(stopped, _recoveredProcDeltas, _recoveredFileDeltas); }
        catch (Exception ex) { _log.LogWarning(ex, "Could not read the I/O counted before per-process attribution stopped."); }
        try { stopped.Dispose(); }
        catch (Exception ex) { _log.LogWarning(ex, "Error disposing the stopped per-process I/O reader."); }

        string reason = $"{failure.Error.GetType().Name}: {failure.Error.Message}";
        string stoppedAt = FormatEventTime(failure.StoppedUtc);
        _log.LogError(failure.Error,
            "Per-process I/O attribution ({Mode}) stopped unexpectedly at {Stopped}: {Reason}. Process I/O from then until it is replaced is not recorded.",
            stopped.Description, stoppedAt, reason);

        bool mayRestart = _lastEtwRestartUtc is not DateTime lastRestart || detectedUtc - lastRestart >= EtwRestartWindow;
        IProcessIoReader? restarted = null;
        if (mayRestart)
        {
            _lastEtwRestartUtc = detectedUtc;
            try { restarted = _etwFactory(_log); }
            catch (Exception ex) { _log.LogWarning(ex, "Could not restart the ETW kernel I/O session."); }
        }

        if (restarted is not null)
        {
            _procReader = restarted;
            DateTime restartedUtc = UtcNow();
            StartReplacementReader(cfg);
            string restartedAt = FormatEventTime(restartedUtc);
            _log.LogWarning("Restarted per-process I/O attribution at {Restarted}: {Mode}.", restartedAt, _procReader.Description);
            PublishProcessAttribution(restartedUtc,
                InAlertLanguage(cfg, () => CoreText.F("Service_InterruptionRestarted", stoppedAt, reason, restartedAt)), cfg);
            return;
        }

        _procReader = _fallbackFactory();
        DateTime switchedUtc = UtcNow();
        StartReplacementReader(cfg);
        string switchedAt = FormatEventTime(switchedUtc);
        string why = mayRestart ? "the ETW session could not be restarted" : "it stopped again within an hour of a restart";
        _log.LogWarning(
            "Per-process I/O attribution switched to {Mode} at {Switched} because {Why}. It stays on this fallback, without per-file attribution, until the service restarts.",
            _procReader.Description, switchedAt, why);
        _pendingFallbackAlert = (switchedUtc, failure.StoppedUtc, reason);
        PublishProcessAttribution(switchedUtc,
            InAlertLanguage(cfg, () => mayRestart
                ? CoreText.F("Service_InterruptionRestartFailed", stoppedAt, reason, switchedAt)
                : CoreText.F("Service_InterruptionStoppedAgain", stoppedAt, reason, switchedAt)), cfg);
    }

    private static string FormatEventTime(DateTime utc) => LocalTimeDisplay.FormatUtcWithZone(utc, "MMM d, h:mm:ss tt");

    /// <summary>
    /// Builds text that is stored for the tray and CLI in the language the tray user chose
    /// (<see cref="AppConfig.AlertLanguage"/>), like the alerts, restoring the thread's language after.
    /// </summary>
    private static string InAlertLanguage(AppConfig cfg, Func<string> build)
    {
        using var language = UiCultureScope.Enter(AppLanguages.Find(cfg.AlertLanguage));
        return build();
    }

    /// <summary>
    /// Turns on the replacement reader's file tracking and takes its first sample (the Win32 reader's
    /// baseline) at once, before any database write that could stall, so no I/O is lost meanwhile.
    /// </summary>
    private void StartReplacementReader(AppConfig cfg)
    {
        try
        {
            ConfigureProcessReader(cfg);
            AccumulateProcessDeltas(_procReader, _recoveredProcDeltas, _recoveredFileDeltas);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not take the first sample from the replacement per-process I/O reader.");
        }
    }

    private void PublishProcessAttribution(DateTime sinceUtc, string? interruption, AppConfig? cfg = null)
    {
        _pendingAttribution = (sinceUtc, interruption);
        PublishPendingProcessAttribution(cfg ?? _configStore.Current);
    }

    /// <summary>
    /// Writes the attribution status and fallback alert that are still pending. A write that fails
    /// (the database is busy, say) is retried on the next sample, so the status never stays stale.
    /// </summary>
    internal void PublishPendingProcessAttribution(AppConfig cfg)
    {
        try
        {
            if (_pendingAttribution is { } status)
            {
                string mode = _procReader.Description;
                _repo.SetProcessAttribution(mode, status.SinceUtc, status.Interruption);
                _pendingAttribution = null;
            }
            if (_pendingFallbackAlert is { } alert)
            {
                // Snoozes and cooldown apply as of now, when the alert is raised, not as of the switch.
                _alertEngine.ReportProcessAttributionFallback(cfg, UtcNow(), alert.SwitchedUtc, alert.StoppedUtc, alert.Reason);
                _pendingFallbackAlert = null;
            }
            _attributionWriteFailing = false;
        }
        catch (Exception ex)
        {
            if (!_attributionWriteFailing)
                _log.LogWarning(ex, "Could not record the per-process I/O attribution change; retrying on the next sample.");
            _attributionWriteFailing = true;
        }
    }

    internal void ProcessDiskDeltas(
        DateTime timestampUtc,
        double elapsedSeconds,
        IReadOnlyDictionary<string, (long Read, long Write)> diskDeltas,
        AppConfig cfg)
    {
        // The reading of a drive that is not monitored is not used, which makes its minute unmeasured rather than idle.
        var monitored = diskDeltas
            .Where(delta => IsMonitored(delta.Key, cfg))
            .ToDictionary(delta => delta.Key, delta => delta.Value);
        foreach (var (diskId, bytes) in monitored)
            Accumulate(_diskAccum, diskId, bytes.Read, bytes.Write);
        NoteUnmeasuredDisks(elapsedSeconds, monitored);
        RecordLiveDiskSamples(timestampUtc, elapsedSeconds, monitored, cfg);
    }

    /// <summary>As <see cref="AppConfig.IsDiskMonitored(DiskInfo)"/>, for a drive at hand by its id only.</summary>
    private bool IsMonitored(string diskId, AppConfig cfg)
        => _expectedDisks.TryGetValue(diskId, out DiskInfo? disk)
            ? cfg.IsDiskMonitored(disk)
            : cfg.DiskMonitoring.GetValueOrDefault(diskId, true);

    /// <summary>
    /// An expected disk without a reading for this interval was not measured: its counters failed or
    /// are not bound, or no scan has matched it to a disk number. Its minute becomes a gap minute, so
    /// the missing reading is not counted as an idle disk.
    /// </summary>
    internal void NoteUnmeasuredDisks(double elapsedSeconds, IReadOnlyDictionary<string, (long Read, long Write)> diskDeltas)
    {
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0)
            return;
        foreach (var disk in _expectedDisks.Values)
            if (!diskDeltas.ContainsKey(disk.DiskId))
                _diskGaps[disk.DiskId] = DescribeUnmeasured(disk);
    }

    private string DescribeUnmeasured(DiskInfo disk)
    {
        if (!_disks.Any(attached => attached.DiskId == disk.DiskId))
            return "no successful disk scan has matched the drive to a Windows disk number";
        if (disk.DeviceNumber is not int deviceNumber)
            return "the last disk scan failed, so no counter is matched to the drive";
        string number = deviceNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return _diskSampler.GetCounterError(number) is string error
            ? $"Windows disk {number}: {error}"
            : $"no counter reading was returned for Windows disk {number}";
    }

    /// <summary>
    /// Until a scan accounts for them, expects the drives the collector was expecting when it last ran:
    /// those recorded as attached, and those with a reading or a gap in the latest recorded minute (a
    /// scan that could not identify a drive clears its attached flag but still records its gaps). A
    /// scan that fails after a restart therefore leaves them unmeasured rather than untracked.
    /// </summary>
    internal void ExpectDisksFromLastRun()
    {
        try
        {
            HashSet<string> lastMinute = _repo.GetDisksExpectedInLatestMinute();
            foreach (var disk in _repo.GetDisks().Where(disk => disk.IsAttached || lastMinute.Contains(disk.DiskId)))
                _expectedDisks[disk.DiskId] = disk;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not read the drives the collector expected when it last ran.");
        }
    }

    /// <summary>
    /// Re-keys per-disk-number counter deltas by persistent drive id. A number the latest scan did
    /// not bind to a drive is dropped: Windows may have given it to a different drive.
    /// </summary>
    internal Dictionary<string, (long Read, long Write)> MapToDiskIds(
        IReadOnlyDictionary<string, (long Read, long Write)> deltasByNumber)
    {
        var result = new Dictionary<string, (long Read, long Write)>();
        foreach (var (number, bytes) in deltasByNumber)
            if (_diskIdsByNumber.TryGetValue(number, out var diskId))
                result[diskId] = bytes;
        return result;
    }

    /// <summary>
    /// Stops sampling disk numbers whose counters failed until the next scan rebinds them: the disk
    /// left, and its number may come back as a different drive with the same counter instance name.
    /// </summary>
    internal void ForgetFailedDiskNumbers(IReadOnlyCollection<string> numbers)
    {
        if (numbers.Count == 0)
            return;
        foreach (string number in numbers)
            _diskIdsByNumber.Remove(number);
        _diskRescanPending = true;
    }

    internal void FlushBuckets(AppConfig cfg, DateTime minuteUtc)
    {
        if (minuteUtc == default)
            return;

        // Gaps before the heartbeat: a minute must never count as monitored for a disk nobody read.
        if (_diskGaps.Count > 0)
            _repo.AddDiskGapMinutes(minuteUtc, _diskGaps.Keys.ToList());
        RecordCollectorHeartbeat(minuteUtc);

        if (_diskAccum.Count > 0)
        {
            var samples = _diskAccum
                .Select(kv => new DiskSample { TimestampUtc = minuteUtc, DiskId = kv.Key, ReadBytes = kv.Value.Read, WriteBytes = kv.Value.Write })
                .ToList();
            _repo.AddDiskSamples(samples);
            _diskAccum.Clear();
        }

        if (_procAccum.Count > 0)
        {
            // Suppress trivial writers to keep the per-process table compact.
            long minBytes = (long)(Math.Max(0, cfg.ProcessMinMbPerMinute) * ByteFormat.MB);
            var samples = _procAccum
                .Where(kv => kv.Value.Write >= minBytes || kv.Value.Read >= minBytes)
                .Select(kv => new ProcessIoSample { TimestampUtc = minuteUtc, ProcessName = kv.Key, ReadBytes = kv.Value.Read, WriteBytes = kv.Value.Write })
                .ToList();
            _repo.AddProcessSamples(samples);
            _procAccum.Clear();
        }

        if (_fileAccum.Count > 0)
        {
            var fileSamples = SelectFileTargets(_fileAccum, minuteUtc, cfg);
            if (fileSamples.Count > 0)
                _repo.AddProcessFileSamples(fileSamples);
            _fileAccum.Clear();
        }

        // Only once the whole minute is stored: a flush that failed is retried for the same minute,
        // and must not count its gaps twice or take their absence on the retry for a recovery.
        ReportDiskGaps(cfg);
    }
    /// aggregate row, so the per-file table stays bounded without losing bytes.
    /// </summary>
    internal static List<ProcessFileIoSample> SelectFileTargets(
        IReadOnlyDictionary<(string Process, string Path), (long Read, long Write)> accumulated,
        DateTime minuteUtc,
        AppConfig cfg)
    {
        long minBytes = (long)(Math.Max(0, cfg.FileTargetMinKbPerMinute) * ByteFormat.KB);
        int perProcess = Math.Max(1, cfg.FileTargetsPerProcessPerMinute);
        var samples = new List<ProcessFileIoSample>();

        foreach (var group in accumulated.GroupBy(kv => kv.Key.Process, StringComparer.OrdinalIgnoreCase))
        {
            var listed = group
                .Where(kv => kv.Value.Write >= minBytes || kv.Value.Read >= minBytes)
                .OrderByDescending(kv => kv.Value.Write)
                .ThenByDescending(kv => kv.Value.Read)
                .Take(perProcess)
                .ToList();

            foreach (var kv in listed)
            {
                samples.Add(new ProcessFileIoSample
                {
                    TimestampUtc = minuteUtc,
                    ProcessName = group.Key,
                    Path = kv.Key.Path,
                    Kind = FileTargetNormalizer.Classify(kv.Key.Path),
                    ReadBytes = kv.Value.Read,
                    WriteBytes = kv.Value.Write,
                });
            }

            long otherWrite = group.Sum(kv => kv.Value.Write) - listed.Sum(kv => kv.Value.Write);
            long otherRead = group.Sum(kv => kv.Value.Read) - listed.Sum(kv => kv.Value.Read);
            if (otherWrite > 0 || otherRead > 0)
            {
                samples.Add(new ProcessFileIoSample
                {
                    TimestampUtc = minuteUtc,
                    ProcessName = group.Key,
                    Path = FileTargetNormalizer.OtherFilesPath,
                    Kind = FileTargetKind.Other,
                    ReadBytes = otherRead,
                    WriteBytes = otherWrite,
                });
            }
        }

        return samples;
    }

    internal void RecordCollectorHeartbeat(DateTime minuteUtc)
        => _repo.AddCollectorHeartbeat(minuteUtc);

    /// <summary>
    /// Logs a disk whose readings have been missing for <see cref="SustainedDiskGapMinutes"/> flushed
    /// minutes in a row, and again when its readings resume, then starts the next minute's gaps. A
    /// drive that is not monitored is unmeasured on purpose, so it is not reported.
    /// </summary>
    private void ReportDiskGaps(AppConfig cfg)
    {
        foreach (var (diskId, reason) in _diskGaps)
        {
            if (!IsMonitored(diskId, cfg))
            {
                _diskGapStreaks.Remove(diskId);
                continue;
            }
            int minutes = _diskGapStreaks.GetValueOrDefault(diskId) + 1;
            _diskGapStreaks[diskId] = minutes;
            if (minutes == SustainedDiskGapMinutes)
                _log.LogWarning(
                    "Disk {DiskId} ({Disk}) has returned no physical-disk counter readings for {Minutes} minutes: {Reason}. Until readings resume, these minutes are left out of its monitoring coverage and write rate instead of being counted as idle.",
                    diskId, DiskLabel(diskId), minutes, reason);
        }

        foreach (string diskId in _diskGapStreaks.Keys.Where(id => !_diskGaps.ContainsKey(id)).ToList())
        {
            int minutes = _diskGapStreaks[diskId];
            _diskGapStreaks.Remove(diskId);
            if (minutes < SustainedDiskGapMinutes)
                continue;
            // Warning, like the outage it ends: the service's event log records only warnings and up.
            if (_expectedDisks.ContainsKey(diskId))
                _log.LogWarning("Physical-disk counter readings for disk {DiskId} ({Disk}) resumed after {Minutes} unmeasured minutes.",
                    diskId, DiskLabel(diskId), minutes);
            else
                _log.LogWarning("Disk {DiskId} is no longer attached; it went unmeasured for {Minutes} minutes before it left.",
                    diskId, minutes);
        }

        _diskGaps.Clear();
    }

    private string DiskLabel(string diskId)
        => _expectedDisks.GetValueOrDefault(diskId)?.DisplayName ?? diskId;

    internal void RecordLiveDiskSamples(
        DateTime timestampUtc,
        double elapsedSeconds,
        IReadOnlyDictionary<string, (long Read, long Write)> deltas,
        AppConfig cfg)
    {
        if (deltas.Count == 0 || !double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0) return;

        int elapsedMilliseconds = (int)Math.Clamp(Math.Round(elapsedSeconds * 1000), 1, int.MaxValue);
        var samples = deltas.Select(delta => new LiveDiskSample
        {
            TimestampUtc = timestampUtc,
            DiskId = delta.Key,
            ElapsedMilliseconds = elapsedMilliseconds,
            ReadBytes = Math.Max(0, delta.Value.Read),
            WriteBytes = Math.Max(0, delta.Value.Write),
        }).ToList();
        DateTime cutoffUtc = timestampUtc.AddMinutes(-Math.Clamp(cfg.LiveGraphRetentionMinutes, 1, 120));
        _repo.AddLiveDiskSamples(samples, cutoffUtc);
    }

    internal void RunPeriodicTasks(AppConfig cfg, DateTime nowUtc)
    {
        // Re-scan disks every five minutes, and as soon as the set of disks changes, so a drive
        // plugged in under a number another drive just released is identified before its writes
        // are recorded. A failed scan is retried on the next tick.
        if (_diskRescanPending || nowUtc - _lastDiskScanUtc > TimeSpan.FromMinutes(5) || _diskSampler.InstancesChanged())
            RescanDisks();

        // Evaluate alert rules each minute.
        try
        {
            foreach (var alert in _alertEngine.Evaluate(
                _disks,
                cfg,
                nowUtc,
                cfg.HighCoveragePercent))
                _log.LogWarning("ALERT [{Severity}] {Title} - {Message}", alert.Severity, alert.Title, alert.Message);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error evaluating alert rules.");
        }

        // Windows logs Disk event 11 when the storage stack encounters a controller-path error.
        // Count these over a trailing window so repeated USB/SATA cable, power, enclosure, port,
        // or controller instability appears in the same alert pipeline as write/endurance rules.
        MonitorControllerErrors(cfg, nowUtc);

        // Prune old data hourly.
        if (nowUtc - _lastPruneUtc > TimeSpan.FromHours(1))
        {
            try
            {
                int removed = _repo.PruneOlderThan(nowUtc.AddDays(-Math.Max(1, cfg.RetentionDays)));
                removed += _repo.PruneFileTargetsOlderThan(
                    nowUtc.AddDays(-Math.Clamp(cfg.FileTargetRetentionDays, 1, Math.Max(1, cfg.RetentionDays))));
                if (removed > 0)
                    _log.LogInformation("Pruned {Count} expired rows (retention {Days}d).", removed, cfg.RetentionDays);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Error pruning old data.");
            }
            _lastPruneUtc = nowUtc;
        }

        // Checkpoint the WAL every few minutes to keep the -wal file small (connection
        // pooling prevents the automatic checkpoint-on-close from ever truncating it).
        if (nowUtc - _lastCheckpointUtc > TimeSpan.FromMinutes(5))
        {
            try { _repo.Checkpoint(); }
            catch (Exception ex) { _log.LogWarning(ex, "Error checkpointing the WAL."); }
            _lastCheckpointUtc = nowUtc;
        }
    }

    internal void MonitorControllerErrors(AppConfig cfg, DateTime nowUtc)
    {
        if (!cfg.EnableControllerErrorAlerts)
            return;

        try
        {
            int windowDays = Math.Clamp(cfg.ControllerErrorWindowDays, 1, 365);
            var errors = _controllerErrorReader.ReadSince(nowUtc.AddDays(-windowDays));
            foreach (var alert in _alertEngine.EvaluateControllerErrors(_disks, errors, cfg, nowUtc))
                _log.LogWarning("ALERT [{Severity}] {Title} - {Message}", alert.Severity, alert.Title, alert.Message);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Error reading Disk event 11 controller errors from the Windows System log.");
        }
    }

    internal void RunStartupMonitoring(DateTime nowUtc)
        => MonitorControllerErrors(_configStore.Current, nowUtc);

    private void RescanDisks()
        => RescanDisks(() =>
        {
            _diskSampler.Initialize();
            return DiskDetector.BuildDiskMap(_diskSampler.InstanceNames, FindUnmonitoredDiskNumbers);
        });

    /// <summary>
    /// The Windows disk numbers a scan must not ask for SMART data: the drives that are not monitored.
    /// While the user has left any drive out, a drive the scan could not identify may be that one.
    /// </summary>
    internal IReadOnlySet<int> FindUnmonitoredDiskNumbers(IReadOnlyList<DiskInfo> identified)
    {
        var cfg = _configStore.Current;
        var diskIds = _repo.FindDiskIds(identified, cfg.DiskIdentities);
        return identified
            .Where(disk => diskIds.TryGetValue(disk.DeviceNumber!.Value, out string? diskId)
                ? !cfg.IsDiskMonitored(diskId, disk)
                : !disk.MonitoredByDefault || cfg.DiskMonitoring.ContainsValue(false))
            .Select(disk => disk.DeviceNumber!.Value)
            .ToHashSet();
    }

    internal void RescanDisks(Func<IReadOnlyList<DiskInfo>> scan)
    {
        _lastDiskScanUtc = DateTime.UtcNow;
        try
        {
            ApplyDetectedDisks(scan(), DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            // The counters now follow the current disk numbers, which the old binding may not match,
            // and which drive holds which number is unknown until a scan succeeds.
            _diskIdsByNumber = new(StringComparer.Ordinal);
            foreach (var disk in _disks)
                disk.DeviceNumber = null;
            _diskRescanPending = true;
            _log.LogWarning(ex, "Error rescanning disks.");
        }
    }

    /// <summary>
    /// Records a scan's drives under their persistent ids and binds each current disk number to
    /// its drive for sampling. A drive the scan could not resolve is neither sampled nor offered to
    /// the alert rules, and the scan is retried on the next tick. No disks at all means the counters
    /// could not be enumerated, not that every drive is gone.
    /// </summary>
    internal void ApplyDetectedDisks(IReadOnlyList<DiskInfo> detected, DateTime nowUtc)
    {
        if (detected.Count == 0)
            throw new InvalidOperationException("No PhysicalDisk counter instances were found.");

        var registration = _repo.RegisterDetectedDisks(detected, nowUtc, _configStore.Current.DiskIdentities);
        _disks = registration.Attached;
        _diskIdsByNumber = _disks
            .Where(disk => disk.DeviceNumber is not null)
            .ToDictionary(
                disk => disk.DeviceNumber!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                disk => disk.DiskId,
                StringComparer.Ordinal);
        _diskRescanPending = registration.UnresolvedDiskNumbers.Count > 0;

        // A disk number the scan could not resolve may hold a drive that was expected, so keep
        // expecting those drives until a scan accounts for every disk number.
        var expected = new Dictionary<string, DiskInfo>(StringComparer.Ordinal);
        foreach (var disk in _disks)
            expected[disk.DiskId] = disk;
        if (registration.UnresolvedDiskNumbers.Count > 0)
            foreach (var (diskId, disk) in _expectedDisks)
                expected.TryAdd(diskId, disk);
        _expectedDisks = expected;
    }

    private static void Accumulate(Dictionary<string, (long Read, long Write)> map, string key, long read, long write)
    {
        if (map.TryGetValue(key, out var cur))
            map[key] = (cur.Read + read, cur.Write + write);
        else
            map[key] = (read, write);
    }
}
