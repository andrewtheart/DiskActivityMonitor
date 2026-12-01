using DiskActivityMonitor.Core;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Tests;

/// <summary>
/// Tests for MonitorRepository using an in-memory SQLite database.
/// Each test gets a fresh database via <see cref="CreateRepo"/>.
/// </summary>
public class MonitorRepositoryTests : IDisposable
{
    private readonly string _dbPath;

    public MonitorRepositoryTests()
    {
        // Use a unique temp file per test instance to avoid cross-test interference.
        _dbPath = Path.Combine(Path.GetTempPath(), $"dam_test_{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        // Clean up the temp database files.
        foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dbPath) + "*"))
            try { File.Delete(f); } catch { }
    }

    private MonitorRepository CreateRepo()
    {
        var repo = new MonitorRepository(databasePath: _dbPath);
        repo.EnsureSchema();
        return repo;
    }

    // ────────────────────────────────────────── Schema / Migration

    [Fact]
    public void EnsureSchema_CanBeCalledTwice()
    {
        var repo = CreateRepo();
        repo.EnsureSchema(); // second call should be a no-op
    }

    [Fact]
    public void ReadOnlyRepository_AllowsReadsAndRejectsWrites()
    {
        var writable = CreateRepo();
        writable.UpsertDisks([new DiskInfo { DiskId = "0", InstanceName = "0 C:" }]);

        var readOnly = new MonitorRepository(_dbPath, readOnly: true);

        Assert.Single(readOnly.GetDisks());
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() =>
            readOnly.InsertAlert(new AlertRecord
            {
                TimestampUtc = DateTime.UtcNow,
                Severity = AlertSeverity.Info,
                RuleKey = "read-only-test",
                Title = "test",
                Message = "test",
            }));
    }

    // ────────────────────────────────────────── Disk CRUD

    [Fact]
    public void UpsertDisks_InsertsAndUpdates()
    {
        var repo = CreateRepo();

        var disk = new DiskInfo
        {
            DiskId = "0",
            InstanceName = "0 C:",
            FriendlyName = "Samsung 990 PRO",
            Volumes = "C:",
            MediaType = DiskMediaType.Ssd,
            SizeBytes = 2_000_000_000_000,
            SerialNumber = "SN123",
            WearPercent = 5,
            LifetimeBytesWritten = 1_000_000_000_000,
            LifetimeBytesRead = 2_000_000_000_000,
        };

        repo.UpsertDisks([disk]);
        var disks = repo.GetDisks();
        Assert.Single(disks);
        Assert.Equal("Samsung 990 PRO", disks[0].FriendlyName);
        Assert.Equal(5, disks[0].WearPercent);
        Assert.Equal(1_000_000_000_000, disks[0].LifetimeBytesWritten);

        // Update the disk
        disk.FriendlyName = "Samsung 990 PRO 2TB";
        disk.WearPercent = 10;
        repo.UpsertDisks([disk]);
        disks = repo.GetDisks();
        Assert.Single(disks);
        Assert.Equal("Samsung 990 PRO 2TB", disks[0].FriendlyName);
        Assert.Equal(10, disks[0].WearPercent);
    }

    [Fact]
    public void UpsertDisks_NullLifetimeBytes_PreservesExisting()
    {
        var repo = CreateRepo();

        // First insert with lifetime bytes
        repo.UpsertDisks([new DiskInfo
        {
            DiskId = "0", InstanceName = "0 C:", MediaType = DiskMediaType.Ssd,
            LifetimeBytesWritten = 500_000_000_000,
        }]);

        // Second upsert with null lifetime bytes (e.g. SMART read failed)
        repo.UpsertDisks([new DiskInfo
        {
            DiskId = "0", InstanceName = "0 C:", MediaType = DiskMediaType.Ssd,
            LifetimeBytesWritten = null,
        }]);

        var disks = repo.GetDisks();
        Assert.Equal(500_000_000_000, disks[0].LifetimeBytesWritten);
    }

    // ────────────────────────────────────────── Disk Samples

    [Fact]
    public void AddDiskSamples_And_GetDiskTotals()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = now, DiskId = "0", ReadBytes = 1000, WriteBytes = 2000 },
            new DiskSample { TimestampUtc = now.AddMinutes(1), DiskId = "0", ReadBytes = 500, WriteBytes = 1500 },
        ]);

        var (read, write) = repo.GetDiskTotals("0", now.AddMinutes(-1), now.AddMinutes(5));
        Assert.Equal(1500, read);
        Assert.Equal(3500, write);
    }

    [Fact]
    public void AddDiskSamples_SameMinute_Accumulates()
    {
        var repo = CreateRepo();
        var ts = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.AddDiskSamples([new DiskSample { TimestampUtc = ts, DiskId = "0", ReadBytes = 100, WriteBytes = 200 }]);
        repo.AddDiskSamples([new DiskSample { TimestampUtc = ts, DiskId = "0", ReadBytes = 300, WriteBytes = 400 }]);

        var (read, write) = repo.GetDiskTotals("0", ts, ts.AddMinutes(1));
        Assert.Equal(400, read);   // 100 + 300
        Assert.Equal(600, write);  // 200 + 400
    }

    [Fact]
    public void GetDiskMinuteTotals_MultipleDisks_GroupsByMinute()
    {
        var repo = CreateRepo();
        var start = new DateTime(2026, 8, 7, 12, 0, 0, DateTimeKind.Utc);
        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = start, DiskId = "0", ReadBytes = 100, WriteBytes = 200 },
            new DiskSample { TimestampUtc = start, DiskId = "1", ReadBytes = 300, WriteBytes = 400 },
            new DiskSample { TimestampUtc = start.AddMinutes(1), DiskId = "0", ReadBytes = 500, WriteBytes = 600 },
            new DiskSample { TimestampUtc = start, DiskId = "2", ReadBytes = 9_000, WriteBytes = 9_000 },
        ]);

        List<long> totals = repo.GetDiskMinuteTotals(["0", "1"], start, start.AddMinutes(2));

        Assert.Equal([1_000L, 1_100L], totals);
        Assert.Equal([1_100L], repo.GetDiskMinuteTotals("0", start.AddMinutes(1), start.AddMinutes(2)));
        Assert.Empty(repo.GetDiskMinuteTotals([], start, start.AddMinutes(2)));
    }

    [Fact]
    public void LiveDiskSamples_AreOrderedFilteredAndPruned()
    {
        var repo = CreateRepo();
        var now = new DateTime(2026, 8, 6, 12, 0, 0, DateTimeKind.Utc);

        repo.AddLiveDiskSamples(
        [
            new LiveDiskSample { TimestampUtc = now.AddMinutes(-20), DiskId = "0", ElapsedMilliseconds = 5000, ReadBytes = 1, WriteBytes = 2 },
            new LiveDiskSample { TimestampUtc = now.AddSeconds(-5), DiskId = "0", ElapsedMilliseconds = 5000, ReadBytes = 30, WriteBytes = 40 },
            new LiveDiskSample { TimestampUtc = now.AddSeconds(-10), DiskId = "0", ElapsedMilliseconds = 4500, ReadBytes = 10, WriteBytes = 20 },
            new LiveDiskSample { TimestampUtc = now.AddSeconds(-5), DiskId = "1", ElapsedMilliseconds = 5000, ReadBytes = 99, WriteBytes = 99 },
        ], now.AddMinutes(-15));

        var samples = repo.GetLiveDiskSamples("0", now.AddMinutes(-15));

        Assert.Equal(2, samples.Count);
        Assert.Equal(now.AddSeconds(-10), samples[0].TimestampUtc);
        Assert.Equal(4500, samples[0].ElapsedMilliseconds);
        Assert.Equal((10L, 20L), (samples[0].ReadBytes, samples[0].WriteBytes));
        Assert.Equal(now.AddSeconds(-5), samples[1].TimestampUtc);
        Assert.DoesNotContain(samples, sample => sample.ReadBytes == 1);
        Assert.Empty(repo.GetLiveDiskSamples("1", now));
    }

    [Fact]
    public void AddLiveDiskSamples_EmptyBatchDoesNothing()
    {
        var repo = CreateRepo();

        repo.AddLiveDiskSamples([], DateTime.UtcNow);

        Assert.Empty(repo.GetLiveDiskSamples("0", DateTime.UnixEpoch));
    }

    [Fact]
    public void GetDiskTotals_NoDiskData_ReturnsZero()
    {
        var repo = CreateRepo();
        var now = DateTime.UtcNow;
        var (read, write) = repo.GetDiskTotals("nonexistent", now.AddHours(-1), now);
        Assert.Equal(0, read);
        Assert.Equal(0, write);
    }

    [Fact]
    public void AlertRuleSnooze_IsScopedAndExpires()
    {
        var repo = CreateRepo();
        DateTime now = new(2026, 8, 7, 12, 0, 0, DateTimeKind.Utc);

        repo.SnoozeAlertRule("endurance-health:0", now.AddHours(1));

        Assert.True(repo.IsAlertRuleSnoozed("endurance-health:0", now));
        Assert.False(repo.IsAlertRuleSnoozed("endurance-health:1", now));
        Assert.Equal(now.AddHours(1), repo.GetAlertRuleSnoozeUntil("endurance-health:0", now));
        Assert.False(repo.IsAlertRuleSnoozed("endurance-health:0", now.AddHours(2)));
        Assert.Null(repo.GetAlertRuleSnoozeUntil("endurance-health:0", now.AddHours(2)));
    }

    [Fact]
    public void GetEarliestSample_ReturnsMostAncientTimestamp()
    {
        var repo = CreateRepo();
        var t1 = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = t2, DiskId = "0", WriteBytes = 1 },
            new DiskSample { TimestampUtc = t1, DiskId = "0", WriteBytes = 1 },
        ]);

        Assert.Equal(t1, repo.GetEarliestSample("0"));
    }

    [Fact]
    public void GetEarliestSample_NoDiskData_ReturnsNull()
    {
        var repo = CreateRepo();
        Assert.Null(repo.GetEarliestSample("missing"));
    }

    [Fact]
    public void MonitoringCoverage_CountsHeartbeatsOnceAndUsesDiskRowsForHistoricalFallback()
    {
        var repo = CreateRepo();
        var start = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.AddCollectorHeartbeat(start);
        repo.AddCollectorHeartbeat(start);
        repo.AddCollectorHeartbeat(start.AddMinutes(1));
        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = start.AddMinutes(1), DiskId = "0", WriteBytes = 1 },
            new DiskSample { TimestampUtc = start.AddMinutes(2), DiskId = "0", WriteBytes = 1 },
            new DiskSample { TimestampUtc = start.AddMinutes(2), DiskId = "1", WriteBytes = 1 },
        ]);

        MonitoringCoverage coverage = repo.GetMonitoringCoverage(start, start.AddMinutes(4));

        Assert.Equal(3, coverage.MonitoredMinutes);
        Assert.Equal(4, coverage.RequestedMinutes);
        Assert.Equal(0.75, coverage.Fraction);
        Assert.Equal(75, coverage.Percent);
    }

    [Fact]
    public void MonitoringCoverage_HandlesEmptyAndClampsRowsToRequestedRange()
    {
        var repo = CreateRepo();
        var start = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        MonitoringCoverage empty = repo.GetMonitoringCoverage(start, start);
        Assert.Equal(default, empty);
        Assert.Equal(0, empty.Fraction);
        Assert.Equal(0, empty.Percent);

        repo.AddCollectorHeartbeat(start);
        repo.AddCollectorHeartbeat(start.AddMinutes(1));
        MonitoringCoverage coverage = repo.GetMonitoringCoverage(start, start.AddSeconds(30));

        Assert.Equal(1, coverage.MonitoredMinutes);
        Assert.Equal(1, coverage.RequestedMinutes);
        Assert.Equal(1, coverage.Fraction);
    }

    [Fact]
    public void PruneOlderThan_RemovesCollectorHeartbeats()
    {
        var repo = CreateRepo();
        var start = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        repo.AddCollectorHeartbeat(start);
        repo.AddCollectorHeartbeat(start.AddMinutes(1));

        int removed = repo.PruneOlderThan(start.AddMinutes(1));

        Assert.Equal(1, removed);
        Assert.Equal(1, repo.GetMonitoringCoverage(start, start.AddMinutes(2)).MonitoredMinutes);
    }

    [Fact]
    public void RecentDiskWriteRate_CountsUnmeasuredMinutesBeforeTheDisksFirstReading()
    {
        // A disk whose counters failed from the start must not show full coverage over its later minutes only.
        var repo = CreateRepo();
        var start = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        for (int minute = 0; minute < 4; minute++)
            repo.AddCollectorHeartbeat(start.AddMinutes(minute));
        repo.AddDiskGapMinutes(start, ["1"]);
        repo.AddDiskGapMinutes(start.AddMinutes(1), ["1"]);
        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = start.AddMinutes(2), DiskId = "1", WriteBytes = 10 },
            new DiskSample { TimestampUtc = start.AddMinutes(3), DiskId = "1", WriteBytes = 10 },
        ]);

        MonitoringRateStats rate = repo.GetRecentDiskWriteRate("1", start.AddMinutes(4), 90);

        Assert.Equal(4, rate.RequestedMinutes);
        Assert.Equal(2, rate.MonitoredMinutes);
        Assert.False(rate.HasHighCoverage);
    }

    [Fact]
    public void DiskGapMinutes_LeaveTheDisksMinutesOutOfCoverageRateAndThroughput()
    {
        // Issue #12: a minute a disk went unmeasured is missing data for that disk, not idle time.
        var repo = CreateRepo();
        var start = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        for (int minute = 0; minute < 4; minute++)
        {
            repo.AddCollectorHeartbeat(start.AddMinutes(minute));
            repo.AddDiskSamples([
                new DiskSample { TimestampUtc = start.AddMinutes(minute), DiskId = "0", WriteBytes = 100 },
                new DiskSample { TimestampUtc = start.AddMinutes(minute), DiskId = "1", WriteBytes = 10 },
            ]);
        }
        // Disk 1 was read for part of minute 2 (its bytes are stored) and not at all in minute 3.
        repo.AddDiskGapMinutes(start.AddMinutes(2), ["1"]);
        repo.AddDiskGapMinutes(start.AddMinutes(3), ["1", "1"]);
        DateTime end = start.AddMinutes(4);

        Assert.Equal(4, repo.GetMonitoringCoverage(start, end).MonitoredMinutes);
        Assert.Equal(4, repo.GetMonitoringCoverage(start, end, ["0"]).MonitoredMinutes);
        Assert.Equal(2, repo.GetMonitoringCoverage(start, end, ["1"]).MonitoredMinutes);
        Assert.Equal(2, repo.GetMonitoringCoverage(start, end, ["0", "1"]).MonitoredMinutes);

        MonitoringRateStats disk1 = repo.GetRecentDiskWriteRate("1", end, 90);
        Assert.Equal(20, disk1.TotalBytes);
        Assert.Equal(2, disk1.MonitoredMinutes);
        Assert.Equal(600, disk1.MonitoredBytesPerHour);
        Assert.False(disk1.HasHighCoverage);
        MonitoringRateStats both = repo.GetDiskWriteRate(["0", "1"], start, end, 50);
        Assert.Equal(220, both.TotalBytes);
        Assert.True(both.HasHighCoverage);
        Assert.Equal([110L, 110L], repo.GetDiskMinuteTotals(["0", "1"], start, end));
        Assert.Equal(4, repo.GetDiskMinuteTotals(["0"], start, end).Count);

        // 6 disk rows and 3 heartbeats from minutes 0-2, plus disk 1's gap row for minute 2.
        Assert.Equal(10, repo.PruneOlderThan(start.AddMinutes(3)));
        Assert.Equal(0, repo.GetMonitoringCoverage(start, end, ["1"]).MonitoredMinutes);
    }

    [Fact]
    public void RecentDiskWriteRate_NoHistory_ReturnsDefault()
    {
        var repo = CreateRepo();
        Assert.Equal(default, repo.GetRecentDiskWriteRate("0", DateTime.UtcNow, 90));
    }

    [Fact]
    public void RecentDiskWriteRate_UsesMonitoredMinutesAndCoverageGate()
    {
        var repo = CreateRepo();
        var start = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        repo.AddDiskSamples([new DiskSample { TimestampUtc = start, DiskId = "0", WriteBytes = 600 }]);
        repo.AddCollectorHeartbeat(start);
        repo.AddCollectorHeartbeat(start.AddMinutes(1));

        MonitoringRateStats rate = repo.GetRecentDiskWriteRate("0", start.AddMinutes(4), 90);

        Assert.Equal(2, rate.MonitoredMinutes);
        Assert.Equal(4, rate.RequestedMinutes);
        Assert.Equal(18_000, rate.MonitoredBytesPerHour);
        Assert.Equal(9_000, rate.CalendarBytesPerHour);
        Assert.False(rate.HasHighCoverage);
    }

    [Fact]
    public void RecentDiskWriteRate_UsesConfiguredTrailingWindowForLongHistory()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 10, 12, 0, 0, DateTimeKind.Utc);
        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = now.AddDays(-8), DiskId = "0", WriteBytes = 1_000_000 },
            new DiskSample { TimestampUtc = now.AddMinutes(-1), DiskId = "0", WriteBytes = 600 },
        ]);
        repo.AddCollectorHeartbeat(now.AddMinutes(-1));

        MonitoringRateStats rate = repo.GetRecentDiskWriteRate("0", now, 0, coverageWindowDays: 2);

        Assert.Equal(600, rate.TotalBytes);
        Assert.Equal(1, rate.MonitoredMinutes);
        Assert.Equal(2 * 24 * 60, rate.RequestedMinutes);
        Assert.False(rate.HasHighCoverage);
    }

    [Fact]
    public void GetHourlyDiskTotals_GroupsByHour()
    {
        var repo = CreateRepo();
        var h1 = new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = h1, DiskId = "0", ReadBytes = 100, WriteBytes = 200 },
            new DiskSample { TimestampUtc = h1.AddMinutes(30), DiskId = "0", ReadBytes = 50, WriteBytes = 80 },
            new DiskSample { TimestampUtc = h1.AddHours(1), DiskId = "0", ReadBytes = 10, WriteBytes = 20 },
        ]);

        var hourly = repo.GetHourlyDiskTotals("0", h1, h1.AddHours(2));
        Assert.Equal(2, hourly.Count);
        Assert.Equal(150, hourly[0].Read);
        Assert.Equal(280, hourly[0].Write);
        Assert.Equal(10, hourly[1].Read);
        Assert.Equal(20, hourly[1].Write);
    }

    [Fact]
    public void GetDiskWriteBuckets_GroupsRelativeToRangeStartAndMarksBucketEnds()
    {
        var repo = CreateRepo();
        var start = new DateTime(2025, 6, 1, 10, 5, 0, DateTimeKind.Utc);

        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = start, DiskId = "0", WriteBytes = 100 },
            new DiskSample { TimestampUtc = start.AddMinutes(14), DiskId = "0", WriteBytes = 200 },
            new DiskSample { TimestampUtc = start.AddMinutes(15), DiskId = "0", WriteBytes = 400 },
            new DiskSample { TimestampUtc = start.AddMinutes(50), DiskId = "0", WriteBytes = 800 },
        ]);

        var buckets = repo.GetDiskWriteBuckets(
            "0", start, start.AddMinutes(40), TimeSpan.FromMinutes(15));

        Assert.Equal(2, buckets.Count);
        Assert.Equal((start.AddMinutes(15), 300L), buckets[0]);
        Assert.Equal((start.AddMinutes(30), 400L), buckets[1]);
    }

    [Fact]
    public void GetDiskWriteBuckets_EmptyOrInvalidRangeReturnsNoBuckets()
    {
        var repo = CreateRepo();
        var start = new DateTime(2025, 6, 1, 10, 5, 0, DateTimeKind.Utc);

        Assert.Empty(repo.GetDiskWriteBuckets("0", start, start.AddHours(1), TimeSpan.Zero));
        Assert.Empty(repo.GetDiskWriteBuckets("0", start, start, TimeSpan.FromMinutes(1)));
    }

    // ────────────────────────────────────────── Process Samples

    [Fact]
    public void AddProcessSamples_And_GetTopProcesses()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.AddProcessSamples([
            new ProcessIoSample { TimestampUtc = now, ProcessName = "chrome", ReadBytes = 100, WriteBytes = 5000 },
            new ProcessIoSample { TimestampUtc = now, ProcessName = "vscode", ReadBytes = 200, WriteBytes = 3000 },
            new ProcessIoSample { TimestampUtc = now, ProcessName = "notepad", ReadBytes = 50, WriteBytes = 100 },
        ]);

        var top = repo.GetTopProcesses(now.AddMinutes(-1), now.AddMinutes(1), topN: 2);
        Assert.Equal(2, top.Count);
        Assert.Equal("chrome", top[0].ProcessName);
        Assert.Equal(5000, top[0].WriteBytes);
        Assert.Equal("vscode", top[1].ProcessName);
    }

    [Fact]
    public void GetTopProcesses_ExcludedNamesSkipBeforeTheLimit_AndKeepNegativeLimitUnlimited()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        repo.AddProcessSamples([
            new ProcessIoSample { TimestampUtc = now, ProcessName = "éditeur", WriteBytes = 900 },
            new ProcessIoSample { TimestampUtc = now, ProcessName = "chrome", WriteBytes = 800 },
            new ProcessIoSample { TimestampUtc = now, ProcessName = "vscode", WriteBytes = 700 },
            new ProcessIoSample { TimestampUtc = now, ProcessName = "notepad", WriteBytes = 600 },
        ]);
        DateTime from = now.AddMinutes(-1), to = now.AddMinutes(1);
        string[] Names(List<ProcessRank> ranks) => ranks.Select(rank => rank.ProcessName).ToArray();
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Éditeur", "absent" };

        Assert.Equal(["chrome", "vscode"], Names(repo.GetTopProcesses(from, to, topN: 2, excludedNames: excluded)));
        Assert.Empty(repo.GetTopProcesses(from, to, topN: 0, excludedNames: excluded));
        Assert.Equal(["chrome", "vscode", "notepad"], Names(repo.GetTopProcesses(from, to, topN: -1, excludedNames: excluded)));
        Assert.Equal(4, repo.GetTopProcesses(from, to, topN: -1, excludedNames: new HashSet<string>()).Count);
        Assert.Equal(4, repo.GetTopProcesses(from, to, topN: -1).Count);
    }

    [Fact]
    public void GetProcessWrite_ReturnsSumForNamedProcess()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.AddProcessSamples([
            new ProcessIoSample { TimestampUtc = now, ProcessName = "chrome", WriteBytes = 1000 },
            new ProcessIoSample { TimestampUtc = now.AddMinutes(1), ProcessName = "chrome", WriteBytes = 2000 },
        ]);

        Assert.Equal(3000, repo.GetProcessWrite("chrome", now.AddMinutes(-1), now.AddMinutes(5)));
    }

    [Fact]
    public void GetAllProcessesWrite_SumsAcrossAllProcesses()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.AddProcessSamples([
            new ProcessIoSample { TimestampUtc = now, ProcessName = "a", WriteBytes = 100 },
            new ProcessIoSample { TimestampUtc = now, ProcessName = "b", WriteBytes = 200 },
        ]);

        Assert.Equal(300, repo.GetAllProcessesWrite(now.AddMinutes(-1), now.AddMinutes(1)));
    }

    [Fact]
    public void GetKnownProcessNames_ReturnsDistinctNames()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.AddProcessSamples([
            new ProcessIoSample { TimestampUtc = now, ProcessName = "chrome", WriteBytes = 1 },
            new ProcessIoSample { TimestampUtc = now.AddMinutes(1), ProcessName = "chrome", WriteBytes = 1 },
            new ProcessIoSample { TimestampUtc = now, ProcessName = "vscode", WriteBytes = 1 },
        ]);

        var names = repo.GetKnownProcessNames();
        Assert.Equal(2, names.Count);
        Assert.Contains("chrome", names);
        Assert.Contains("vscode", names);
    }

    // ────────────────────────────────────────── Alerts

    [Fact]
    public void InsertAlert_And_GetRecentAlerts()
    {
        var repo = CreateRepo();
        var now = DateTime.UtcNow;

        var alert = new AlertRecord
        {
            TimestampUtc = now,
            Severity = AlertSeverity.Warning,
            RuleKey = "test-rule",
            Title = "Test Alert",
            Message = "Something happened",
            Value = 1000,
            Threshold = 500,
        };

        var id = repo.InsertAlert(alert);
        Assert.True(id > 0);

        var recent = repo.GetRecentAlerts(10);
        Assert.Single(recent);
        Assert.Equal("test-rule", recent[0].RuleKey);
        Assert.Equal("Test Alert", recent[0].Title);
        Assert.Equal(AlertSeverity.Warning, recent[0].Severity);
        Assert.False(recent[0].Acknowledged);
    }

    [Fact]
    public void GetRecentAlerts_WithSinceUtc_FiltersOlderAlerts()
    {
        var repo = CreateRepo();
        var old = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var recent = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.InsertAlert(new AlertRecord { TimestampUtc = old, RuleKey = "old", Title = "Old", Message = "m", Value = 0, Threshold = 0 });
        repo.InsertAlert(new AlertRecord { TimestampUtc = recent, RuleKey = "new", Title = "New", Message = "m", Value = 0, Threshold = 0 });

        var result = repo.GetRecentAlerts(10, sinceUtc: new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Single(result);
        Assert.Equal("new", result[0].RuleKey);
    }

    [Fact]
    public void GetRecentAlerts_UnacknowledgedOnly_FiltersAcknowledged()
    {
        var repo = CreateRepo();
        var now = DateTime.UtcNow;

        var id1 = repo.InsertAlert(new AlertRecord { TimestampUtc = now, RuleKey = "a", Title = "A", Message = "m", Value = 0, Threshold = 0 });
        repo.InsertAlert(new AlertRecord { TimestampUtc = now, RuleKey = "b", Title = "B", Message = "m", Value = 0, Threshold = 0 });

        repo.AcknowledgeAlerts([id1]);

        var unacked = repo.GetRecentAlerts(10, unacknowledgedOnly: true);
        Assert.Single(unacked);
        Assert.Equal("b", unacked[0].RuleKey);
    }

    [Fact]
    public void DismissAndRestoreAlerts_PreservesCompleteHistory()
    {
        var repo = CreateRepo();
        var now = DateTime.UtcNow;
        long dismissedId = repo.InsertAlert(new AlertRecord
        {
            TimestampUtc = now, RuleKey = "dismissed", Title = "Dismissed", Message = "m", Value = 0, Threshold = 0,
        });
        repo.InsertAlert(new AlertRecord
        {
            TimestampUtc = now, RuleKey = "visible", Title = "Visible", Message = "m", Value = 0, Threshold = 0,
        });

        repo.DismissAlerts([dismissedId]);

        Assert.Equal(2, repo.GetRecentAlerts(10).Count);
        Assert.True(repo.GetRecentAlerts(10).Single(a => a.Id == dismissedId).Acknowledged);
        Assert.DoesNotContain(repo.GetRecentAlerts(10, unacknowledgedOnly: true), a => a.Id == dismissedId);

        repo.RestoreAlerts([dismissedId]);

        Assert.False(repo.GetRecentAlerts(10).Single(a => a.Id == dismissedId).Acknowledged);
        Assert.Equal(2, repo.GetRecentAlerts(10, unacknowledgedOnly: true).Count);
    }

    [Fact]
    public void AcknowledgeAlerts_AllAtOnce()
    {
        var repo = CreateRepo();
        var now = DateTime.UtcNow;

        repo.InsertAlert(new AlertRecord { TimestampUtc = now, RuleKey = "a", Title = "A", Message = "m", Value = 0, Threshold = 0 });
        repo.InsertAlert(new AlertRecord { TimestampUtc = now, RuleKey = "b", Title = "B", Message = "m", Value = 0, Threshold = 0 });

        repo.AcknowledgeAlerts(); // null = all
        var unacked = repo.GetRecentAlerts(10, unacknowledgedOnly: true);
        Assert.Empty(unacked);
    }

    [Fact]
    public void AcknowledgeAlertsByRule_OnlyAffectsMatchingRule()
    {
        var repo = CreateRepo();
        var now = DateTime.UtcNow;

        repo.InsertAlert(new AlertRecord { TimestampUtc = now, RuleKey = "ssd-1h:0", Title = "A", Message = "m", Value = 0, Threshold = 0 });
        repo.InsertAlert(new AlertRecord { TimestampUtc = now, RuleKey = "proc-1h:chrome", Title = "B", Message = "m", Value = 0, Threshold = 0 });

        repo.AcknowledgeAlertsByRule("ssd-1h:0");

        var unacked = repo.GetRecentAlerts(10, unacknowledgedOnly: true);
        Assert.Single(unacked);
        Assert.Equal("proc-1h:chrome", unacked[0].RuleKey);
    }

    [Fact]
    public void GetLastAlertTime_ReturnsLatestForRule()
    {
        var repo = CreateRepo();
        var t1 = new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.InsertAlert(new AlertRecord { TimestampUtc = t1, RuleKey = "r1", Title = "T", Message = "m", Value = 0, Threshold = 0 });
        repo.InsertAlert(new AlertRecord { TimestampUtc = t2, RuleKey = "r1", Title = "T", Message = "m", Value = 0, Threshold = 0 });

        Assert.Equal(t2, repo.GetLastAlertTime("r1"));
    }

    [Fact]
    public void GetLastAlertTime_NoAlerts_ReturnsNull()
    {
        var repo = CreateRepo();
        Assert.Null(repo.GetLastAlertTime("nonexistent"));
    }

    // ────────────────────────────────────────── Global Snooze

    [Fact]
    public void GlobalSnooze_ActivatesAndExpires()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var until = now.AddHours(1);

        Assert.False(repo.IsGlobalSnoozeActive(now));

        repo.SnoozeAllAlerts(until);
        Assert.True(repo.IsGlobalSnoozeActive(now));
        Assert.False(repo.IsGlobalSnoozeActive(until.AddSeconds(1)));

        Assert.NotNull(repo.GetGlobalSnoozeUntil(now));
        Assert.Null(repo.GetGlobalSnoozeUntil(until.AddSeconds(1)));
    }

    [Fact]
    public void ClearGlobalSnooze_DeactivatesImmediately()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.SnoozeAllAlerts(now.AddHours(1));
        Assert.True(repo.IsGlobalSnoozeActive(now));

        repo.ClearGlobalSnooze();
        Assert.False(repo.IsGlobalSnoozeActive(now));
    }

    // ────────────────────────────────────────── Process Snooze

    [Fact]
    public void ProcessSnooze_TracksActiveSnoozes()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.SnoozeProcess("chrome", now.AddHours(1));

        var active = repo.GetActiveProcessSnoozes(now);
        Assert.Contains("chrome", active);

        // After expiry
        var expired = repo.GetActiveProcessSnoozes(now.AddHours(2));
        Assert.DoesNotContain("chrome", expired);
    }

    [Fact]
    public void ClearProcessSnooze_RemovesSnooze()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        repo.SnoozeProcess("chrome", now.AddHours(1));
        repo.ClearProcessSnooze("chrome");

        Assert.DoesNotContain("chrome", repo.GetActiveProcessSnoozes(now));
    }

    [Fact]
    public void GetProcessSnoozes_ReturnsActiveWithExpiry()
    {
        var repo = CreateRepo();
        var now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var until = now.AddHours(2);

        repo.SnoozeProcess("chrome", until);
        repo.SnoozeProcess("vscode", until.AddHours(1));

        var snoozes = repo.GetProcessSnoozes(now);
        Assert.Equal(2, snoozes.Count);
    }

    // ────────────────────────────────────────── Suspended Processes

    [Fact]
    public void SuspendedProcesses_AddGetRemove()
    {
        var repo = CreateRepo();
        var now = DateTime.UtcNow;

        var identities = new[]
        {
            new ProcessControl.ProcessIdentity(42, 123456, @"C:\Apps\Chrome\chrome.exe"),
        };
        repo.AddSuspendedProcess("chrome", now, @"C:\Apps\Chrome\chrome.exe", identities);
        var suspended = repo.GetSuspendedProcessNames();
        Assert.Contains("chrome", suspended);

        var withTime = repo.GetSuspendedProcesses();
        Assert.Single(withTime);
        Assert.Equal("chrome", withTime[0].Name);
        var state = Assert.IsType<SuspendedProcessState>(repo.GetSuspendedProcessState("CHROME"));
        Assert.Equal(@"C:\Apps\Chrome\chrome.exe", state.ExecutablePath);
        Assert.Equal(identities[0], Assert.Single(state.ProcessIdentities));

        repo.RemoveSuspendedProcess("chrome");
        Assert.Empty(repo.GetSuspendedProcessNames());
    }

    [Fact]
    public void SuspendedProcesses_PersistResumeDeadlineAndSource()
    {
        var repo = CreateRepo();
        var now = new DateTime(2026, 8, 4, 10, 0, 0, DateTimeKind.Utc);
        var identities = new[] { new ProcessControl.ProcessIdentity(7, 99, @"C:\Apps\writer.exe") };

        repo.AddSuspendedProcess("writer", now, @"C:\Apps\writer.exe", identities, now.AddMinutes(30), SuspendSource.AutoRule);
        repo.AddSuspendedProcess("editor", now, null, identities, null, SuspendSource.Manual);

        var writer = Assert.IsType<SuspendedProcessState>(repo.GetSuspendedProcessState("writer"));
        Assert.Equal(now.AddMinutes(30), writer.ResumeAtUtc);
        Assert.Equal(SuspendSource.AutoRule, writer.Source);
        Assert.False(writer.IsDue(now.AddMinutes(29)));
        Assert.True(writer.IsDue(now.AddMinutes(30)));

        var editor = Assert.IsType<SuspendedProcessState>(repo.GetSuspendedProcessState("editor"));
        Assert.Null(editor.ResumeAtUtc);
        Assert.Equal(SuspendSource.Manual, editor.Source);
        Assert.False(editor.IsDue(now.AddYears(1)));
    }

    [Fact]
    public void SuspendedProcesses_CaseVariantRowsReadAsOneHoldAndAreFoldedOnWrite()
    {
        var repo = CreateRepo();
        var older = new DateTime(2026, 8, 4, 9, 0, 0, DateTimeKind.Utc);
        var a = new ProcessControl.ProcessIdentity(11, 100, @"C:\Apps\Writer.exe");
        var b = new ProcessControl.ProcessIdentity(22, 200, @"C:\Apps\Writer.exe");
        var reusedPid = new ProcessControl.ProcessIdentity(11, 50, @"C:\Apps\Writer.exe");

        // Older versions upserted by exact name, so "Writer" and "writer" could both exist.
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            foreach (var (name, at, identities, resumeAt, source) in new[]
                     {
                         ("Writer", older, new[] { a }, (DateTime?)older.AddMinutes(5), SuspendSource.AutoRule),
                         ("writer", older.AddMinutes(1), new[] { b, reusedPid }, (DateTime?)null, SuspendSource.Manual),
                     })
            {
                using var insert = conn.CreateCommand();
                insert.CommandText = """
                    INSERT INTO suspended_processes(name, suspended_utc, executable_path, process_identities, resume_at_utc, source)
                    VALUES($n, $u, $p, $i, $r, $s);
                    """;
                insert.Parameters.AddWithValue("$n", name);
                insert.Parameters.AddWithValue("$u", new DateTimeOffset(at).ToUnixTimeSeconds());
                insert.Parameters.AddWithValue("$p", @"C:\Apps\Writer.exe");
                insert.Parameters.AddWithValue("$i", System.Text.Json.JsonSerializer.Serialize(identities));
                insert.Parameters.AddWithValue("$r", resumeAt is DateTime due ? new DateTimeOffset(due).ToUnixTimeSeconds() : DBNull.Value);
                insert.Parameters.AddWithValue("$s", (int)source);
                insert.ExecuteNonQuery();
            }
        }

        var merged = Assert.Single(repo.GetSuspendedProcessStates());
        Assert.Equal("Writer", merged.Name);
        Assert.Equal(older, merged.SuspendedUtc);
        Assert.Equal(SuspendSource.AutoRule, merged.Source);
        Assert.Null(merged.ResumeAtUtc); // the indefinite hold wins, so the older row is not resumed early
        Assert.Equal(new[] { a, b }.OrderBy(i => i.ProcessId), merged.ProcessIdentities.OrderBy(i => i.ProcessId));
        var byName = Assert.IsType<SuspendedProcessState>(repo.GetSuspendedProcessState("WRITER"));
        Assert.Equal("Writer", byName.Name);
        Assert.Equal(2, byName.ProcessIdentities.Count);

        repo.UpdateSuspendedProcess("WRITER", current => current);

        using var check = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}");
        check.Open();
        using var count = check.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM suspended_processes;";
        Assert.Equal(1L, (long)count.ExecuteScalar()!);

        repo.RemoveSuspendedProcess("wRiTeR");
        Assert.Empty(repo.GetSuspendedProcessStates());
    }

    [Fact]
    public void UpdateSuspendedProcess_ConcurrentWritersFromSeparateConnectionsKeepEveryIdentity()
    {
        CreateRepo();
        const int writers = 8;
        var failures = new Exception?[writers];
        using var start = new Barrier(writers);
        var threads = Enumerable.Range(0, writers)
            .Select(index => new Thread(() =>
            {
                try
                {
                    // A separate repository per thread stands in for trays in other sessions.
                    var repo = new MonitorRepository(databasePath: _dbPath);
                    var mine = new ProcessControl.ProcessIdentity(1000 + index, index, @"C:\Apps\writer.exe");
                    start.SignalAndWait();
                    repo.UpdateSuspendedProcess("writer", current => current is null
                        ? new SuspendedProcessState("writer", DateTime.UtcNow, null, [mine])
                        : current with { ProcessIdentities = [.. current.ProcessIdentities, mine] });
                }
                catch (Exception ex)
                {
                    failures[index] = ex;
                }
            }))
            .ToList();
        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());

        Assert.All(failures, Assert.Null);
        var state = Assert.IsType<SuspendedProcessState>(CreateRepo().GetSuspendedProcessState("writer"));
        Assert.Equal(writers, state.ProcessIdentities.Count);
    }

    [Fact]
    public void AcknowledgeProcessAlerts_OnlyAffectsMatchingProcess()
    {
        var repo = CreateRepo();
        var now = DateTime.UtcNow;

        repo.InsertAlert(new AlertRecord { TimestampUtc = now, RuleKey = "proc-1h:chrome", Title = "Chrome", Message = "m", Value = 0, Threshold = 0 });
        repo.InsertAlert(new AlertRecord { TimestampUtc = now, RuleKey = "proc-1h:vscode", Title = "VSCode", Message = "m", Value = 0, Threshold = 0 });

        repo.AcknowledgeProcessAlerts("chrome");

        var unacked = repo.GetRecentAlerts(10, unacknowledgedOnly: true);
        Assert.Single(unacked);
        Assert.Equal("proc-1h:vscode", unacked[0].RuleKey);
    }
}
