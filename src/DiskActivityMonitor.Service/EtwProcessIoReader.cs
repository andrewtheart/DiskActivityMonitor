using DiskActivityMonitor.Core.Collection;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;
using Microsoft.Extensions.Logging;

namespace DiskActivityMonitor.Service;

/// <summary>
/// Attributes real per-process I/O by subscribing to the Windows kernel ETW <c>FileIO</c>
/// provider and summing the byte size of each file read/write to the process that issued it.
///
/// This is dramatically more accurate than <see cref="ProcessIoReader"/> for spotting which
/// application is actually writing to disk: kernel file-write events only fire for genuine
/// file-system writes, so named-pipe, device-ioctl, console and other non-disk I/O (which
/// inflate the Win32 GetProcessIoCounters transfer counts) are excluded. Pipe/mailslot
/// pseudo-file writes are filtered out by name as a second line of defence.
/// These are still logical file-I/O requests above the cache/storage stack, not physical device
/// writes. Windows may coalesce, defer or eliminate some requests before they reach a disk.
///
/// Requires the process to run elevated (the Windows Service runs as LocalSystem). When a
/// session cannot be started, <see cref="TryStart"/> returns <c>null</c> and the collector
/// falls back to the API-counter reader. When a running session stops on its own,
/// <see cref="Failure"/> says why, and the collector restarts ETW or falls back.
/// </summary>
public sealed class EtwProcessIoReader : IProcessIoReader
{
    private const string SessionName = "DiskActivityMonitorKernel";

    private readonly EventPump _pump;
    private readonly Action _stopSession;
    private readonly ServiceHostNameResolver _serviceNames = new();
    private readonly object _gate = new();
    private Dictionary<string, (long Read, long Write)> _accum = new(StringComparer.OrdinalIgnoreCase);

    private readonly object _fileGate = new();
    private Dictionary<(string Process, string Path), (long Read, long Write)> _fileAccum = new(FileTargetKeyComparer.Instance);
    private Dictionary<string, string> _volumeMap = [];
    private DateTime _volumeMapReadUtc = DateTime.MinValue;
    private volatile string[] _ignoredVolumes = [];
    private volatile bool _trackFileTargets;
    private volatile int _fileTrackingLimit = 20000;

    public string Description => ProcessIoReaderModes.Stored(ProcessIoReaderModes.EtwKey);

    private EtwProcessIoReader(TraceEventSession session)
        : this(() => session.Source.Process(), session.Dispose, session)
    {
    }

    /// <summary>
    /// Runs <paramref name="process"/> (the session's blocking event loop) on the pump thread, after
    /// enabling <paramref name="session"/>'s kernel file-I/O events when there is one.
    /// <paramref name="stopSession"/> ends that loop on purpose; any other end (a throw, or a return
    /// while the session should be running) becomes <see cref="Failure"/>. Tests pass their own loop.
    /// </summary>
    internal EtwProcessIoReader(Action process, Action stopSession, TraceEventSession? session = null)
    {
        _stopSession = stopSession;
        if (session is not null)
        {
            session.EnableKernelProvider(
                KernelTraceEventParser.Keywords.FileIO | KernelTraceEventParser.Keywords.FileIOInit);
            session.Source.Kernel.FileIOWrite += d => Record(d, isWrite: true);
            session.Source.Kernel.FileIORead += d => Record(d, isWrite: false);
        }

        _pump = new EventPump(process, "DAM-ETW");
        _pump.Start();
    }

    /// <inheritdoc />
    public ProcessIoReaderFailure? Failure => _pump.Failure;

