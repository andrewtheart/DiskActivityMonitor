using System.Reflection;
using DiskActivityMonitor.Core.Alerts;
using DiskActivityMonitor.Core;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;
using DiskActivityMonitor.Service;
using Microsoft.Extensions.Logging;

namespace DiskActivityMonitor.Tests;

public sealed class CollectorWorkerControllerTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"dam_worker_{Guid.NewGuid():N}.db");
    private readonly string _configPath = Path.Combine(Path.GetTempPath(), $"dam_worker_cfg_{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (string path in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dbPath) + "*"))
            try { File.Delete(path); } catch { }
        try { File.Delete(_configPath); } catch { }
        try { File.Delete(_configPath + ".tmp"); } catch { }
    }

    [Fact]
    public void MonitorControllerErrors_Disabled_DoesNotRead()
    {
        var reader = new FakeReader([]);
        using var harness = Create(reader);
        harness.Worker.MonitorControllerErrors(new AppConfig { EnableControllerErrorAlerts = false }, DateTime.UtcNow);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(-50, 1)]
    [InlineData(999, 365)]
    public void MonitorControllerErrors_ClampsWindowAndPersistsAlert(int configuredDays, int expectedDays)
    {
        var now = new DateTime(2026, 7, 28, 12, 0, 0, DateTimeKind.Utc);
        var reader = new FakeReader([new DiskControllerErrorSummary
        {
            DiskId = "2", DevicePath = @"\Device\Harddisk2\DR2", Count = 4,
            FirstUtc = now.AddDays(-2), LatestUtc = now,
        }]);
        using var harness = Create(reader);
        var cfg = new AppConfig
        {
            ControllerErrorWindowDays = configuredDays,
            ControllerErrorWarnCount = 3,
            ControllerErrorCriticalCount = 10,
        };

        harness.Worker.MonitorControllerErrors(cfg, now);

        Assert.Equal(now.AddDays(-expectedDays), reader.LastSinceUtc);
        Assert.Contains(harness.Repo.GetRecentAlerts(10), a => a.RuleKey == "disk-controller:2");
        Assert.Contains(harness.Logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("Storage controller errors"));
    }

    [Fact]
    public void MonitorControllerErrors_BelowThreshold_DoesNotPersist()
    {
        var reader = new FakeReader([new DiskControllerErrorSummary
        {
            DiskId = "2", DevicePath = @"\Device\Harddisk2\DR2", Count = 1,
            FirstUtc = DateTime.UtcNow, LatestUtc = DateTime.UtcNow,
        }]);
        using var harness = Create(reader);
        harness.Worker.MonitorControllerErrors(new AppConfig { ControllerErrorWarnCount = 3 }, DateTime.UtcNow);
        Assert.Empty(harness.Repo.GetRecentAlerts(10));
    }

    [Fact]
    public void MonitorControllerErrors_ReaderFailure_IsLoggedAndContained()
    {
        var reader = new FakeReader(new InvalidOperationException("event log unavailable"));
        using var harness = Create(reader);
        harness.Worker.MonitorControllerErrors(new AppConfig(), DateTime.UtcNow);
        Assert.Contains(harness.Logger.Entries, e => e.Level == LogLevel.Warning && e.Exception is InvalidOperationException);
    }

    [Fact]
    public void RunStartupMonitoring_RunsImmediateControllerCheck()
    {
        var now = DateTime.UtcNow;
        var reader = new FakeReader([new DiskControllerErrorSummary
        {
            DiskId = "3", DevicePath = @"\Device\Harddisk3\DR3", Count = 12,
            FirstUtc = now.AddDays(-1), LatestUtc = now,
        }]);
        using var harness = Create(reader);

        harness.Worker.RunStartupMonitoring(now);

        Assert.True(reader.Calls > 0);
    }

    [Fact]
    public async Task ExecuteAsync_UsesImmediateMonitoringAndStopsCleanly()
    {
        var reader = new FakeReader([]);
        using var harness = Create(reader);

        await harness.Worker.StartAsync(CancellationToken.None);
        await reader.Called.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await harness.Worker.StopAsync(CancellationToken.None);

        Assert.True(reader.Calls > 0);
    }

    [Fact]
    public void PublicConstructorAndPeriodicCoordinator_AreUsable()
    {
        using var harness = Create(new FakeReader([]));
        using var publicConfig = new ConfigStore(_configPath + ".public");
        var publicWorker = new CollectorWorker(harness.Logger, publicConfig, harness.Repo);
        Assert.NotNull(publicWorker);
        harness.Worker.RunPeriodicTasks(new AppConfig { EnableControllerErrorAlerts = false }, DateTime.UtcNow);
        try { File.Delete(_configPath + ".public"); } catch { }
    }

    [Fact]
    public void RunPeriodicTasks_LogsAlertsRaisedByTheAlertEngine()
    {
        using var harness = Create(new FakeReader([]));
        DateTime now = new(2026, 8, 5, 12, 0, 0, DateTimeKind.Utc);
        SetField(harness.Worker, "_lastDiskScanUtc", now);
        SetField(harness.Worker, "_lastPruneUtc", now);
        SetField(harness.Worker, "_lastCheckpointUtc", now);
        SetField(harness.Worker, "_disks", new List<DiskInfo>
        {
            new()
            {
                DiskId = "0",
                InstanceName = "0 C:",
                FriendlyName = "Test SSD",
                Volumes = "C:",
                MediaType = DiskMediaType.Ssd,
            },
        });
        harness.Repo.AddDiskSamples(
        [
            new DiskSample
            {
                TimestampUtc = now.AddMinutes(-1),
                DiskId = "0",
                WriteBytes = 2 * 1024 * 1024,
            },
        ]);

        harness.Worker.RunPeriodicTasks(
            new AppConfig
            {
                EnableControllerErrorAlerts = false,
                SsdWarnGbPerHour = 0.001,
            },
            now);

        Assert.Contains(
            harness.Logger.Entries,
            entry => entry.Level == LogLevel.Warning && entry.Message.Contains("ALERT", StringComparison.Ordinal));
    }

    [Fact]
    public void InternalConstructor_NullEtwFactory_UsesFallback()
    {
        var reader = new FakeReader([]);
        using var harness = Create(reader);
        using var config = new ConfigStore(_configPath + ".null");
        var worker = new CollectorWorker(harness.Logger, config, harness.Repo, reader, null);
        Assert.NotNull(worker);
        try { File.Delete(_configPath + ".null"); } catch { }
    }

    [Fact]
    public void RecordCollectorHeartbeat_PersistsCompletedMinuteCoverage()
    {
        using var harness = Create(new FakeReader([]));
        var minute = new DateTime(2026, 8, 5, 12, 34, 0, DateTimeKind.Utc);

        harness.Worker.RecordCollectorHeartbeat(minute);

        MonitoringCoverage coverage = harness.Repo.GetMonitoringCoverage(minute, minute.AddMinutes(1));
        Assert.Equal(1, coverage.MonitoredMinutes);
        Assert.Equal(1, coverage.RequestedMinutes);
    }

    [Fact]
    public void FlushBuckets_RecordsZeroIoMinuteAndIgnoresDefaultMinute()
    {
        using var harness = Create(new FakeReader([]));
        var minute = new DateTime(2026, 8, 5, 12, 34, 0, DateTimeKind.Utc);

        harness.Worker.FlushBuckets(new AppConfig(), default);
        harness.Worker.FlushBuckets(new AppConfig(), minute);

        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(minute.AddMinutes(-1), minute).MonitoredMinutes);
        Assert.Equal(1, harness.Repo.GetMonitoringCoverage(minute, minute.AddMinutes(1)).MonitoredMinutes);
    }

    [Fact]
    public void RecordLiveDiskSamples_PersistsElapsedDeltasAndClampsNegativeBytes()
    {
        using var harness = Create(new FakeReader([]));
        var now = new DateTime(2026, 8, 6, 12, 0, 0, DateTimeKind.Utc);

        harness.Worker.RecordLiveDiskSamples(
            now,
            4.5,
            new Dictionary<string, (long Read, long Write)> { ["0"] = (-1, 9000) },
            new AppConfig { LiveGraphRetentionMinutes = 15 });

        LiveDiskSample sample = Assert.Single(harness.Repo.GetLiveDiskSamples("0", now.AddMinutes(-1)));
        Assert.Equal(4500, sample.ElapsedMilliseconds);
        Assert.Equal(0, sample.ReadBytes);
        Assert.Equal(9000, sample.WriteBytes);
    }

    [Fact]
    public void ProcessDiskDeltas_AccumulatesMinuteAndPersistsLiveSample()
    {
        using var harness = Create(new FakeReader([]));
        var now = new DateTime(2026, 8, 6, 12, 0, 0, DateTimeKind.Utc);

        harness.Worker.ProcessDiskDeltas(
            now,
            5,
            new Dictionary<string, (long Read, long Write)> { ["0"] = (100, 200) },
            new AppConfig());

        Assert.Equal((100L, 200L), GetField<Dictionary<string, (long Read, long Write)>>(harness.Worker, "_diskAccum")["0"]);
        Assert.Single(harness.Repo.GetLiveDiskSamples("0", now.AddSeconds(-1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    public void RecordLiveDiskSamples_IgnoresInvalidElapsedTime(double elapsedSeconds)
    {
        using var harness = Create(new FakeReader([]));

        harness.Worker.RecordLiveDiskSamples(
            DateTime.UtcNow,
            elapsedSeconds,
            new Dictionary<string, (long Read, long Write)> { ["0"] = (1, 2) },
            new AppConfig());
        harness.Worker.RecordLiveDiskSamples(
            DateTime.UtcNow,
            5,
            new Dictionary<string, (long Read, long Write)>(),
            new AppConfig());

        Assert.Empty(harness.Repo.GetLiveDiskSamples("0", DateTime.UnixEpoch));
    }

    [Fact]
    public void SampleOnce_RollsTheMinuteAndFlushesTheCompletedBucket()
    {
        using var harness = Create(new FakeReader([]));
        DateTime currentMinute = DateTime.UtcNow.AddMinutes(-1);
        SetField(harness.Worker, "_currentMinuteUtc", currentMinute);
        SetField(harness.Worker, "_lastDiskScanUtc", DateTime.UtcNow);
        SetField(harness.Worker, "_lastPruneUtc", DateTime.UtcNow);
        SetField(harness.Worker, "_lastCheckpointUtc", DateTime.UtcNow);
        SetField(harness.Worker, "_procReader", new EmptyProcessReader());

        harness.Worker.SampleOnce(0, new AppConfig { EnableControllerErrorAlerts = false });

        Assert.Equal(1, harness.Repo.GetMonitoringCoverage(currentMinute, currentMinute.AddMinutes(1)).MonitoredMinutes);
    }

    [Fact]
    public void FlushBuckets_PersistsDiskProcessAndFileAccumulators()
    {
        using var harness = Create(new FakeReader([]));
        DateTime minute = new(2026, 8, 5, 12, 34, 0, DateTimeKind.Utc);
        GetField<Dictionary<string, (long Read, long Write)>>(harness.Worker, "_diskAccum")["0"] = (10, 20);
        GetField<Dictionary<string, (long Read, long Write)>>(harness.Worker, "_procAccum")["writer"] = (30, 40);
        GetField<Dictionary<(string Process, string Path), (long Read, long Write)>>(harness.Worker, "_fileAccum")
            [("writer", @"C:\data.bin")] = (50, 60);

        harness.Worker.FlushBuckets(
            new AppConfig
            {
                ProcessMinMbPerMinute = 0,
                FileTargetMinKbPerMinute = 0,
                FileTargetsPerProcessPerMinute = 5,
            },
            minute);

        Assert.Equal((10, 20), harness.Repo.GetDiskTotals("0", minute, minute.AddMinutes(1)));
        Assert.Equal(40, harness.Repo.GetProcessWrite("writer", minute, minute.AddMinutes(1)));
        Assert.Equal(60, Assert.Single(harness.Repo.GetTopFileTargets("writer", minute, minute.AddMinutes(1), 5)).WriteBytes);
    }

    [Fact]
    public void FlushBuckets_ProcessFloorUsesDecimalMegabytes()
    {
        // Issue #3: a 1 MB/min floor is 1,000,000 bytes, not 1,048,576.
        using var harness = Create(new FakeReader([]));
        DateTime minute = new(2026, 8, 5, 12, 34, 0, DateTimeKind.Utc);
        var procAccum = GetField<Dictionary<string, (long Read, long Write)>>(harness.Worker, "_procAccum");
        procAccum["at-floor"] = (0, 1_000_000);
        procAccum["below-floor"] = (0, 999_999);

        harness.Worker.FlushBuckets(new AppConfig { ProcessMinMbPerMinute = 1, TrackFileTargets = false }, minute);

        Assert.Equal(1_000_000, harness.Repo.GetProcessWrite("at-floor", minute, minute.AddMinutes(1)));
        Assert.Equal(0, harness.Repo.GetProcessWrite("below-floor", minute, minute.AddMinutes(1)));
    }

    [Fact]
    public void MapToDiskIds_FollowsTheDriveWhenWindowsRenumbersIt()
    {
        // Issue #10: counter samples arrive keyed by Windows disk number; they must land on the drive's persistent id.
        using var harness = Create(new FakeReader([]));
        var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "eui.BBBB", "SERIAL-B")], now);
        Assert.Equal(
            new Dictionary<string, (long Read, long Write)> { ["0"] = (1, 2), ["1"] = (3, 4) },
            harness.Worker.MapToDiskIds(new Dictionary<string, (long Read, long Write)> { ["0"] = (1, 2), ["1"] = (3, 4) }));

        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.BBBB", "SERIAL-B"), Detected(1, "eui.AAAA", "SERIAL-A")], now.AddMinutes(5));

        Assert.Equal(
            new Dictionary<string, (long Read, long Write)> { ["1"] = (5, 6), ["0"] = (7, 8) },
            harness.Worker.MapToDiskIds(new Dictionary<string, (long Read, long Write)> { ["0"] = (5, 6), ["1"] = (7, 8), ["9"] = (9, 9) }));
    }

    [Fact]
    public void RescanDisks_FailedScanDropsSamplesUntilTheNextScanBindsTheNumbers()
    {
        using var harness = Create(new FakeReader([]));
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A")], DateTime.UtcNow);

        harness.Worker.RescanDisks(() => throw new InvalidOperationException("WMI unavailable"));

        Assert.Empty(harness.Worker.MapToDiskIds(new Dictionary<string, (long Read, long Write)> { ["0"] = (1, 2) }));
        Assert.True(GetField<bool>(harness.Worker, "_diskRescanPending"));
        // Which drive holds which number is unknown until a scan succeeds, so alerts cannot map one.
        Assert.All(GetField<List<DiskInfo>>(harness.Worker, "_disks"), disk => Assert.Null(disk.DeviceNumber));

        harness.Worker.RescanDisks(() => [Detected(0, "eui.AAAA", "SERIAL-A")]);

        Assert.Equal((1L, 2L), harness.Worker.MapToDiskIds(new Dictionary<string, (long Read, long Write)> { ["0"] = (1, 2) })["0"]);
        Assert.False(GetField<bool>(harness.Worker, "_diskRescanPending"));
    }

    [Fact]
    public void RescanDisks_NoCounterInstancesIsAFailedScanNotEveryDriveLeaving()
    {
        using var harness = Create(new FakeReader([]));
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A")], DateTime.UtcNow);

        harness.Worker.RescanDisks(() => []);

        Assert.True(GetField<bool>(harness.Worker, "_diskRescanPending"));
        Assert.Empty(harness.Worker.MapToDiskIds(new Dictionary<string, (long Read, long Write)> { ["0"] = (1, 2) }));
        Assert.True(Assert.Single(harness.Repo.GetDisks()).IsAttached);
    }

    [Fact]
    public void ApplyDetectedDisks_DoesNotSampleAnUnidentifiedDriveWhoseCounterInstanceChanged()
    {
        using var harness = Create(new FakeReader([]));
        harness.Worker.ApplyDetectedDisks([Detected(2, "usb.AAAA", "SERIAL-A", "2 E:")], DateTime.UtcNow);

        // The storage query failed and disk 2 now carries other volume letters: maybe another drive.
        harness.Worker.ApplyDetectedDisks([new DiskInfo { DiskId = "2", InstanceName = "2 F:", DeviceNumber = 2, Volumes = "F:" }], DateTime.UtcNow);

        Assert.Empty(harness.Worker.MapToDiskIds(new Dictionary<string, (long Read, long Write)> { ["2"] = (1, 2) }));
        Assert.True(GetField<bool>(harness.Worker, "_diskRescanPending"));
        // Nor do the alert rules see it as drive A attached at disk 2.
        Assert.Empty(GetField<List<DiskInfo>>(harness.Worker, "_disks"));
    }

    [Fact]
    public void ForgetFailedDiskNumbers_StopsSamplingADiskThatLeftUntilTheNextScan()
    {
        using var harness = Create(new FakeReader([]));
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "eui.BBBB", "SERIAL-B")], DateTime.UtcNow);

        harness.Worker.ForgetFailedDiskNumbers(["0"]);

        Assert.Equal(["1"], harness.Worker.MapToDiskIds(
            new Dictionary<string, (long Read, long Write)> { ["0"] = (1, 2), ["1"] = (3, 4) }).Keys.ToArray());
        Assert.True(GetField<bool>(harness.Worker, "_diskRescanPending"));
    }

    [Fact]
    public void StoppedEtwReader_KeepsWhatItCounted_LogsTheFailure_AndIsRestarted()
    {
        // Issue #11: a dead ETW session used to leave the collector reading an empty accumulator forever.
        var restarted = new FakeProcessReader("ETW (restarted)");
        using var harness = CreateWithReaders(() => restarted, () => throw new InvalidOperationException("no fallback expected"));
        var stopped = new FakeProcessReader("ETW") { Failure = Stopped(new IOException("session lost")) };
        stopped.Pending["writer"] = (0, 500);
        stopped.PendingFiles.Add(new("writer", @"C:\data.bin", 0, 500));
        SetField(harness.Worker, "_procReader", stopped);
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        harness.Worker.UtcNow = () => now;
        harness.Worker.ReplaceStoppedProcessReader(new AppConfig());

        Assert.Same(restarted, harness.Worker.ProcessReader);
        Assert.True(stopped.Disposed);
        // What it counted joins the sample's minute once that sample has flushed any completed minute.
        harness.Worker.SampleOnce(1, new AppConfig { EnableControllerErrorAlerts = false });
        Assert.Equal((0L, 500L), GetField<Dictionary<string, (long Read, long Write)>>(harness.Worker, "_procAccum")["writer"]);
        Assert.Equal((0L, 500L), GetField<Dictionary<(string Process, string Path), (long Read, long Write)>>(harness.Worker, "_fileAccum")[("writer", @"C:\data.bin")]);
        LogEntry error = Assert.Single(harness.Logger.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Contains("session lost", error.Message, StringComparison.Ordinal);
        ProcessAttributionStatus status = harness.Repo.GetProcessAttribution()!;
        Assert.Equal("ETW (restarted)", status.Mode);
        Assert.Equal(now, status.SinceUtc);
        Assert.Contains("session lost", status.Interruption, StringComparison.Ordinal);
        Assert.Contains("restarted", status.Interruption, StringComparison.Ordinal);
        // The gap in process data is identifiable: when the session stopped and when it was replaced.
        Assert.Contains($"stopped at {EventTime(StoppedAt)}", status.Interruption, StringComparison.Ordinal);
        Assert.Contains($"restarted at {EventTime(now)}", status.Interruption, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.Repo.GetRecentAlerts(10), alert => alert.RuleKey == AlertEngine.ProcessAttributionRuleKey);
    }

    [Fact]
    public void FailedAttributionWrites_AreRetriedOnTheNextSample()
    {
        var fallback = new FakeProcessReader("Win32 fallback");
        using var harness = CreateWithReaders(() => null, () => fallback);
        SetField(harness.Worker, "_procReader", new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost")) });
        // The status and alert writes fail (as if the database were busy) when the collector falls back.
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            using var drop = conn.CreateCommand();
            drop.CommandText = "DROP TABLE collector_state; DROP TABLE alerts;";
            drop.ExecuteNonQuery();
        }

        harness.Worker.UtcNow = () => new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        harness.Worker.ReplaceStoppedProcessReader(new AppConfig());
        Assert.Same(fallback, harness.Worker.ProcessReader);
        Assert.Single(harness.Logger.Entries, entry => entry.Message.Contains("retrying on the next sample", StringComparison.Ordinal));

        harness.Repo.EnsureSchema();
        harness.Worker.SampleOnce(1, new AppConfig { EnableControllerErrorAlerts = false });

        Assert.Equal("Win32 fallback", harness.Repo.GetProcessAttribution()!.Mode);
        Assert.Single(harness.Repo.GetRecentAlerts(10), alert => alert.RuleKey == AlertEngine.ProcessAttributionRuleKey);
    }

    [Fact]
    public void RecoveryAcrossAMinuteBoundary_PutsTheRecoveredIoInTheNewMinute()
    {
        var restarted = new FakeProcessReader("ETW (restarted)");
        restarted.Pending["after-restart"] = (0, 2_000_000);
        using var harness = CreateWithReaders(() => restarted, () => throw new InvalidOperationException("no fallback expected"));
        var stopped = new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost"), DateTime.UtcNow) };
        stopped.Pending["before-stop"] = (0, 3_000_000);
        SetField(harness.Worker, "_procReader", stopped);
        DateTime previousMinute = DateTime.UtcNow.AddMinutes(-1);
        SetField(harness.Worker, "_currentMinuteUtc", previousMinute);
        SetField(harness.Worker, "_lastDiskScanUtc", DateTime.UtcNow);
        SetField(harness.Worker, "_lastPruneUtc", DateTime.UtcNow);
        SetField(harness.Worker, "_lastCheckpointUtc", DateTime.UtcNow);

        harness.Worker.SampleOnce(1, new AppConfig { EnableControllerErrorAlerts = false, ProcessMinMbPerMinute = 0 });

        // The sample flushed the completed minute before adding the I/O recovery took, as it does
        // for any process sample.
        Assert.Equal(0, harness.Repo.GetProcessWrite("after-restart", previousMinute.AddMinutes(-1), previousMinute.AddMinutes(1)));
        Assert.Equal(0, harness.Repo.GetProcessWrite("before-stop", previousMinute.AddMinutes(-1), previousMinute.AddMinutes(1)));
        var accumulated = GetField<Dictionary<string, (long Read, long Write)>>(harness.Worker, "_procAccum");
        Assert.Equal((0L, 2_000_000L), accumulated["after-restart"]);
        Assert.Equal((0L, 3_000_000L), accumulated["before-stop"]);
    }

    [Fact]
    public void RunSample_MeasuresTheIntervalAfterRecovery()
    {
        // The disk counters average over the time since their previous read, so the time a restart
        // takes must fall inside the interval they are scaled by.
        var restarted = new FakeProcessReader("ETW (restarted)");
        using var harness = CreateWithReaders(() => restarted, () => throw new InvalidOperationException("no fallback expected"));
        SetField(harness.Worker, "_procReader", new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost")) });
        bool recoveredBeforeMeasuring = false;

        harness.Worker.RunSample(() =>
        {
            recoveredBeforeMeasuring = ReferenceEquals(harness.Worker.ProcessReader, restarted);
            return 1;
        }, new AppConfig { EnableControllerErrorAlerts = false });

        Assert.True(recoveredBeforeMeasuring);
    }

    [Fact]
    public void ShutdownAfterAFailedSample_LeavesTheRecoveryMinuteUnmeasuredForTheDisks()
    {
        // Issues #11 and #12 together: the recovery's minute is written at shutdown with a heartbeat,
        // but no disk was read in it, so it must not count as an idle minute for the disks.
        var restarted = new FakeProcessReader("ETW (restarted)");
        using var harness = CreateWithReaders(() => restarted, () => throw new InvalidOperationException("no fallback expected"));
        var recoveryMinute = new DateTime(2026, 12, 1, 12, 35, 0, DateTimeKind.Utc);
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A")], recoveryMinute.AddMinutes(-2));
        harness.Worker.UtcNow = () => recoveryMinute.AddSeconds(5);
        var stopped = new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost"), recoveryMinute.AddSeconds(2)) };
        stopped.Pending["before-stop"] = (0, 3_000_000);
        SetField(harness.Worker, "_procReader", stopped);
        SetField(harness.Worker, "_currentMinuteUtc", recoveryMinute.AddMinutes(-1));
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            using var drop = conn.CreateCommand();
            drop.CommandText = "DROP TABLE collector_minute;";
            drop.ExecuteNonQuery();
        }
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => harness.Worker.SampleOnce(1, new AppConfig { EnableControllerErrorAlerts = false }));
        harness.Repo.EnsureSchema();

        harness.Worker.FlushOnShutdown();

        Assert.Equal(1, harness.Repo.GetMonitoringCoverage(recoveryMinute, recoveryMinute.AddMinutes(1)).MonitoredMinutes);
        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(recoveryMinute, recoveryMinute.AddMinutes(1), ["0"]).MonitoredMinutes);
        Assert.Equal(3_000_000, harness.Repo.GetProcessWrite("before-stop", recoveryMinute, recoveryMinute.AddMinutes(1)));
    }

    [Fact]
    public void ShutdownAfterAFailedSample_StillWritesTheIoRecoveryStaged()
    {
        var restarted = new FakeProcessReader("ETW (restarted)");
        using var harness = CreateWithReaders(() => restarted, () => throw new InvalidOperationException("no fallback expected"));
        var recoveryMinute = new DateTime(2026, 12, 1, 12, 35, 0, DateTimeKind.Utc);
        harness.Worker.UtcNow = () => recoveryMinute.AddSeconds(5);
        var stopped = new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost"), recoveryMinute.AddSeconds(2)) };
        stopped.Pending["before-stop"] = (0, 3_000_000);
        stopped.PendingFiles.Add(new("before-stop", @"C:\data.bin", 0, 3_000_000));
        SetField(harness.Worker, "_procReader", stopped);
        DateTime previousMinute = recoveryMinute.AddMinutes(-1);
        SetField(harness.Worker, "_currentMinuteUtc", previousMinute);
        GetField<Dictionary<string, (long Read, long Write)>>(harness.Worker, "_procAccum")["earlier"] = (0, 1_000_000);
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            using var drop = conn.CreateCommand();
            drop.CommandText = "DROP TABLE collector_minute;";
            drop.ExecuteNonQuery();
        }
        // The sample recovers the reader, then fails writing the completed minute; the service then stops.
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => harness.Worker.SampleOnce(1, new AppConfig { EnableControllerErrorAlerts = false }));
        harness.Repo.EnsureSchema();
        harness.Worker.FlushOnShutdown();

        // The older minute keeps its own I/O; what recovery took is in the minute it happened in.
        Assert.Equal(1_000_000, harness.Repo.GetProcessWrite("earlier", previousMinute, recoveryMinute));
        Assert.Equal(0, harness.Repo.GetProcessWrite("before-stop", previousMinute, recoveryMinute));
        Assert.Equal(3_000_000, harness.Repo.GetProcessWrite("before-stop", recoveryMinute, recoveryMinute.AddMinutes(1)));
        Assert.Equal(3_000_000, Assert.Single(harness.Repo.GetTopFileTargets("before-stop", recoveryMinute, recoveryMinute.AddMinutes(1), 5)).WriteBytes);
    }

    private static readonly DateTime StoppedAt = new(2026, 12, 1, 11, 59, 30, DateTimeKind.Utc);

    [Fact]
    public void SampleOnce_ReplacesAStoppedReaderEvenWhenTheMinuteFlushFails()
    {
        var restarted = new FakeProcessReader("ETW (restarted)");
        using var harness = CreateWithReaders(() => restarted, () => throw new InvalidOperationException("no fallback expected"));
        SetField(harness.Worker, "_procReader", new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost")) });
        SetField(harness.Worker, "_currentMinuteUtc", DateTime.UtcNow.AddMinutes(-1));
        // The completed minute cannot be written, so this sample throws before it reaches the process reader.
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            using var drop = conn.CreateCommand();
            drop.CommandText = "DROP TABLE collector_minute;";
            drop.ExecuteNonQuery();
        }

        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => harness.Worker.SampleOnce(1, new AppConfig { EnableControllerErrorAlerts = false }));

        Assert.Same(restarted, harness.Worker.ProcessReader);
        Assert.Equal("ETW (restarted)", harness.Repo.GetProcessAttribution()!.Mode);
    }

    [Fact]
    public void ReplacementReader_TracksFilesAndTakesItsFirstSampleBeforeTheStatusIsWritten()
    {
        var restarted = new FakeProcessReader("ETW (restarted)");
        using var harness = CreateWithReaders(() => restarted, () => throw new InvalidOperationException("no fallback expected"));
        bool statusWrittenBeforeFirstSample = true;
        restarted.OnFirstSample = () => statusWrittenBeforeFirstSample = harness.Repo.GetProcessAttribution() is not null;
        SetField(harness.Worker, "_procReader", new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost")) });
        harness.Worker.UtcNow = () => new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        harness.Worker.ReplaceStoppedProcessReader(new AppConfig { TrackFileTargets = true, FileTargetTrackingLimit = 123 });

        Assert.Equal((true, 123), restarted.FileTargets);
        Assert.Equal(1, restarted.Samples);
        Assert.False(statusWrittenBeforeFirstSample);
        Assert.Equal("ETW (restarted)", harness.Repo.GetProcessAttribution()!.Mode);
    }

    [Fact]
    public void SlowRecovery_ReportsTheReadersOwnStopTimeAndWhenTheRestartWasReady()
    {
        // The sample began at 12:00:00; ETW stopped during its minute work at 12:00:02 and was seen
        // at 12:00:03; starting the new session took five seconds.
        var clock = new DateTime(2026, 12, 1, 12, 0, 3, DateTimeKind.Utc);
        var restarted = new FakeProcessReader("ETW (restarted)");
        using var harness = CreateWithReaders(() => { clock = clock.AddSeconds(5); return restarted; }, () => throw new InvalidOperationException("no fallback expected"));
        harness.Worker.UtcNow = () => clock;
        var stoppedUtc = new DateTime(2026, 12, 1, 12, 0, 2, DateTimeKind.Utc);
        SetField(harness.Worker, "_procReader", new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost"), stoppedUtc) });

        harness.Worker.ReplaceStoppedProcessReader(new AppConfig());

        var readyUtc = new DateTime(2026, 12, 1, 12, 0, 8, DateTimeKind.Utc);
        ProcessAttributionStatus status = harness.Repo.GetProcessAttribution()!;
        Assert.Equal(readyUtc, status.SinceUtc);
        Assert.Contains($"stopped at {EventTime(stoppedUtc)}", status.Interruption, StringComparison.Ordinal);
        Assert.Contains($"restarted at {EventTime(readyUtc)}", status.Interruption, StringComparison.Ordinal);
    }

    [Fact]
    public void RetriedFallbackAlert_UsesTheSnoozesInEffectWhenItIsRaised()
    {
        var clock = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        DateTime switchedUtc = clock;
        using var harness = CreateWithReaders(() => null, () => new FakeProcessReader("Win32 fallback"));
        harness.Worker.UtcNow = () => clock;
        SetField(harness.Worker, "_procReader", new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost")) });
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            using var drop = conn.CreateCommand();
            drop.CommandText = "DROP TABLE alerts;";
            drop.ExecuteNonQuery();
        }
        harness.Worker.ReplaceStoppedProcessReader(new AppConfig());
        harness.Repo.EnsureSchema();

        // A snooze set after the switch has expired by the time the alert can be written.
        harness.Repo.SnoozeAlertRule(AlertEngine.ProcessAttributionRuleKey, switchedUtc.AddMinutes(10));
        clock = switchedUtc.AddMinutes(20);
        harness.Worker.PublishPendingProcessAttribution(new AppConfig());

        AlertRecord alert = Assert.Single(harness.Repo.GetRecentAlerts(10), alert => alert.RuleKey == AlertEngine.ProcessAttributionRuleKey);
        Assert.Equal(clock, alert.TimestampUtc);
        Assert.Contains(EventTime(switchedUtc), alert.Message, StringComparison.Ordinal);
    }

    private static DiskActivityMonitor.Core.Collection.ProcessIoReaderFailure Stopped(Exception error, DateTime? stoppedUtc = null)
        => new(error, stoppedUtc ?? StoppedAt);

    private static string EventTime(DateTime utc) => DiskActivityMonitor.Core.LocalTimeDisplay.FormatUtcWithZone(utc, "MMM d, h:mm:ss tt");

    [Fact]
    public void EtwStoppingAgainWithinAnHourOfARestart_SwitchesToTheWin32Fallback_AndRaisesAnAlert()
    {
        var first = new FakeProcessReader("ETW 1");
        var second = new FakeProcessReader("ETW 2");
        var etwStarts = new Queue<FakeProcessReader>([first, second]);
        var fallback = new FakeProcessReader("Win32 fallback");
        using var harness = CreateWithReaders(() => etwStarts.Dequeue(), () => fallback);
        SetField(harness.Worker, "_procReader", new FakeProcessReader("ETW 0") { Failure = Stopped(new IOException("lost once")) });
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var cfg = new AppConfig();

        harness.Worker.UtcNow = () => now;
        harness.Worker.ReplaceStoppedProcessReader(cfg);
        Assert.Same(first, harness.Worker.ProcessReader);

        // A stop more than an hour after the last restart is restarted again.
        first.Failure = Stopped(new IOException("lost twice"), now.AddHours(2).AddSeconds(-20));
        harness.Worker.UtcNow = () => now.AddHours(2);
        harness.Worker.ReplaceStoppedProcessReader(cfg);
        Assert.Same(second, harness.Worker.ProcessReader);

        // Within an hour of that restart, the collector stops relying on ETW.
        second.Failure = Stopped(new InvalidOperationException("Process returned"), now.AddHours(2).AddMinutes(29));
        harness.Worker.UtcNow = () => now.AddHours(2).AddMinutes(30);
        harness.Worker.ReplaceStoppedProcessReader(cfg);

        Assert.Same(fallback, harness.Worker.ProcessReader);
        Assert.True(second.Disposed);
        Assert.Empty(etwStarts);
        ProcessAttributionStatus status = harness.Repo.GetProcessAttribution()!;
        Assert.Equal("Win32 fallback", status.Mode);
        Assert.Contains("within an hour", status.Interruption, StringComparison.Ordinal);
        AlertRecord alert = Assert.Single(harness.Repo.GetRecentAlerts(10), alert => alert.RuleKey == AlertEngine.ProcessAttributionRuleKey);
        Assert.Equal(AlertSeverity.Warning, alert.Severity);
        Assert.Contains("Process returned", alert.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EtwThatCannotBeRestarted_FallsBackAtOnce()
    {
        var fallback = new FakeProcessReader("Win32 fallback");
        using var harness = CreateWithReaders(() => null, () => fallback);
        SetField(harness.Worker, "_procReader", new FakeProcessReader("ETW") { Failure = Stopped(new IOException("lost")) });

        harness.Worker.UtcNow = () => new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        harness.Worker.ReplaceStoppedProcessReader(new AppConfig());

        Assert.Same(fallback, harness.Worker.ProcessReader);
        Assert.Contains("could not be restarted", harness.Repo.GetProcessAttribution()!.Interruption, StringComparison.Ordinal);
        Assert.Single(harness.Repo.GetRecentAlerts(10), alert => alert.RuleKey == AlertEngine.ProcessAttributionRuleKey);
    }

    [Fact]
    public void RunningReaderIsLeftAlone_AndSampleOnceReplacesAStoppedOneBeforeSampling()
    {
        var restarted = new FakeProcessReader("ETW (restarted)");
        restarted.Pending["after-restart"] = (0, 7);
        int etwStarts = 0;
        using var harness = CreateWithReaders(() => { etwStarts++; return restarted; }, () => throw new InvalidOperationException("no fallback expected"));
        var running = new FakeProcessReader("ETW");
        SetField(harness.Worker, "_procReader", running);

        harness.Worker.UtcNow = () => DateTime.UtcNow;
        harness.Worker.ReplaceStoppedProcessReader(new AppConfig());
        Assert.Same(running, harness.Worker.ProcessReader);
        Assert.Equal(0, etwStarts);
        Assert.Empty(harness.Logger.Entries);

        running.Failure = Stopped(new IOException("lost"), DateTime.UtcNow);
        harness.Worker.SampleOnce(1, new AppConfig { EnableControllerErrorAlerts = false });

        Assert.Same(restarted, harness.Worker.ProcessReader);
        Assert.Equal(1, etwStarts);
        Assert.Equal((0L, 7L), GetField<Dictionary<string, (long Read, long Write)>>(harness.Worker, "_procAccum")["after-restart"]);
    }

    [Fact]
    public void FailedDiskCounter_LowersOnlyThatDisksCoverage_AndIsNotCountedAsIdle()
    {
        // Issue #12: disk 1's counter stops returning readings after 5 of 10 minutes; disk 0 stays idle.
        using var harness = Create(new FakeReader([]));
        var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var cfg = new AppConfig();
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "eui.BBBB", "SERIAL-B")], start);

        for (int minute = 0; minute < 10; minute++)
            RunMinute(harness.Worker, start.AddMinutes(minute), cfg, disk1Read: minute < 5);
        DateTime end = start.AddMinutes(10);

        // 1. Collector uptime stays accurate.
        Assert.Equal(new MonitoringCoverage(10, 10), harness.Repo.GetMonitoringCoverage(start, end));
        // 2. The affected disk's measured coverage falls to the five minutes it was read.
        MonitoringRateStats disk1 = harness.Repo.GetRecentDiskWriteRate("1", end, 90);
        Assert.Equal(5, disk1.MonitoredMinutes);
        Assert.Equal(10, disk1.RequestedMinutes);
        // 3. The missing readings are not zero activity: 4 MB a minute while measured stays 4 MB a minute.
        Assert.Equal(4_000_000 * 60.0, disk1.MonitoredBytesPerHour);
        // 4. Its endurance projection is withheld below the high-coverage threshold.
        Assert.False(disk1.HasHighCoverage);
        // 5. A genuinely idle disk with valid zero readings keeps full coverage.
        MonitoringRateStats disk0 = harness.Repo.GetRecentDiskWriteRate("0", end, 90);
        Assert.Equal(10, disk0.MonitoredMinutes);
        Assert.Equal(0, disk0.MonitoredBytesPerHour);
        Assert.True(disk0.HasHighCoverage);
        // The sustained outage is logged once, naming the disk.
        LogEntry warning = Assert.Single(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("Disk 1 ", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Windows disk 1", warning.Message, StringComparison.Ordinal);

        RunMinute(harness.Worker, end, cfg, disk1Read: true);
        // Logged at Warning like the outage, so it reaches the service's event log too.
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning
            && entry.Message.Contains("disk 1 ", StringComparison.Ordinal) && entry.Message.Contains("resumed after 5 unmeasured minutes", StringComparison.Ordinal));
    }

    [Fact]
    public void FailedDiskScan_LeavesEveryDiskUnmeasuredUntilAScanSucceeds()
    {
        using var harness = Create(new FakeReader([]));
        var minute = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A")], minute);
        harness.Worker.RescanDisks(() => throw new InvalidOperationException("WMI unavailable"));

        // No number is bound, so the sampled counters map to no drive.
        var deltas = harness.Worker.MapToDiskIds(new Dictionary<string, (long Read, long Write)> { ["0"] = (0, 0) });
        harness.Worker.ProcessDiskDeltas(minute.AddSeconds(30), 30, deltas, new AppConfig());
        harness.Worker.FlushBuckets(new AppConfig(), minute);

        Assert.Equal(1, harness.Repo.GetMonitoringCoverage(minute, minute.AddMinutes(1)).MonitoredMinutes);
        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(minute, minute.AddMinutes(1), ["0"]).MonitoredMinutes);
    }

    [Fact]
    public void FailedFirstScanAfterARestart_LeavesTheDrivesLastRecordedAttachedUnmeasured()
    {
        using var harness = Create(new FakeReader([]));
        var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        // The previous run recorded both drives as attached.
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "eui.BBBB", "SERIAL-B")], start);
        string restartConfig = _configPath + ".restart";
        try
        {
            using var config = new ConfigStore(restartConfig);
            var restarted = new CollectorWorker(harness.Logger, config, harness.Repo, new FakeReader([]), _ => null);
            restarted.ExpectDisksFromLastRun();
            restarted.RescanDisks(() => throw new InvalidOperationException("WMI unavailable"));

            for (int sample = 1; sample <= 4; sample++)
                restarted.ProcessDiskDeltas(start.AddSeconds(sample * 15 - 1), 15, new Dictionary<string, (long Read, long Write)>(), new AppConfig());
            restarted.FlushBuckets(new AppConfig(), start);
        }
        finally
        {
            try { File.Delete(restartConfig); } catch { }
        }

        Assert.Equal(1, harness.Repo.GetMonitoringCoverage(start, start.AddMinutes(1)).MonitoredMinutes);
        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(start, start.AddMinutes(1), ["0"]).MonitoredMinutes);
        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(start, start.AddMinutes(1), ["1"]).MonitoredMinutes);
    }

    [Fact]
    public void ScanThatCannotIdentifyADisk_KeepsExpectingTheDriveUntilAScanAccountsForEveryDisk()
    {
        using var harness = Create(new FakeReader([]));
        var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        harness.Worker.ApplyDetectedDisks([Detected(2, "usb.AAAA", "SERIAL-A", "2 E:")], start);
        string driveA = Assert.Single(harness.Repo.GetDisks(), disk => disk.SerialNumber == "SERIAL-A").DiskId;
        var noReadings = new Dictionary<string, (long Read, long Write)>();

        // Disk 2 now shows other volume letters and no storage metadata: drive A, or another drive.
        harness.Worker.ApplyDetectedDisks([new DiskInfo { DiskId = "2", InstanceName = "2 F:", DeviceNumber = 2, Volumes = "F:" }], start);
        harness.Worker.ProcessDiskDeltas(start.AddSeconds(30), 30, noReadings, new AppConfig());
        harness.Worker.FlushBuckets(new AppConfig(), start);
        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(start, start.AddMinutes(1), [driveA]).MonitoredMinutes);

        // A scan that accounts for every disk number without drive A means drive A left.
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.BBBB", "SERIAL-B")], start.AddMinutes(1));
        string driveB = Assert.Single(harness.Repo.GetDisks(), disk => disk.SerialNumber == "SERIAL-B").DiskId;
        harness.Worker.ProcessDiskDeltas(start.AddSeconds(90), 30, new Dictionary<string, (long Read, long Write)> { [driveB] = (0, 0) }, new AppConfig());
        harness.Worker.FlushBuckets(new AppConfig(), start.AddMinutes(1));
        Assert.Equal(1, harness.Repo.GetMonitoringCoverage(start.AddMinutes(1), start.AddMinutes(2), [driveA]).MonitoredMinutes);
    }

    [Fact]
    public void RestartWhileADriveIsUnidentified_KeepsExpectingIt()
    {
        using var harness = Create(new FakeReader([]));
        var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var cfg = new AppConfig();
        var unidentified = new DiskInfo { DiskId = "2", InstanceName = "2 F:", DeviceNumber = 2, Volumes = "F:" };
        harness.Worker.ApplyDetectedDisks([Detected(2, "usb.AAAA", "SERIAL-A", "2 E:")], start);
        string driveA = Assert.Single(harness.Repo.GetDisks(), disk => disk.SerialNumber == "SERIAL-A").DiskId;
        harness.Worker.ProcessDiskDeltas(start.AddSeconds(30), 30, new Dictionary<string, (long Read, long Write)> { [driveA] = (0, 0) }, cfg);
        harness.Worker.FlushBuckets(cfg, start);
        // Disk 2 can no longer be identified, which also clears drive A's attached flag.
        harness.Worker.ApplyDetectedDisks([unidentified], start.AddMinutes(1));
        harness.Worker.ProcessDiskDeltas(start.AddSeconds(90), 30, new Dictionary<string, (long Read, long Write)>(), cfg);
        harness.Worker.FlushBuckets(cfg, start.AddMinutes(1));
        Assert.False(Assert.Single(harness.Repo.GetDisks(), disk => disk.DiskId == driveA).IsAttached);

        // The service restarts, and disk 2 still cannot be identified.
        DateTime minute2 = start.AddMinutes(2);
        string restartConfig = _configPath + ".restart";
        try
        {
            using var config = new ConfigStore(restartConfig);
            var restarted = new CollectorWorker(harness.Logger, config, harness.Repo, new FakeReader([]), _ => null);
            restarted.ExpectDisksFromLastRun();
            restarted.ApplyDetectedDisks([unidentified], minute2);
            restarted.ProcessDiskDeltas(minute2.AddSeconds(30), 30, new Dictionary<string, (long Read, long Write)>(), cfg);
            restarted.FlushBuckets(cfg, minute2);
        }
        finally
        {
            try { File.Delete(restartConfig); } catch { }
        }

        Assert.Equal(1, harness.Repo.GetMonitoringCoverage(minute2, minute2.AddMinutes(1)).MonitoredMinutes);
        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(minute2, minute2.AddMinutes(1), [driveA]).MonitoredMinutes);
    }

    [Fact]
    public void RetriedFlushOfAnOutageMinute_DoesNotReportAFalseRecovery()
    {
        using var harness = Create(new FakeReader([]));
        var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var cfg = new AppConfig();
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "eui.BBBB", "SERIAL-B")], start);
        RunMinute(harness.Worker, start, cfg, disk1Read: false);
        RunMinute(harness.Worker, start.AddMinutes(1), cfg, disk1Read: false);
        Assert.Single(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning);

        // Disk 1 is still unreadable in minute 2, and the heartbeat write fails, so the flush is retried.
        DateTime minute2 = start.AddMinutes(2);
        harness.Worker.ProcessDiskDeltas(minute2.AddSeconds(30), 30, new Dictionary<string, (long Read, long Write)> { ["0"] = (0, 0) }, cfg);
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            using var drop = conn.CreateCommand();
            drop.CommandText = "DROP TABLE collector_minute;";
            drop.ExecuteNonQuery();
        }
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => harness.Worker.FlushBuckets(cfg, minute2));
        harness.Repo.EnsureSchema();
        harness.Worker.FlushBuckets(cfg, minute2);

        Assert.DoesNotContain(harness.Logger.Entries, entry => entry.Message.Contains("resumed", StringComparison.Ordinal));
        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(minute2, minute2.AddMinutes(1), ["1"]).MonitoredMinutes);
        RunMinute(harness.Worker, start.AddMinutes(3), cfg, disk1Read: true);
        Assert.Contains(harness.Logger.Entries, entry => entry.Message.Contains("resumed after 3 unmeasured minutes", StringComparison.Ordinal));
    }

    [Fact]
    public void OneUnmeasuredMinute_IsRecordedButNotLoggedAsAnOutage()
    {
        // A removable disk pulled mid-minute misses that minute's later readings, then leaves at the next scan.
        using var harness = Create(new FakeReader([]));
        var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "usb.BBBB", "SERIAL-B")], start);

        RunMinute(harness.Worker, start, new AppConfig(), disk1Read: false);
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A")], start.AddMinutes(1));
        RunMinute(harness.Worker, start.AddMinutes(1), new AppConfig(), disk1Read: false);

        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(start, start.AddMinutes(1), ["1"]).MonitoredMinutes);
        Assert.Equal(1, harness.Repo.GetMonitoringCoverage(start.AddMinutes(1), start.AddMinutes(2), ["1"]).MonitoredMinutes);
        Assert.DoesNotContain(harness.Logger.Entries, entry => entry.Level >= LogLevel.Information && entry.Message.Contains("disk 1", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DriveThatIsNotMonitored_IsNotRecorded_AndItsMinutesAreUnmeasuredRatherThanIdle()
    {
        using var harness = Create(new FakeReader([]));
        var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var monitored = new AppConfig { DiskMonitoring = { ["1"] = true } };
        var byDefault = new AppConfig();
        DiskInfo hdd = Detected(1, "eui.BBBB", "SERIAL-B");
        hdd.MediaType = DiskMediaType.Hdd;
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), hdd], start);

        // Disk 1, a hard disk, writes 4 MB in each of nine minutes and is monitored except in the middle three.
        for (int minute = 0; minute < 9; minute++)
            RunMinute(harness.Worker, start.AddMinutes(minute), minute is >= 3 and < 6 ? byDefault : monitored, disk1Read: true);
        DateTime pause = start.AddMinutes(3), resume = start.AddMinutes(6), end = start.AddMinutes(9);

        Assert.Equal(0, harness.Repo.GetDiskTotals("1", pause, resume).Write);
        Assert.DoesNotContain(harness.Repo.GetLiveDiskSamples("1", start), sample => sample.TimestampUtc >= pause && sample.TimestampUtc < resume);
        Assert.Equal(0, harness.Repo.GetMonitoringCoverage(pause, resume, ["1"]).MonitoredMinutes);
        Assert.Equal(9, harness.Repo.GetMonitoringCoverage(start, end, ["0"]).MonitoredMinutes);
        // The write rate is the one measured on either side, not diluted by the minutes left out.
        MonitoringRateStats rate = harness.Repo.GetRecentDiskWriteRate("1", end, 90);
        Assert.Equal((6, 9), (rate.MonitoredMinutes, rate.RequestedMinutes));
        Assert.Equal(4_000_000 * 60.0, rate.MonitoredBytesPerHour);
        // Leaving a drive out on purpose is not an outage, and monitoring it again is not a recovery.
        Assert.DoesNotContain(harness.Logger.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public void ProcessReader_IgnoresOnlyLettersNoMonitoredDriveHolds()
    {
        var reader = new FakeProcessReader("ETW");
        using var harness = Create(new FakeReader([]));
        SetField(harness.Worker, "_procReader", reader);
        // D: spans both drives, and disk 7 has not been scanned yet. The counters name no letters at all.
        harness.Worker.ReadVolumeDisks = () => new Dictionary<string, int[]> { ["C:"] = [0], ["D:"] = [0, 1], ["E:"] = [1], ["F:"] = [7] };
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "eui.BBBB", "SERIAL-B")], DateTime.UtcNow);

        harness.Worker.SampleOnce(1, new AppConfig { DiskMonitoring = { ["1"] = false }, EnableControllerErrorAlerts = false });
        Assert.Equal(["E:"], reader.IgnoredVolumes);

        harness.Worker.SampleOnce(1, new AppConfig { EnableControllerErrorAlerts = false });
        Assert.Empty(reader.IgnoredVolumes!);
    }

    [Fact]
    public void FindUnmonitoredDiskNumbers_LeavesHardDisksAndVirtualDisksAloneFromTheFirstScan()
    {
        using var harness = Create(new FakeReader([]));
        DiskInfo ssd = Detected(0, "eui.AAAA", "SERIAL-A"), hdd = Detected(1, "eui.BBBB", "SERIAL-B"), ramDisk = Detected(2, "eui.CCCC", "");
        (ssd.MediaType, hdd.MediaType, ramDisk.MediaType) = (DiskMediaType.Ssd, DiskMediaType.Hdd, DiskMediaType.Virtual);

        Assert.Equal([1, 2], harness.Worker.FindUnmonitoredDiskNumbers([ssd, hdd, ramDisk]).Order());

        harness.Worker.ApplyDetectedDisks([ssd, hdd, ramDisk], DateTime.UtcNow);
        GetField<ConfigStore>(harness.Worker, "_configStore").Update(cfg => cfg.DiskMonitoring["1"] = true);
        Assert.Equal([2], harness.Worker.FindUnmonitoredDiskNumbers([ssd, hdd, ramDisk]));
    }

    [Fact]
    public void FindUnmonitoredDiskNumbers_FollowsTheDriveAndCoversDrivesThatCannotBeIdentified()
    {
        using var harness = Create(new FakeReader([]));
        harness.Worker.ApplyDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "eui.BBBB", "SERIAL-B")], DateTime.UtcNow);
        // Windows renumbered both drives, and describes neither disk 5 nor disk 6, which it runs from.
        List<DiskInfo> scan =
        [
            Detected(0, "eui.BBBB", "SERIAL-B"),
            Detected(1, "eui.AAAA", "SERIAL-A"),
            new() { DiskId = "5", InstanceName = "5 F:", DeviceNumber = 5, Volumes = "F:" },
            new() { DiskId = "6", InstanceName = "6 C:", DeviceNumber = 6, Volumes = Environment.GetEnvironmentVariable("SystemDrive")! },
        ];

        Assert.Equal([5], harness.Worker.FindUnmonitoredDiskNumbers(scan));

        GetField<ConfigStore>(harness.Worker, "_configStore").Update(cfg => cfg.DiskMonitoring["1"] = false);
        Assert.Equal([0, 5, 6], harness.Worker.FindUnmonitoredDiskNumbers(scan).Order());
    }

    /// <summary>Four 15-second samples (disk 0 idle; disk 1 writing 1 MB each when read) and the minute's flush.</summary>
    private static void RunMinute(CollectorWorker worker, DateTime minuteUtc, AppConfig cfg, bool disk1Read)
    {
        for (int sample = 1; sample <= 4; sample++)
        {
            var deltas = new Dictionary<string, (long Read, long Write)> { ["0"] = (0, 0) };
            if (disk1Read)
                deltas["1"] = (0, 1_000_000);
            worker.ProcessDiskDeltas(minuteUtc.AddSeconds(sample * 15 - 1), 15, deltas, cfg);
        }
        worker.FlushBuckets(cfg, minuteUtc);
    }

    private static DiskInfo Detected(int number, string uniqueId, string serial, string? instance = null) => new()
    {
        DiskId = number.ToString(System.Globalization.CultureInfo.InvariantCulture),
        InstanceName = instance ?? $"{number}",
        DeviceNumber = number,
        UniqueId = uniqueId,
        SerialNumber = serial,
        SizeBytes = 1_000_000,
        MediaType = DiskMediaType.Ssd,
        HasStorageMetadata = true,
    };

    private static T GetField<T>(CollectorWorker worker, string name)
        => (T)typeof(CollectorWorker).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(worker)!;

    private static void SetField(CollectorWorker worker, string name, object value)
        => typeof(CollectorWorker).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(worker, value);

    private Harness Create(FakeReader reader)
    {
        var repo = new MonitorRepository(_dbPath);
        repo.EnsureSchema();
        var config = new ConfigStore(_configPath);
        var logger = new ListLogger<CollectorWorker>();
        return new Harness(new CollectorWorker(logger, config, repo, reader, _ => null), repo, config, logger);
    }

    private Harness CreateWithReaders(
        Func<DiskActivityMonitor.Core.Collection.IProcessIoReader?> etw,
        Func<DiskActivityMonitor.Core.Collection.IProcessIoReader> fallback)
    {
        var repo = new MonitorRepository(_dbPath);
        repo.EnsureSchema();
        var config = new ConfigStore(_configPath);
        var logger = new ListLogger<CollectorWorker>();
        return new Harness(new CollectorWorker(logger, config, repo, new FakeReader([]), _ => etw(), fallback), repo, config, logger);
    }

    private sealed class FakeReader : IDiskControllerErrorReader
    {
        private readonly IReadOnlyList<DiskControllerErrorSummary>? _result;
        private readonly Exception? _error;
        public int Calls { get; private set; }
        public DateTime LastSinceUtc { get; private set; }
        public TaskCompletionSource Called { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public FakeReader(IReadOnlyList<DiskControllerErrorSummary> result) => _result = result;
        public FakeReader(Exception error) => _error = error;

        public IReadOnlyList<DiskControllerErrorSummary> ReadSince(DateTime sinceUtc)
        {
            Calls++;
            LastSinceUtc = sinceUtc;
            Called.TrySetResult();
            if (_error is not null) throw _error;
            return _result!;
        }
    }

    private sealed class EmptyProcessReader : DiskActivityMonitor.Core.Collection.IProcessIoReader
    {
        public string Description => "test";
        public Dictionary<string, (long Read, long Write)> SampleDeltas() => [];
        public void Dispose() { }
    }

    /// <summary>A process reader whose counted I/O and failure the test controls.</summary>
    private sealed class FakeProcessReader(string description) : DiskActivityMonitor.Core.Collection.IProcessIoReader
    {
        public string Description { get; } = description;
        public DiskActivityMonitor.Core.Collection.ProcessIoReaderFailure? Failure { get; set; }
        public Dictionary<string, (long Read, long Write)> Pending { get; set; } = [];
        public List<DiskActivityMonitor.Core.Collection.FileTargetDelta> PendingFiles { get; } = [];
        public bool Disposed { get; private set; }
        public (bool Enabled, int Limit)? FileTargets { get; private set; }
        public IReadOnlyCollection<string>? IgnoredVolumes { get; private set; }
        public int Samples { get; private set; }
        public Action? OnFirstSample { get; set; }

        public void ConfigureFileTargets(bool enabled, int trackingLimit) => FileTargets = (enabled, trackingLimit);

        public void IgnoreVolumes(IReadOnlyCollection<string> volumes) => IgnoredVolumes = volumes;

        public Dictionary<string, (long Read, long Write)> SampleDeltas()
        {
            if (Samples++ == 0)
                OnFirstSample?.Invoke();
            var deltas = Pending;
            Pending = [];
            return deltas;
        }

        public IReadOnlyCollection<DiskActivityMonitor.Core.Collection.FileTargetDelta> SampleFileTargetDeltas()
        {
            var deltas = PendingFiles.ToList();
            PendingFiles.Clear();
            return deltas;
        }

        public void Dispose() => Disposed = true;
    }

    private sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<LogEntry> Entries { get; } = [];
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
        private sealed class NullScope : IDisposable { public static NullScope Instance { get; } = new(); public void Dispose() { } }
    }

    private sealed class Harness(CollectorWorker worker, MonitorRepository repo, ConfigStore config, ListLogger<CollectorWorker> logger) : IDisposable
    {
        public CollectorWorker Worker { get; } = worker;
        public MonitorRepository Repo { get; } = repo;
        public ListLogger<CollectorWorker> Logger { get; } = logger;
        public void Dispose() => config.Dispose();
    }
}
