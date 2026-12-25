using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using DiskActivityMonitor.Core;
using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Cli;

/// <summary>Dispatches CLI commands and implements them against the shared repository/config.</summary>
internal static class CliRunner
{
    internal static Func<MonitorRepository> RepositoryFactory { get; set; } = () => new MonitorRepository();
    internal static Func<AppConfig> ConfigFactory { get; set; } = () => new ConfigStore().Current;
    internal static Func<ConfigStore> ConfigStoreFactory { get; set; } = () => new ConfigStore();
    internal static Func<(bool Exists, long Length, DateTime LastWriteTimeUtc)> DatabaseStatusProvider { get; set; }
        = ReadDatabaseStatus;
    internal static Func<bool> WatchIterationRequested { get; set; } = () => true;
    internal static Action<int> WatchDelay { get; set; } = Thread.Sleep;
    internal static Action WatchClear { get; set; } = Console.Clear;

    public static int Run(string[] args)
    {
        try
        {
            if (args.Length == 0) { PrintUsage(); return 0; }

            var cmd = args[0].ToLowerInvariant().TrimStart('-');
            var a = CliArgs.Parse(args.Skip(1).ToArray());

            return cmd switch
            {
                "help" or "h" or "?" => Help(a),
                "version" => Version(),
                "status" => Status(),
                "disks" => Disks(a),
                "summary" or "today" => Summary(a),
                "top" => Top(a),
                "files" or "file" => FilesCmd(a),
                "process" or "proc" => ProcessCmd(a),
                "trends" or "trend" => TrendsCmd(a),
                "endurance" or "ssd" => Endurance(a),
                "alerts" => Alerts(a),
                "ack" => Ack(a),
                "snooze" => Snooze(a),
                "config" or "cfg" => Config(a),
                "watch" => Watch(a),
                _ => Unknown(cmd),
            };
        }
        catch (Exception ex)
        {
            Out.Error(CliText.F("Cli_Error", ex.Message));
            return 1;
        }
    }

    private static int Unknown(string cmd)
    {
        Out.Error(CliText.F("Cli_UnknownCommand", cmd));
        Console.Error.WriteLine(CliText.T("Cli_RunHelpForUsage"));
        return 2;
    }

    // ---------------------------------------------------------------- helpers

    private static MonitorRepository OpenRepo()
    {
        var repo = RepositoryFactory();
        repo.EnsureSchema();
        return repo;
    }

    private static bool IsRunning(string processName)
    {
        try { return Process.GetProcessesByName(processName).Length > 0; }
        catch { return false; }
    }

