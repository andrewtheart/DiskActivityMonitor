using DiskActivityMonitor.Cli;
using DiskActivityMonitor.Core;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Tests;

public sealed class CliCoverageTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"dam_cli_coverage_{Guid.NewGuid():N}.db");
    private readonly string _cfg = Path.Combine(Path.GetTempPath(), $"dam_cli_coverage_{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        CliRunner.RepositoryFactory = () => new MonitorRepository();
        CliRunner.ConfigFactory = () => new ConfigStore().Current;
        CliRunner.ConfigStoreFactory = () => new ConfigStore();
        CliRunner.DatabaseStatusProvider = () => default;
        CliRunner.WatchIterationRequested = () => true;
        CliRunner.WatchDelay = Thread.Sleep;
        CliRunner.WatchClear = Console.Clear;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (string file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_db) + "*"))
            try { File.Delete(file); } catch { }
        try { File.Delete(_cfg); } catch { }
    }

    [Fact]
    public void DisksExcludeAndInclude_ChangeWhichDrivesAreMonitoredAndShownByDefault()
    {
        var repo = new MonitorRepository(_db);
        repo.EnsureSchema();
        repo.UpsertDisks([
            new DiskInfo { DiskId = "0", DeviceNumber = 0, InstanceName = "0 C:", FriendlyName = "CLI SSD", Volumes = "C:", MediaType = DiskMediaType.Ssd },
            new DiskInfo { DiskId = "1", DeviceNumber = 1, InstanceName = "1 E:", FriendlyName = "CLI HDD", Volumes = "E:", MediaType = DiskMediaType.Hdd, SerialNumber = "SERIAL-H" },
            new DiskInfo { DiskId = "2", DeviceNumber = 2, InstanceName = "2 R:", FriendlyName = "CLI RAMDISK", Volumes = "R:", MediaType = DiskMediaType.Virtual },
        ]);
        AppConfig Config()
        {
            using var store = new ConfigStore(_cfg);
            return store.Current;
        }
        CliRunner.RepositoryFactory = () => new MonitorRepository(_db);
        CliRunner.ConfigFactory = Config;
        CliRunner.ConfigStoreFactory = () => new ConfigStore(_cfg);
        CliRunner.WatchDelay = _ => { };
        CliRunner.WatchClear = () => { };

        string Run(int exitCode, params string[] args)
        {
            int watchChecks = 0;
            CliRunner.WatchIterationRequested = () => watchChecks++ == 0;
            var output = new StringWriter();
            (TextWriter originalOut, TextWriter originalError) = (Console.Out, Console.Error);
            try
            {
                Console.SetOut(output);
                Console.SetError(output);
                Assert.Equal(exitCode, CliRunner.Run(args));
            }
            finally
            {
                Console.SetOut(originalOut);
                Console.SetError(originalError);
            }
            return output.ToString();
        }

        // A hard disk is not monitored until the user asks for it.
        string listed = Run(0, "disks");
        Assert.Contains("E: (not monitored)", listed);
        Assert.Contains("virtual", listed);
        Assert.DoesNotContain("CLI HDD", Run(0, "summary", "--all"));
        Assert.Contains("Now monitored: E:  (CLI HDD)", Run(0, "disks", "include", "1"));
        Assert.Equal(new Dictionary<string, bool> { ["1"] = true }, Config().DiskMonitoring);
        Assert.Equal("SERIAL-H", Config().DiskIdentities["1"].Serial);
        Assert.DoesNotContain("E: (not monitored)", Run(0, "disks"));
        Assert.Contains("E:  (CLI HDD)", Run(0, "summary", "--all"));

        Assert.Contains("No longer monitored: E:  (CLI HDD)", Run(0, "disks", "exclude", "1"));
        Assert.DoesNotContain("CLI HDD", Run(0, "summary", "--all"));
        // Its recorded history is still there to ask for.
        Assert.Contains("E:  (CLI HDD)", Run(0, "summary", "--disk", "1"));

        // One unknown id changes nothing.
        Assert.Contains("No disk with id '9'", Run(1, "disks", "exclude", "0", "9"));
        Assert.Equal(new Dictionary<string, bool> { ["1"] = false }, Config().DiskMonitoring);
        Assert.Contains("Usage: dam disks", Run(2, "disks", "exclude"));
        Assert.Contains("Usage: dam disks", Run(2, "disks", "pause", "1"));

        // The default drive is a monitored one.
        Run(0, "disks", "exclude", "0");
        Run(0, "disks", "include", "1");
        Assert.Contains("CLI HDD", Run(0, "summary"));
        Assert.DoesNotContain("CLI SSD", Run(0, "watch", "--interval", "2"));

        // With no drive monitored, the recorded ones are still shown.
        Run(0, "disks", "exclude", "1");
        Assert.Contains("CLI SSD", Run(0, "summary"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Endurance_ReportsCoverageAndGatesCalendarProjection(bool highCoverage)
    {
        var repo = new MonitorRepository(_db);
        repo.EnsureSchema();
        var now = DateTime.UtcNow;
        var end = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
        repo.UpsertDisks([new DiskInfo
        {
            DiskId = "0", InstanceName = "0 C:", FriendlyName = "CLI SSD", Volumes = "C:",
            MediaType = DiskMediaType.Ssd, LifetimeBytesWritten = 10_000,
        }]);
        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = end.AddDays(-8), DiskId = "0", WriteBytes = 1 },
            new DiskSample { TimestampUtc = end.AddMinutes(-1), DiskId = "0", WriteBytes = 7_000_000_000_000 },
        ]);
        int heartbeatMinutes = highCoverage ? 7 * 24 * 60 : 1;
        for (int minute = heartbeatMinutes; minute >= 1; minute--)
            repo.AddCollectorHeartbeat(end.AddMinutes(-minute));

        CliRunner.RepositoryFactory = () => new MonitorRepository(_db);
        CliRunner.ConfigFactory = () => new AppConfig
        {
            DiskTbwRatings = new() { ["0"] = 150 },
            HighCoveragePercent = 90,
        };
        var output = new StringWriter();
        TextWriter original = Console.Out;
        try
        {
            Console.SetOut(output);
            Assert.Equal(0, CliRunner.Run(["endurance", "--disk", "0"]));
        }
        finally
        {
            Console.SetOut(original);
        }

        string text = output.ToString();
        Assert.Contains("Monitored average", text);
        Assert.Contains("Coverage", text);
        if (highCoverage)
        {
            Assert.Contains("Calendar average", text);
            Assert.Contains("at the monitored rate", text);
        }
        else
        {
            Assert.DoesNotContain("Calendar average", text);
            Assert.Contains("withheld below 90% coverage", text);
        }
    }

    [Fact]
    public void Endurance_LabelsAssumedTbwAndNeverPresentsEstimatesAsSmartWear()
    {
        var repo = new MonitorRepository(_db);
        repo.EnsureSchema();
        var now = DateTime.UtcNow;
        var end = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
        repo.UpsertDisks([
            new DiskInfo
            {
                DiskId = "0", InstanceName = "0 C:", FriendlyName = "Lifetime SSD", Volumes = "C:",
                MediaType = DiskMediaType.Ssd, LifetimeBytesWritten = 252_210_000_000_000,
            },
            new DiskInfo
            {
                DiskId = "1", InstanceName = "1 D:", FriendlyName = "Observed SSD", Volumes = "D:",
                MediaType = DiskMediaType.Ssd,
            },
            new DiskInfo
            {
                DiskId = "2", InstanceName = "2 E:", FriendlyName = "Exhausted SSD", Volumes = "E:",
                MediaType = DiskMediaType.Ssd,
            },
            new DiskInfo
            {
                DiskId = "3", InstanceName = "3 F:", FriendlyName = "New install SSD", Volumes = "F:",
                MediaType = DiskMediaType.Ssd, LifetimeBytesWritten = 6_000_000_000_000,
            },
            new DiskInfo
            {
                DiskId = "4", InstanceName = "4 G:", FriendlyName = "Idle SSD", Volumes = "G:",
                MediaType = DiskMediaType.Ssd, LifetimeBytesWritten = 400_000_000_000_000,
            },
        ]);
        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = end.AddDays(-8), DiskId = "1", WriteBytes = 1 },
            new DiskSample { TimestampUtc = end.AddMinutes(-1), DiskId = "1", WriteBytes = 7_000_000_000_000 },
            new DiskSample { TimestampUtc = end.AddDays(-8), DiskId = "2", WriteBytes = 1 },
            new DiskSample { TimestampUtc = end.AddMinutes(-1), DiskId = "2", WriteBytes = 7_000_000_000_000 },
            new DiskSample { TimestampUtc = end.AddDays(-8), DiskId = "4", WriteBytes = 1 },
        ]);
        for (int minute = 7 * 24 * 60; minute >= 1; minute--)
            repo.AddCollectorHeartbeat(end.AddMinutes(-minute));

        CliRunner.RepositoryFactory = () => new MonitorRepository(_db);
        CliRunner.ConfigFactory = () => new AppConfig
        {
            HighCoveragePercent = 90,
            DiskTbwRatings = new() { ["2"] = 5, ["3"] = 5, ["4"] = 300 },
            DiskTbwRatingsUpper = new() { ["4"] = 600 },
        };
        var output = new StringWriter();
        TextWriter original = Console.Out;
        try
        {
            Console.SetOut(output);
            Assert.Equal(0, CliRunner.Run(["endurance", "--all"]));
        }
        finally
        {
            Console.SetOut(original);
        }

        string text = output.ToString();
        Assert.DoesNotContain("estimated from lifetime", text);
        Assert.Equal(5, text.Split("SMART wear        : not reported by this drive").Length - 1);
        Assert.Contains("252.21 TB written  (42.035% to 168.14% of assumed TBW)", text);
        Assert.Contains("of assumed TBW since", text);
        Assert.Contains("at the monitored rate (excludes writes before monitoring began; may be optimistic)", text);
        Assert.Contains("Projected to TBW  : already reached" + Environment.NewLine, text);
        // Disk 2 (history) and disk 3 (lifetime counter, no history) both report the known crossing.
        Assert.Equal(2, text.Split("Projected to TBW  : already reached").Length - 1);
        Assert.Contains("Projected to TBW  : lower bound already reached; no recent writes to project the upper bound" + Environment.NewLine, text);
        Assert.DoesNotContain("an unknown time", text);
    }

    [Fact]
    public void Endurance_ZeroTbwRating_ShowsNoTbwFiguresInsteadOfDividingByZero()
    {
        var repo = new MonitorRepository(_db);
        repo.EnsureSchema();
        repo.UpsertDisks([new DiskInfo
        {
            DiskId = "0", InstanceName = "0 C:", FriendlyName = "Unrated SSD", Volumes = "C:",
            MediaType = DiskMediaType.Ssd, WearPercent = 12, LifetimeBytesWritten = 50_000_000_000_000,
        }]);
        CliRunner.RepositoryFactory = () => new MonitorRepository(_db);
        CliRunner.ConfigFactory = () => new AppConfig { DefaultSsdTbw = 0, DefaultSsdTbwUpper = null };
        var output = new StringWriter();
        TextWriter original = Console.Out;
        try
        {
            Console.SetOut(output);
            Assert.Equal(0, CliRunner.Run(["endurance", "--all"]));
        }
        finally
        {
            Console.SetOut(original);
        }

        string text = output.ToString();
        Assert.Contains("TBW estimate      : not set", text);
        Assert.Contains("Lifetime (drive)  : 50 TB written" + Environment.NewLine, text);
        Assert.Contains("Projected to TBW  : no TBW rating set", text);
        Assert.DoesNotContain("NaN", text);
        Assert.DoesNotContain("\u221E", text);
        Assert.DoesNotContain("Infinity", text);
    }

    [Fact]
    public void StatusAlertsAndOneWatchIteration_RenderStandardTimes()
    {
        var repo = new MonitorRepository(_db);
        repo.EnsureSchema();
        DateTime now = DateTime.UtcNow;
        repo.UpsertDisks([new DiskInfo
        {
            DiskId = "0", InstanceName = "0 C:", FriendlyName = "CLI SSD", Volumes = "C:",
            MediaType = DiskMediaType.Ssd,
        }]);
        repo.AddDiskSamples([new DiskSample
        {
            TimestampUtc = now.AddMinutes(-1), DiskId = "0", WriteBytes = 123,
        }]);
        repo.InsertAlert(new AlertRecord
        {
            TimestampUtc = now,
            Severity = AlertSeverity.Warning,
            RuleKey = "test",
            Title = "CLI alert",
            Message = "details",
            Value = 1,
            Threshold = 1,
        });

        CliRunner.RepositoryFactory = () => new MonitorRepository(_db);
        CliRunner.ConfigFactory = () => new AppConfig { DashboardRefreshSeconds = 2 };
        CliRunner.DatabaseStatusProvider = () => (true, 10_000_000, now);
        int watchChecks = 0;
        CliRunner.WatchIterationRequested = () => watchChecks++ == 0;
        CliRunner.WatchDelay = _ => { };
        CliRunner.WatchClear = () => { };

        var output = new StringWriter();
        TextWriter original = Console.Out;
        try
        {
            Console.SetOut(output);
            Assert.Equal(0, CliRunner.Run(["status"]));
            CliRunner.DatabaseStatusProvider = () => default;
            Assert.Equal(0, CliRunner.Run(["status"]));
            Assert.Equal(0, CliRunner.Run(["alerts", "--full"]));
            Assert.Equal(0, CliRunner.Run(["watch", "--interval", "2"]));
        }
        finally
        {
            Console.SetOut(original);
        }

        string text = output.ToString();
        Assert.Contains("Database          : 10.0 MB, updated", text);
        Assert.Contains("CLI alert", text);
        Assert.Contains("Disk Activity Monitor — live", text);
        Assert.Matches(@"\b(?:AM|PM)\b", text);
        Assert.True(CliRunner.ShouldContinueWatch(false, () => true));
        Assert.False(CliRunner.ShouldContinueWatch(false, () => false));
        bool requested = false;
        Assert.False(CliRunner.ShouldContinueWatch(true, () => { requested = true; return true; }));
        Assert.False(requested);

        string metadataPath = Path.Combine(Path.GetTempPath(), $"dam_cli_metadata_{Guid.NewGuid():N}.db");
        try
        {
            Assert.False(CliRunner.ReadDatabaseStatus(metadataPath).Exists);
            File.WriteAllBytes(metadataPath, new byte[] { 1, 2, 3 });
            var metadata = CliRunner.ReadDatabaseStatus(metadataPath);
            Assert.True(metadata.Exists);
            Assert.Equal(3, metadata.Length);
            _ = CliRunner.ReadDatabaseStatus();
        }
        finally
        {
            try { File.Delete(metadataPath); } catch { }
        }
    }

    [Fact]
    public void Status_ShowsTheProcessTrackingModeAndLastInterruption()
    {
        // Issue #11: the active attribution mode and an ETW interruption are visible outside the service log.
        var repo = new MonitorRepository(_db);
        repo.EnsureSchema();
        CliRunner.RepositoryFactory = () => new MonitorRepository(_db);
        CliRunner.DatabaseStatusProvider = () => default;
        DateTime since = new(2026, 12, 1, 18, 5, 0, DateTimeKind.Utc);

        string Run()
        {
            var output = new StringWriter();
            TextWriter original = Console.Out;
            try
            {
                Console.SetOut(output);
                Assert.Equal(0, CliRunner.Run(["status"]));
            }
            finally
            {
                Console.SetOut(original);
            }
            return output.ToString();
        }

        Assert.Contains("Process tracking  : (not recorded yet)", Run());

        repo.SetProcessAttribution("Win32 counters", since, "ETW stopped (IOException: lost); switched to Win32 counters");
        string text = Run();
        Assert.Contains($"Process tracking  : Win32 counters, since {LocalTimeDisplay.FormatUtcWithZone(since, "g")}", text);
        Assert.Contains("Last interruption : ETW stopped (IOException: lost); switched to Win32 counters", text);

        // A normal collector start records its mode and clears the old interruption.
        repo.SetProcessAttribution("ETW", since.AddHours(1));
        text = Run();
        Assert.Contains("Process tracking  : ETW, since", text);
        Assert.DoesNotContain("Last interruption", text);
    }
}