    /// <summary>
    /// Attempts to start a real-time kernel file-I/O session. Returns the reader on success, or
    /// <c>null</c> if ETW kernel tracing is unavailable (typically because the process is not
    /// elevated). The supplied logger records the failure reason at debug level.
    /// </summary>
    public static EtwProcessIoReader? TryStart(ILogger? log = null)
    {
        TraceEventSession? session = null;
        try
        {
            // A previously crashed instance may have left the kernel session running; recreating
            // it with the same name restarts it cleanly.
            session = new TraceEventSession(SessionName) { StopOnDispose = true };
            return new EtwProcessIoReader(session);
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "Could not start ETW kernel I/O session; falling back to Win32 process I/O counters. Run the collector elevated for accurate per-process attribution.");
            try { session?.Dispose(); } catch { /* best effort */ }
            return null;
        }
    }

    private void Record(FileIOReadWriteTraceData data, bool isWrite)
    {
        try
        {
            long size = data.IoSize;
            if (size <= 0) return;

            string name = data.ProcessName;
            if (string.IsNullOrEmpty(name)) return;

            string? fileName = data.FileName;
            if (!IsRealFileTarget(fileName)) return;

            Record(name, data.ProcessID, fileName!, size, isWrite);
        }
        catch
        {
            // A single malformed event must never tear down the pump thread.
        }
    }

    /// <summary>Counts one file read or write. Only the pump thread calls this.</summary>
    internal void Record(string processName, int processId, string fileName, long size, bool isWrite)
    {
        string[] ignoredVolumes = _ignoredVolumes;
        string path = _trackFileTargets || ignoredVolumes.Length > 0 ? NormalizePath(fileName) : "";
        foreach (string volume in ignoredVolumes)
            if (path.StartsWith(volume, StringComparison.OrdinalIgnoreCase))
                return;

        string name = _serviceNames.Resolve(processName, processId);
        lock (_gate)
        {
            _accum.TryGetValue(name, out var cur);
            _accum[name] = isWrite
                ? (cur.Read, cur.Write + size)
                : (cur.Read + size, cur.Write);
        }

        if (_trackFileTargets)
            RecordFileTarget(name, path, size, isWrite);
    }

    /// <summary>Reads the drive letter of each volume (tests replace it, and the clock).</summary>
    internal Func<Dictionary<string, string>> ReadVolumeMap { get; set; } = FileTargetNormalizer.BuildVolumeMap;

    internal Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

    private string NormalizePath(string fileName)
    {
        // Volumes can be mounted at any time, so read the letters again now and then, and soon after a
        // volume that has none turns up. Some volumes never have one, hence not for every event.
        DateTime now = UtcNow();
        TimeSpan age = now - _volumeMapReadUtc;
        string path = FileTargetNormalizer.Normalize(fileName, _volumeMap);
        if (age <= TimeSpan.FromSeconds(5)
            || (age <= TimeSpan.FromMinutes(5) && !path.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase)))
            return path;

        _volumeMap = ReadVolumeMap();
        _volumeMapReadUtc = now;
        return FileTargetNormalizer.Normalize(fileName, _volumeMap);
    }

    private void RecordFileTarget(string processName, string path, long size, bool isWrite)
    {
        if (path.Length == 0) return;

        lock (_fileGate)
        {
            var key = (processName, path);
            if (!_fileAccum.TryGetValue(key, out var cur) && _fileAccum.Count >= _fileTrackingLimit)
                return; // Bounded: keep accumulating known files rather than growing without limit.

            _fileAccum[key] = isWrite
                ? (cur.Read, cur.Write + size)
                : (cur.Read + size, cur.Write);
        }
    }

    public void ConfigureFileTargets(bool enabled, int trackingLimit)
    {
        _fileTrackingLimit = Math.Max(1, trackingLimit);
        if (_trackFileTargets == enabled) return;

        _trackFileTargets = enabled;
        if (!enabled)
            lock (_fileGate) _fileAccum.Clear();
    }

    public void IgnoreVolumes(IReadOnlyCollection<string> volumes) => _ignoredVolumes = volumes.ToArray();

    public IReadOnlyCollection<FileTargetDelta> SampleFileTargetDeltas()
    {
        lock (_fileGate)
        {
            if (_fileAccum.Count == 0) return [];
            var snapshot = _fileAccum;
            _fileAccum = new Dictionary<(string, string), (long Read, long Write)>(FileTargetKeyComparer.Instance);
            return snapshot
                .Select(kv => new FileTargetDelta(kv.Key.Process, kv.Key.Path, kv.Value.Read, kv.Value.Write))
                .ToList();
        }
    }

    /// <summary>
    /// Excludes pseudo-file targets that are not backed by a disk volume (named pipes, mailslots)
    /// and unnamed file objects. Everything else - drive-letter paths, volume device paths and
    /// UNC network paths - counts as real file I/O.
    /// </summary>
    private static bool IsRealFileTarget(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return false;
        if (fileName.Contains("\\NamedPipe\\", StringComparison.OrdinalIgnoreCase)) return false;
        if (fileName.Contains("\\MailSlot\\", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    public Dictionary<string, (long Read, long Write)> SampleDeltas()
    {
        lock (_gate)
        {
            var snapshot = _accum;
            _accum = new Dictionary<string, (long Read, long Write)>(StringComparer.OrdinalIgnoreCase);
            return snapshot;
        }
    }

    public void Dispose()
    {
        // Mark the stop as intended before ending the session, so the pump does not report it as a failure.
        _pump.RequestStop();
        try { _stopSession(); } catch { /* best effort */ }
        try { if (!_pump.Join(TimeSpan.FromSeconds(2))) { /* daemon thread, let it die with the process */ } }
        catch { /* ignore */ }
        _serviceNames.Dispose();
    }
}