    private static DiskInfo? ResolveDisk(MonitorRepository repo, CliArgs a)
    {
        var disks = repo.GetDisks();
        var id = a.Opt("disk", "d");
        if (id is not null)
            return disks.FirstOrDefault(x => string.Equals(x.DiskId, id, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(CliText.F("Cli_NoDiskWithId", id));
        return DiskInfo.PickPrimary(ConfigFactory().DisksToShow(disks));
    }

    private static string MediaTag(DiskInfo d) => d.MediaType switch
    {
        DiskMediaType.Ssd => "SSD",
        DiskMediaType.Scm => "Optane",
        DiskMediaType.Hdd => "HDD",
        DiskMediaType.Virtual => CliText.T("Cli_Media_Virtual"),
        _ => CliText.T("Cli_Media_Unknown"),
    };

    private static DateTime MinuteFloorUtc(DateTime nowUtc)
        => new(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, 0, DateTimeKind.Utc);

    private static string SevText(AlertSeverity s) => s switch
    {
        AlertSeverity.Critical => CliText.T("Cli_Severity_Critical"),
        AlertSeverity.Warning => CliText.T("Cli_Severity_Warning"),
        _ => CliText.T("Cli_Severity_Info"),
    };

    /// <summary>Width of the severity column in "dam alerts": 4 in English, wider when a translation needs it.</summary>
    private static int SeverityWidth()
        => Math.Max(4, new[] { AlertSeverity.Critical, AlertSeverity.Warning, AlertSeverity.Info }.Max(s => TextWidth.Of(SevText(s))));

    private static ConsoleColor SevColor(AlertSeverity s) => s switch
    {
        AlertSeverity.Critical => ConsoleColor.Red,
        AlertSeverity.Warning => ConsoleColor.Yellow,
        _ => ConsoleColor.Green,
    };

    private static string FormatYears(double years)
    {
        if (double.IsInfinity(years) || double.IsNaN(years) || years <= 0) return CliText.T("Cli_Duration_UnknownTime");
        if (years >= 1) return CliText.F("Cli_Duration_Years", years);
        int months = Math.Max(1, (int)Math.Round(years * 12));
        return months == 1 ? CliText.T("Cli_Duration_OneMonth") : CliText.F("Cli_Duration_Months", months);
    }

    /// <summary>
    /// Labels of the "dam status" and "dam endurance" field lists. Their label column is as wide as
    /// the widest of them in the current language (17 columns in English), so the colons line up.
    /// </summary>
    private static readonly string[] FieldLabelKeys =
    [
        "Cli_Status_CollectorService", "Cli_Status_TrayApp", "Cli_Status_DataDirectory", "Cli_Status_Database",
        "Cli_Status_MonitoringSince", "Cli_Status_Disks", "Cli_Status_UnackedAlerts", "Cli_Status_Snoozes",
        "Cli_Status_ProcessTracking", "Cli_Status_LastInterruption",
        "Cli_Endurance_SmartWear", "Cli_Endurance_LifetimeDrive", "Cli_Endurance_WrittenTracked",
        "Cli_Endurance_MonitoredAverage", "Cli_Endurance_CalendarAverage", "Cli_Endurance_ProjectedToTbw",
    ];

    internal static int FieldLabelWidth()
        => Math.Max(17, FieldLabelKeys.Max(key => TextWidth.Of(CliText.T(key))));

    /// <summary>Writes "  Label : value", padding the label so the colons of consecutive lines line up.</summary>
    private static void Field(string label, string value)
        => Console.WriteLine($"  {TextWidth.PadRight(label, FieldLabelWidth())} : {value}");

    // ---------------------------------------------------------------- commands

    private static int Status()
    {
        var repo = OpenRepo();
        var nowUtc = DateTime.UtcNow;
        var disks = repo.GetDisks();
        var earliest = disks.Select(d => repo.GetEarliestSample(d.DiskId)).Where(t => t is not null).Select(t => t!.Value).DefaultIfEmpty().Min();
        var unacked = repo.GetRecentAlerts(500, unacknowledgedOnly: true).Count;
        var procSnoozes = repo.GetProcessSnoozes(nowUtc).Count;
        var globalUntil = repo.GetGlobalSnoozeUntil(nowUtc);

        Out.Header(CliText.T("Cli_Status_Header"));
        var svc = IsRunning("DiskActivityMonitor.Service");
        var tray = IsRunning("DiskActivityMonitor.Tray");
        Field(CliText.T("Cli_Status_CollectorService"), svc ? CliText.T("Cli_Status_Running") : CliText.T("Cli_Status_ServiceNotRunning"));
        Field(CliText.T("Cli_Status_TrayApp"), tray ? CliText.T("Cli_Status_Running") : CliText.T("Cli_Status_TrayAppNotRunning"));
        Field(CliText.T("Cli_Status_DataDirectory"), Paths.BaseDirectory);
        var database = DatabaseStatusProvider();
        Field(CliText.T("Cli_Status_Database"), database.Exists
            ? CliText.F("Cli_Status_DatabaseSize", database.Length / ByteFormat.MB, LocalTimeDisplay.FormatUtcWithZone(database.LastWriteTimeUtc, "g"))
            : CliText.T("Cli_Status_DatabaseNone"));
        Field(CliText.T("Cli_Status_MonitoringSince"), earliest == default ? CliText.T("Cli_Status_NoSamplesYet") : LocalTimeDisplay.FormatUtcWithZone(earliest, "g"));
        var attachedDisks = disks.Where(d => d.IsAttached).ToList();
        int notConnected = disks.Count - attachedDisks.Count;
        int attachedSsds = attachedDisks.Count(d => d.IsSsd);
        Field(CliText.T("Cli_Status_Disks"), notConnected > 0
            ? CliText.F("Cli_Status_DisksCountWithNotConnected", attachedDisks.Count, attachedSsds, notConnected)
            : CliText.F("Cli_Status_DisksCount", attachedDisks.Count, attachedSsds));
        Field(CliText.T("Cli_Status_UnackedAlerts"), $"{unacked}");
        Field(CliText.T("Cli_Status_Snoozes"), globalUntil is null
            ? CliText.F("Cli_Status_SnoozesNoGlobal", procSnoozes)
            : CliText.F("Cli_Status_SnoozesGlobal", LocalTimeDisplay.FormatUtcWithZone(globalUntil.Value, "g"), procSnoozes));
        var attribution = repo.GetProcessAttribution();
        Field(CliText.T("Cli_Status_ProcessTracking"), attribution is null
            ? CliText.T("Cli_Status_NotRecordedYet")
            : CliText.F("Cli_Status_ProcessTrackingSince", ProcessIoReaderModes.Display(attribution.Mode), LocalTimeDisplay.FormatUtcWithZone(attribution.SinceUtc, "g")));
        if (attribution?.Interruption is string interruption)
            Field(CliText.T("Cli_Status_LastInterruption"), interruption);
        return 0;
    }

    internal static (bool Exists, long Length, DateTime LastWriteTimeUtc) ReadDatabaseStatus()
        => ReadDatabaseStatus(Paths.DatabasePath);

    internal static (bool Exists, long Length, DateTime LastWriteTimeUtc) ReadDatabaseStatus(string databasePath)
    {
        if (!File.Exists(databasePath)) return default;
        var file = new FileInfo(databasePath);
        return (true, file.Length, file.LastWriteTimeUtc);
    }

    private static int Disks(CliArgs a)
    {
        if (a.Positional(0) is string action)
            return SetDisksMonitored(a, action.ToLowerInvariant());

        var repo = OpenRepo();
        var disks = repo.GetDisks();
        if (disks.Count == 0) { Out.Dim(CliText.T("Cli_Disks_NoneYet")); return 0; }

        var cfg = ConfigFactory();
        var rows = disks.Select(d =>
        {
            string name = string.IsNullOrWhiteSpace(d.Volumes)
                ? (string.IsNullOrWhiteSpace(d.FriendlyName) ? d.DiskLabel : d.FriendlyName)
                : d.Volumes.Trim();
            if (!d.IsAttached) name = CliText.F("Cli_Disks_NotConnected", name);
            if (!cfg.IsDiskMonitored(d)) name = CliText.F("Cli_Disks_NotMonitored", name);
            return (IReadOnlyList<string>)new[]
            {
                d.DiskId,
                name,
                MediaTag(d),
                d.SizeBytes > 0 ? ByteFormat.Humanize(d.SizeBytes) : "-",
                d.WearPercent is int w ? $"{w}%" : "-",
            };
        }).ToList();
        Out.Table(new[]
        {
            CliText.T("Cli_Column_Id"), CliText.T("Cli_Column_Disk"), CliText.T("Cli_Column_Media"),
            CliText.T("Cli_Column_Size"), CliText.T("Cli_Column_Wear"),
        }, rows, new[] { false, false, false, true, true });
        return 0;
    }

    /// <summary>"dam disks exclude|include &lt;id&gt;...": stops monitoring the given drives, or monitors them.</summary>
    private static int SetDisksMonitored(CliArgs a, string action)
    {
        bool include = action == "include";
        var ids = a.Positionals.Skip(1).ToList();
        if ((!include && action != "exclude") || ids.Count == 0)
        {
            Out.Error(CliText.F("Cli_Usage", "dam disks [exclude|include <id> [<id>...]]"));
            return 2;
        }

        // Every id is checked before any is changed.
        var recorded = OpenRepo().GetDisks();
        var disks = ids.Select(id => recorded.FirstOrDefault(disk => string.Equals(disk.DiskId, id, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(CliText.F("Cli_NoDiskWithId", id))).ToList();

        using var store = ConfigStoreFactory();
        store.Update(cfg =>
        {
            foreach (var disk in disks)
                cfg.SetDiskMonitored(disk, include);
        });
        foreach (var disk in disks)
            Console.WriteLine(include
                ? CliText.F("Cli_Disks_Included", disk.DisplayName)
                : CliText.F("Cli_Disks_Excluded", disk.DisplayName));
        return 0;
    }

    private static int Summary(CliArgs a)
    {
        var repo = OpenRepo();
        var disks = a.Flag("all") ? ConfigFactory().DisksToShow(repo.GetDisks()) : (ResolveDisk(repo, a) is { } d ? new List<DiskInfo> { d } : new());
        if (disks.Count == 0) { Out.Dim(CliText.T("Cli_NoDisksYet")); return 0; }

        var nowUtc = DateTime.UtcNow;
        var midnightUtc = DateTime.Today.ToUniversalTime();
        foreach (var disk in disks)
        {
            Out.Header($"{disk.DisplayName}");
            var rows = new List<IReadOnlyList<string>>();
            void Add(string label, DateTime fromUtc)
            {
                var t = repo.GetDiskTotals(disk.DiskId, fromUtc, nowUtc);
                rows.Add(new[] { label, ByteFormat.Humanize(t.Write), ByteFormat.Humanize(t.Read) });
            }
            Add(CliText.T("Cli_Summary_Today"), midnightUtc);
            Add(CliText.T("Cli_Summary_Last24h"), nowUtc.AddHours(-24));
            Add(CliText.T("Cli_Summary_Last7d"), nowUtc.AddDays(-7));
            Out.Table(new[] { CliText.T("Cli_Column_Window"), CliText.T("Cli_Column_Written"), CliText.T("Cli_Column_Read") }, rows, new[] { false, true, true });
            Console.WriteLine();
        }
        return 0;
    }

    private static int Top(CliArgs a)
    {
        var repo = OpenRepo();
        int minutes = a.IntOpt(new[] { "minutes", "m" }, 60);
        int count = a.IntOpt(new[] { "count", "n" }, 10);
        var nowUtc = DateTime.UtcNow;
        var procs = repo.GetTopProcesses(nowUtc.AddMinutes(-minutes), nowUtc, count);

        Out.Header(CliText.F("Cli_Top_Header", count, minutes));
        Out.Dim(CliText.T("Cli_LogicalIoNote"));
        if (procs.Count == 0) { Out.Dim(CliText.T("Cli_Top_NoActivity")); return 0; }
        var rows = procs.Select(p => (IReadOnlyList<string>)new[]
        {
            p.ProcessName, ByteFormat.Humanize(p.WriteBytes), ByteFormat.Humanize(p.ReadBytes),
        }).ToList();
        Out.Table(new[] { CliText.T("Cli_Column_ProcessOrService"), CliText.T("Cli_Column_LogicalWrites"), CliText.T("Cli_Column_LogicalReads") }, rows, new[] { false, true, true });
        return 0;
    }

    /// <summary>
    /// Lists the individual files a process wrote to. This is what explains an opaque writer such
    /// as the kernel <c>System</c> process, whose writes are issued for the whole machine.
    /// </summary>
    private static int FilesCmd(CliArgs a)
    {
        var name = a.Positional(0);
        if (name is null) { Out.Error(CliText.F("Cli_Usage", "dam files <process> [--minutes 60] [--count 15]")); return 2; }

        var repo = OpenRepo();
        int minutes = a.IntOpt(new[] { "minutes", "m" }, 60);
        int count = a.IntOpt(new[] { "count", "n" }, 15);
        var end = MinuteFloorUtc(DateTime.UtcNow);
        var start = end.AddMinutes(-minutes);

        var targets = repo.GetTopFileTargets(name, start, end, count);
        long processWrite = repo.GetProcessWrite(name, start, end);
        long attributed = repo.GetFileTargetWriteTotal(name, start, end);

        Out.Header(CliText.F("Cli_Files_Header", name, minutes));
        var note = FileTargetNormalizer.ExplainProcess(name);
        if (note is not null) Out.Dim(note);

        if (targets.Count == 0)
        {
            Out.Dim(CliText.T("Cli_Files_NoRecords"));
            return 0;
        }

        var rows = targets.Select(t => (IReadOnlyList<string>)new[]
        {
            t.Path, FileTargetNormalizer.Label(t.Kind), ByteFormat.Humanize(t.WriteBytes), ByteFormat.Humanize(t.ReadBytes),
        }).ToList();
        Out.Table(new[]
        {
            CliText.T("Cli_Column_File"), CliText.T("Cli_Column_Kind"),
            CliText.T("Cli_Column_LogicalWrites"), CliText.T("Cli_Column_LogicalReads"),
        }, rows, new[] { false, false, true, true });

        if (processWrite > 0 && attributed > 0)
            Out.Dim(CliText.F("Cli_Files_Coverage", Math.Min(1, (double)attributed / processWrite)));
        return 0;
    }

    private static int ProcessCmd(CliArgs a)
    {
        var name = a.Positional(0);
        if (name is null) { Out.Error(CliText.F("Cli_Usage", "dam process <name>")); return 2; }
        var repo = OpenRepo();
        var end = MinuteFloorUtc(DateTime.UtcNow);
        (string Label, int Minutes)[] windows = { ("1m", 1), ("5m", 5), ("15m", 15), ("30m", 30), ("1h", 60), ("24h", 1440) };

        Out.Header(CliText.F("Cli_Process_Header", name));
        Out.Dim(CliText.T("Cli_LogicalIoNote"));
        var rows = windows.Select(w => (IReadOnlyList<string>)new[]
        {
            w.Label, ByteFormat.Humanize(repo.GetProcessWrite(name, end.AddMinutes(-w.Minutes), end)),
        }).ToList();
        Out.Table(new[] { CliText.T("Cli_Column_Window"), CliText.T("Cli_Column_LogicalWrites") }, rows, new[] { false, true });
        return 0;
    }

    private static int TrendsCmd(CliArgs a)
    {
        var repo = OpenRepo();
        var disk = ResolveDisk(repo, a);
        if (disk is null) { Out.Dim(CliText.T("Cli_NoDisksYet")); return 0; }

        var range = (a.Opt("range", "r") ?? "hour").ToLowerInvariant();
        var bucket = range switch
        {
            "day" or "d" => Trends.Bucket.Day,
            "week" or "w" => Trends.Bucket.Week,
            _ => Trends.Bucket.Hour,
        };
        int count = a.IntOpt(new[] { "count", "n" }, bucket switch { Trends.Bucket.Hour => 24, Trends.Bucket.Day => 30, _ => 12 });
        var nowLocal = DateTime.Now;
        int days = bucket switch { Trends.Bucket.Hour => (count / 24) + 2, Trends.Bucket.Day => count + 1, _ => count * 7 + 1 };
        var fromUtc = DateTime.UtcNow.AddDays(-days);
        var hourly = repo.GetHourlyDiskTotals(disk.DiskId, fromUtc, DateTime.UtcNow);
        var buckets = Trends.Build(hourly, bucket, count, nowLocal);

        Out.Header(bucket switch
        {
            Trends.Bucket.Day => CliText.F("Cli_Trends_HeaderPerDay", disk.DisplayName, count),
            Trends.Bucket.Week => CliText.F("Cli_Trends_HeaderPerWeek", disk.DisplayName, count),
            _ => CliText.F("Cli_Trends_HeaderPerHour", disk.DisplayName, count),
        });
        Out.Dim(LocalTimeDisplay.ZoneLabel());
        double max = Math.Max(1, buckets.Max(b => (double)b.WriteBytes));
        foreach (var b in buckets)
        {
            int barLen = (int)Math.Round(b.WriteBytes / max * 30);
            Console.WriteLine($"  {Trends.Label(b.BucketStartLocal, bucket),-8} {ByteFormat.Humanize(b.WriteBytes),12}  {new string('#', barLen)}");
        }
        return 0;
    }

    private static int Endurance(CliArgs a)
    {
        var repo = OpenRepo();
        var cfg = ConfigFactory();
        var disks = a.Flag("all") ? cfg.DisksToShow(repo.GetDisks()).Where(d => d.IsSsd).ToList()
                                  : (ResolveDisk(repo, a) is { } d ? new List<DiskInfo> { d } : new());
        if (disks.Count == 0) { Out.Dim(CliText.T("Cli_Endurance_NoSsdYet")); return 0; }

        var nowUtc = DateTime.UtcNow;
        foreach (var disk in disks)
        {
            Out.Header(CliText.F("Cli_Endurance_Header", disk.DisplayName));
            if (!disk.IsSsd) { Out.Dim("  " + CliText.T("Cli_Endurance_NotAnSsd")); Console.WriteLine(); continue; }

            double tbwLow = cfg.EffectiveTbw(disk.DiskId);
            double? tbwHigh = cfg.EffectiveTbwUpper(disk.DiskId);
            bool ranged = tbwHigh.HasValue;
            bool estimatedTbw = !cfg.HasConfiguredTbw(disk.DiskId);
            double tbwLowBytes = tbwLow * 1e12;
            double tbwHighBytes = (tbwHigh ?? tbwLow) * 1e12;
            string tbwLabel = ranged ? CliText.F("Cli_Endurance_TbwRange", tbwLow, tbwHigh) : $"{tbwLow:0.#} TBW";
            var earliest = repo.GetEarliestSample(disk.DiskId);
            long writtenObserved = earliest is null ? 0 : repo.GetDiskTotals(disk.DiskId, earliest.Value, nowUtc).Write;
            long consumed = disk.LifetimeBytesWritten ?? writtenObserved;

            Field(estimatedTbw ? CliText.T("Cli_Endurance_TbwEstimate") : CliText.T("Cli_Endurance_TbwRating"),
                tbwLowBytes > 0 ? tbwLabel : CliText.T("Cli_Endurance_NotSet"));
            bool hasTbwRating = tbwLowBytes > 0;
            string wearText = disk.WearPercent is int w
                ? CliText.F("Cli_Endurance_WearUsed", w)
                : CliText.T("Cli_Endurance_WearNotReported");
            Field(CliText.T("Cli_Endurance_SmartWear"), wearText);
            if (disk.LifetimeBytesWritten is long lifeW)
            {
                string pctText = ranged
                    ? CliText.F("Cli_Endurance_PercentRange", lifeW / tbwHighBytes * 100, lifeW / tbwLowBytes * 100)
                    : $"{lifeW / tbwLowBytes * 100:0.###}%";
                string lifetime = disk.LifetimeBytesRead is long lifeR
                    ? CliText.F("Cli_Endurance_LifetimeWrittenAndRead", ByteFormat.Humanize(lifeW), ByteFormat.Humanize(lifeR))
                    : CliText.F("Cli_Endurance_LifetimeWritten", ByteFormat.Humanize(lifeW));
                if (hasTbwRating)
                {
                    lifetime += "  " + (estimatedTbw
                        ? CliText.F("Cli_Endurance_ShareOfAssumedTbw", pctText)
                        : CliText.F("Cli_Endurance_ShareOfTbw", pctText));
                }
                Field(CliText.T("Cli_Endurance_LifetimeDrive"), lifetime);
            }
            string trackedPct = ranged
                ? CliText.F("Cli_Endurance_PercentRange", writtenObserved / tbwHighBytes * 100, writtenObserved / tbwLowBytes * 100)
                : $"{writtenObserved / tbwLowBytes * 100:0.###}%";
            string since = earliest is null ? CliText.T("Cli_Endurance_NotAvailable") : LocalTimeDisplay.FormatUtcWithZone(earliest.Value, "d");
            string writtenHuman = ByteFormat.Humanize(writtenObserved);
            Field(CliText.T("Cli_Endurance_WrittenTracked"), !hasTbwRating
                ? CliText.F("Cli_Endurance_TrackedSince", writtenHuman, since)
                : estimatedTbw
                    ? CliText.F("Cli_Endurance_TrackedShareOfAssumedTbwSince", writtenHuman, trackedPct, since)
                    : CliText.F("Cli_Endurance_TrackedShareOfTbwSince", writtenHuman, trackedPct, since));

            bool tbwReached = tbwHighBytes > 0 && consumed >= tbwHighBytes;
            bool lowerTbwReached = tbwLowBytes > 0 && consumed >= tbwLowBytes;
            bool highCoverage = false;
            if (earliest is not null)
            {
                MonitoringRateStats recentRate = repo.GetRecentDiskWriteRate(
                    disk.DiskId,
                    nowUtc,
                    cfg.HighCoveragePercent,
                    cfg.EnduranceCoverageWindowDays);
                highCoverage = recentRate.HasHighCoverage;
                double avgPerDay = recentRate.MonitoredBytesPerHour * 24.0;
                double yearsLow = avgPerDay > 0 ? Math.Max(0, tbwLowBytes - consumed) / (avgPerDay * 365.0) : double.PositiveInfinity;
                double yearsHigh = avgPerDay > 0 ? Math.Max(0, tbwHighBytes - consumed) / (avgPerDay * 365.0) : double.PositiveInfinity;
                string projText = avgPerDay <= 0
                    ? lowerTbwReached
                        ? CliText.T("Cli_Endurance_LowerReachedNoRecentWrites")
                        : CliText.T("Cli_Endurance_NoRecentWrites")
                    : lowerTbwReached
                        ? CliText.F("Cli_Endurance_LowerReachedUpperIn", FormatYears(yearsHigh))
                        : ranged
                            ? CliText.F("Cli_Endurance_ProjectedRange", FormatYears(yearsLow), FormatYears(yearsHigh))
                            : CliText.F("Cli_Endurance_Projected", FormatYears(yearsLow));
                Field(CliText.T("Cli_Endurance_MonitoredAverage"), CliText.F("Cli_Endurance_PerDay", ByteFormat.Humanize(avgPerDay)));
                Console.WriteLine("  " + CliText.F("Cli_Endurance_Coverage", cfg.EnduranceCoverageWindowDays, recentRate.CoveragePercent, recentRate.MonitoredMinutes, recentRate.RequestedMinutes));
                if (highCoverage)
                    Field(CliText.T("Cli_Endurance_CalendarAverage"), CliText.F("Cli_Endurance_PerDay", ByteFormat.Humanize(recentRate.CalendarBytesPerHour * 24.0)));
                if (!tbwReached && highCoverage && hasTbwRating)
                    Field(CliText.T("Cli_Endurance_ProjectedToTbw"), disk.LifetimeBytesWritten is null && avgPerDay > 0
                        ? CliText.F("Cli_Endurance_ProjectionMayBeOptimistic", projText)
                        : projText);
                else if (!tbwReached && !lowerTbwReached && hasTbwRating)
                    Field(CliText.T("Cli_Endurance_ProjectedToTbw"), CliText.F("Cli_Endurance_ProjectionWithheld", cfg.HighCoveragePercent));
            }
            // A crossing already behind the drive is known without history or coverage.
            if (!hasTbwRating)
                Field(CliText.T("Cli_Endurance_ProjectedToTbw"), CliText.T("Cli_Endurance_NoTbwRating"));
            else if (tbwReached)
                Field(CliText.T("Cli_Endurance_ProjectedToTbw"), CliText.T("Cli_Endurance_AlreadyReached"));
            else if (lowerTbwReached && !highCoverage)
                Field(CliText.T("Cli_Endurance_ProjectedToTbw"), CliText.T("Cli_Endurance_LowerReachedUpperWithheld"));
            Console.WriteLine();
        }
        return 0;
    }

    private static int Alerts(CliArgs a)
    {
        var repo = OpenRepo();
        bool all = a.Flag("all");
        int count = a.IntOpt(new[] { "count", "n" }, 15);
        var alerts = repo.GetRecentAlerts(count, unacknowledgedOnly: !all);

        Out.Header(all ? CliText.F("Cli_Alerts_HeaderRecent", count) : CliText.F("Cli_Alerts_HeaderUnacknowledged", count));
        if (alerts.Count == 0) { Out.Dim(CliText.T("Cli_Alerts_None")); return 0; }
        bool full = a.Flag("full");
        foreach (var al in alerts)
        {
            var prev = Console.ForegroundColor;
            Console.ForegroundColor = SevColor(al.Severity);
            Console.Write($"  #{al.Id,-4} {LocalTimeDisplay.FormatUtcWithZone(al.TimestampUtc, "MMM d h:mm tt")}  {TextWidth.PadRight(SevText(al.Severity), SeverityWidth())} ");
            Console.ForegroundColor = prev;
            Console.WriteLine(al.Acknowledged ? CliText.F("Cli_Alerts_AcknowledgedTitle", al.Title) : al.Title);
            if (full) Out.Dim($"        {al.Message}");
        }
        if (!full) Out.Dim("  " + CliText.T("Cli_Alerts_FullHint"));
        return 0;
    }

    private static int Ack(CliArgs a)
    {
        var repo = OpenRepo();
        if (a.Flag("all"))
        {
            repo.AcknowledgeAlerts();
            Console.WriteLine(CliText.T("Cli_Ack_AcknowledgedAll"));
            return 0;
        }
        var ids = a.Positionals.Select(p => long.TryParse(p, out var v) ? v : -1).Where(v => v > 0).ToList();
        if (ids.Count == 0) { Out.Error(CliText.F("Cli_Usage", "dam ack <id> [<id>...]  |  dam ack --all")); return 2; }
        repo.AcknowledgeAlerts(ids);
        Console.WriteLine(CliText.F("Cli_Ack_Acknowledged", ids.Count, string.Join(", ", ids)));
        return 0;
    }

    private static int Snooze(CliArgs a)
    {
        var repo = OpenRepo();
        var nowUtc = DateTime.UtcNow;
        var sub = (a.Positional(0) ?? "list").ToLowerInvariant();

        // "  Global : ..." and "  Process: ..." share a label column, 7 characters wide in English.
        int snoozeLabelWidth = Math.Max(7, Math.Max(
            TextWidth.Of(CliText.T("Cli_Snooze_Global")), TextWidth.Of(CliText.T("Cli_Snooze_Process"))));
        void SnoozeField(string label, string value) => Console.WriteLine($"  {TextWidth.PadRight(label, snoozeLabelWidth)}: {value}");

        switch (sub)
        {
            case "list":
                var g = repo.GetGlobalSnoozeUntil(nowUtc);
                Out.Header(CliText.T("Cli_Snooze_Header"));
                SnoozeField(CliText.T("Cli_Snooze_Global"), g is null
                    ? CliText.T("Cli_Snooze_None")
                    : CliText.F("Cli_Snooze_AllAlertsUntil", LocalTimeDisplay.FormatUtcWithZone(g.Value, "g")));
                var ps = repo.GetProcessSnoozes(nowUtc);
                if (ps.Count == 0) SnoozeField(CliText.T("Cli_Snooze_Process"), CliText.T("Cli_Snooze_None"));
                else foreach (var (name, until) in ps)
                    SnoozeField(CliText.T("Cli_Snooze_Process"), CliText.F("Cli_Snooze_ProcessUntil", name, LocalTimeDisplay.FormatUtcWithZone(until, "g")));
                return 0;

            case "process" or "proc":
            {
                var name = a.Positional(1);
                var dur = Duration.Parse(a.Positional(2));
                if (name is null || dur is null) { Out.Error(CliText.F("Cli_UsageWithExamples", "dam snooze process <name> <duration>", "30m, 1h, 1d, 1w")); return 2; }
                repo.SnoozeProcess(name, nowUtc + dur.Value);
                repo.AcknowledgeProcessAlerts(name);
                Console.WriteLine(CliText.F("Cli_Snooze_SnoozedProcess", name, Duration.Humanize(dur.Value), LocalTimeDisplay.FormatUtcWithZone(nowUtc + dur.Value, "g")));
                return 0;
            }

            case "all":
            {
                var dur = Duration.Parse(a.Positional(1));
                if (dur is null) { Out.Error(CliText.F("Cli_UsageWithExamples", "dam snooze all <duration>", "30m, 1h, 1d, 1w")); return 2; }
                repo.SnoozeAllAlerts(nowUtc + dur.Value);
                repo.AcknowledgeAlerts();
                Console.WriteLine(CliText.F("Cli_Snooze_SnoozedAll", Duration.Humanize(dur.Value), LocalTimeDisplay.FormatUtcWithZone(nowUtc + dur.Value, "g")));
                return 0;
            }

            case "clear":
            {
                if (a.Flag("global")) { repo.ClearGlobalSnooze(); Console.WriteLine(CliText.T("Cli_Snooze_ClearedGlobal")); return 0; }
                if (a.Flag("all"))
                {
                    repo.ClearGlobalSnooze();
                    foreach (var (name, _) in repo.GetProcessSnoozes(nowUtc)) repo.ClearProcessSnooze(name);
                    Console.WriteLine(CliText.T("Cli_Snooze_ClearedAll"));
                    return 0;
                }
                var target = a.Positional(1);
                if (target is null) { Out.Error(CliText.F("Cli_Usage", "dam snooze clear <name> | --global | --all")); return 2; }
                repo.ClearProcessSnooze(target);
                Console.WriteLine(CliText.F("Cli_Snooze_ClearedProcess", target));
                return 0;
            }

            default:
                Out.Error(CliText.F("Cli_Snooze_UnknownSubcommand", sub));
                Console.Error.WriteLine(CliText.F("Cli_UseSubcommands", "list | process <name> <dur> | all <dur> | clear <name>|--global|--all"));
                return 2;
        }
    }

    private static int Config(CliArgs a)
    {
        var store = new ConfigStore();
        var cfg = store.Current;
        var sub = (a.Positional(0) ?? "get").ToLowerInvariant();

        if (sub == "get")
        {
            var key = a.Positional(1);
            if (key is null)
            {
                Console.WriteLine(JsonSerializer.Serialize(cfg, AppConfig.SerializerOptions));
                return 0;
            }
            var prop = FindScalarProp(key);
            if (prop is null) { Out.Error(CliText.F("Cli_Config_UnknownKey", key)); return 2; }
            Console.WriteLine($"{prop.Name} = {prop.GetValue(cfg)}");
            return 0;
        }

        if (sub == "set")
        {
            var key = a.Positional(1);
            var val = a.Positional(2);
            if (key is null || val is null) { Out.Error(CliText.F("Cli_Usage", "dam config set <key> <value>")); return 2; }
            var prop = FindScalarProp(key);
            if (prop is null) { Out.Error(CliText.F("Cli_Config_UnknownSettableKey", key)); return 2; }
            object converted;
            try { converted = ConvertValue(prop.PropertyType, val); }
            catch { Out.Error(CliText.F("Cli_Config_CannotConvert", val, prop.PropertyType.Name, prop.Name)); return 2; }
            store.Update(config => prop.SetValue(config, converted));
            Console.WriteLine(CliText.F("Cli_Config_Saved", prop.Name, converted));
            return 0;
        }

        Out.Error(CliText.F("Cli_Config_UnknownSubcommand", sub));
        return 2;
    }

    private static PropertyInfo? FindScalarProp(string key)
        => typeof(AppConfig).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(p => p.CanWrite && p.CanRead
                && string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase)
                && IsScalar(p.PropertyType));

    private static bool IsScalar(Type t) => t == typeof(double) || t == typeof(int) || t == typeof(bool) || t == typeof(string);

    private static object ConvertValue(Type t, string val)
    {
        if (t == typeof(double)) return double.Parse(val, CultureInfo.InvariantCulture);
        if (t == typeof(int)) return int.Parse(val, CultureInfo.InvariantCulture);
        if (t == typeof(string)) return val;
        var v = val.ToLowerInvariant();
        return v is "1" or "true" or "yes" or "on";
    }

    private static int Watch(CliArgs a)
    {
        var repo = OpenRepo();
        var cfg = ConfigFactory();
        int interval = a.IntOpt(new[] { "interval", "i" }, Math.Max(2, cfg.DashboardRefreshSeconds));
        bool stop = false;
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };

        while (ShouldContinueWatch(stop, WatchIterationRequested))
        {
            try
            {
                WatchClear();
                var nowUtc = DateTime.UtcNow;
                Out.Header(CliText.F("Cli_Watch_Header", LocalTimeDisplay.FormatUtcWithZone(nowUtc, "h:mm:ss tt"), interval));
                Console.WriteLine();

                var disk = DiskInfo.PickPrimary(cfg.DisksToShow(repo.GetDisks()));
                if (disk is not null)
                {
                    var today = repo.GetDiskTotals(disk.DiskId, DateTime.Today.ToUniversalTime(), nowUtc).Write;
                    var hour = repo.GetDiskTotals(disk.DiskId, nowUtc.AddHours(-1), nowUtc).Write;
                    Console.WriteLine($"{disk.DisplayName}");
                    Console.WriteLine("  " + CliText.F("Cli_Watch_WrittenTodayLastHour", ByteFormat.Humanize(today), ByteFormat.Humanize(hour)));
                    Console.WriteLine();
                }

                var procs = repo.GetTopProcesses(nowUtc.AddMinutes(-60), nowUtc, 8);
                var rows = procs.Select(p => (IReadOnlyList<string>)new[] { p.ProcessName, ByteFormat.Humanize(p.WriteBytes) }).ToList();
                Out.Table(new[] { CliText.T("Cli_Column_TopProcess1h"), CliText.T("Cli_Column_Written") }, rows, new[] { false, true });

                var unacked = repo.GetRecentAlerts(500, unacknowledgedOnly: true).Count;
                if (unacked > 0) { Console.WriteLine(); Out.Error("  " + CliText.F("Cli_Watch_UnacknowledgedAlerts", unacked)); }
            }
            catch { /* transient DB lock — try again next tick */ }

            for (int i = 0; i < interval * 10 && !stop; i++) WatchDelay(100);
        }
        return 0;
    }

    internal static bool ShouldContinueWatch(bool stop, Func<bool> iterationRequested)
        => !stop && iterationRequested();

    private static int Help(CliArgs a) { PrintUsage(); return 0; }

    private static int Version()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        Console.WriteLine($"dam (Disk Activity Monitor CLI) {v}");
        return 0;
    }

    private static void PrintUsage()
    {
        Out.Header("dam — Disk Activity Monitor CLI");
        Console.WriteLine();
        Console.WriteLine(CliText.F("Cli_Usage", "dam <command> [options]"));
        Console.WriteLine();
        Console.WriteLine(CliText.T("Cli_Help_SectionStatus"));
        HelpLine("status", CliText.T("Cli_Help_Status"));
        HelpLine("disks", CliText.T("Cli_Help_Disks"));
        HelpLine("disks exclude <id>", CliText.T("Cli_Help_DisksExclude"));
        HelpLine("disks include <id>", CliText.T("Cli_Help_DisksInclude"));
        HelpLine("summary [--disk ID] [--all]", CliText.T("Cli_Help_Summary"));
        HelpLine("top [--minutes N] [--count N]", CliText.T("Cli_Help_Top"));
        HelpLine("process <name>", CliText.T("Cli_Help_Process"));
        HelpLine("files <name> [--minutes N] [--count N]", CliText.T("Cli_Help_Files"));
        HelpLine("trends [--range hour|day|week] [--count N] [--disk ID]", CliText.T("Cli_Help_Trends"), gap: 3);
        HelpLine("endurance [--disk ID] [--all]", CliText.T("Cli_Help_Endurance"));
        HelpLine("watch [--interval N]", CliText.T("Cli_Help_Watch"));
        Console.WriteLine();
        Console.WriteLine(CliText.T("Cli_Help_SectionAlerts"));
        HelpLine("alerts [--all] [--count N] [--full]", CliText.T("Cli_Help_Alerts"), gap: 3);
        HelpLine("ack <id> [<id>...]", CliText.T("Cli_Help_Ack"));
        HelpLine("ack --all", CliText.T("Cli_Help_AckAll"));
        Console.WriteLine();
        Console.WriteLine(CliText.T("Cli_Help_SectionSnooze"));
        HelpLine("snooze list", CliText.T("Cli_Help_SnoozeList"));
        HelpLine("snooze process <name> <dur>", CliText.T("Cli_Help_SnoozeProcess"));
        HelpLine("snooze all <dur>", CliText.T("Cli_Help_SnoozeAll"));
        HelpLine("snooze clear <name>", CliText.T("Cli_Help_SnoozeClear"));
        HelpLine("snooze clear --global", CliText.T("Cli_Help_SnoozeClearGlobal"));
        HelpLine("snooze clear --all", CliText.T("Cli_Help_SnoozeClearAll"));
        Console.WriteLine();
        Console.WriteLine(CliText.T("Cli_Help_SectionConfig"));
        HelpLine("config get [key]", CliText.T("Cli_Help_ConfigGet"));
        HelpLine("config set <key> <value>", CliText.T("Cli_Help_ConfigSet"));
        Console.WriteLine();
        HelpLine("version", CliText.T("Cli_Help_Version"));
        HelpLine("help", CliText.T("Cli_Help_Help"));
    }

    /// <summary>Writes one help row: the command syntax (never translated) in a 27-character column, then its description.</summary>
    private static void HelpLine(string syntax, string description, int gap = 2)
        => Console.WriteLine($"  {syntax.PadRight(27)}{new string(' ', gap)}{description}");
}
