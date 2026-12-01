using System.Globalization;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Core.Alerts;

/// <summary>
/// Evaluates rolling-window write thresholds for SSDs and noisy processes, persisting any
/// new alerts. Each rule has a stable key so repeats are throttled by a configurable cooldown.
/// </summary>
public sealed class AlertEngine
{
    private readonly MonitorRepository _repo;

    public AlertEngine(MonitorRepository repo) => _repo = repo;

    /// <summary>Runs after the per-process ranking query, before snoozes are checked again (tests only).</summary>
    internal Action? AfterProcessRanking { get; set; }

    /// <summary>
    /// Checks all rules at <paramref name="nowUtc"/> and returns the alerts that were newly
    /// raised (already persisted). Returns an empty list when nothing tripped or everything
    /// is still in cooldown.
    /// </summary>
    public List<AlertRecord> Evaluate(
        IEnumerable<DiskInfo> disks,
        AppConfig cfg,
        DateTime nowUtc,
        double highCoveragePercent = 90)
    {
        var raised = new List<AlertRecord>();
        var diskList = disks.ToList();

        // A global "snooze all alerts" suppresses every rule until it expires.
        if (_repo.IsGlobalSnoozeActive(nowUtc))
            return raised;

        var cooldown = TimeSpan.FromMinutes(Math.Max(1, cfg.AlertCooldownMinutes));

        foreach (var disk in diskList.Where(d => d.IsSsd))
        {
            EvaluateEndurance(raised, disk, cfg, cooldown, nowUtc, highCoveragePercent);

            // Rolling 1-hour write volume.
            var hourWrite = _repo.GetDiskTotals(disk.DiskId, nowUtc.AddHours(-1), nowUtc).Write;
            TryRaise(raised, cfg, cooldown, nowUtc,
                ruleKey: $"ssd-1h:{disk.DiskId}",
                value: hourWrite,
                thresholdBytes: cfg.SsdWarnGbPerHour * ByteFormat.GB,
                severity: AlertSeverity.Warning,
                title: $"High SSD write rate on {disk.DisplayName}",
                buildMessage: (v, t) => $"{ByteFormat.Humanize(v)} written in the last hour (threshold {ByteFormat.Humanize(t)}).");

            // Rolling 24-hour write volume - critical takes precedence over warning.
            var dayWrite = _repo.GetDiskTotals(disk.DiskId, nowUtc.AddHours(-24), nowUtc).Write;
            var critThreshold = cfg.SsdCriticalGbPerDay * ByteFormat.GB;
            var warnThreshold = cfg.SsdWarnGbPerDay * ByteFormat.GB;
            if (dayWrite >= critThreshold)
            {
                TryRaise(raised, cfg, cooldown, nowUtc,
                    ruleKey: $"ssd-24h:{disk.DiskId}",
                    value: dayWrite,
                    thresholdBytes: critThreshold,
                    severity: AlertSeverity.Critical,
                    title: $"Very high daily SSD writes on {disk.DisplayName}",
                    buildMessage: (v, t) => $"{ByteFormat.Humanize(v)} written in 24h (critical threshold {ByteFormat.Humanize(t)}). Sustained activity at this level shortens SSD life.");
            }
            else
            {
                TryRaise(raised, cfg, cooldown, nowUtc,
                    ruleKey: $"ssd-24h:{disk.DiskId}",
                    value: dayWrite,
                    thresholdBytes: warnThreshold,
                    severity: AlertSeverity.Warning,
                    title: $"Elevated daily SSD writes on {disk.DisplayName}",
                    buildMessage: (v, t) => $"{ByteFormat.Humanize(v)} written in the last 24 hours (threshold {ByteFormat.Humanize(t)}).");
            }

        }

        // The three heaviest writers in the last hour that the user has not snoozed. Snoozed
        // processes are left out before the limit, so they never hide another heavy writer.
        var rankFromUtc = nowUtc.AddHours(-1);
        var snoozedProcs = _repo.GetActiveProcessSnoozes(nowUtc);
        var topProcs = _repo.GetTopProcesses(rankFromUtc, nowUtc, topN: 3, excludedNames: snoozedProcs);
        AfterProcessRanking?.Invoke();
        // A snooze saved while the ranking ran is honoured too; rank again so the next writer
        // takes the place it frees.
        var latestSnoozes = _repo.GetActiveProcessSnoozes(nowUtc);
        if (topProcs.Any(p => latestSnoozes.Contains(p.ProcessName)))
            topProcs = _repo.GetTopProcesses(rankFromUtc, nowUtc, topN: 3, excludedNames: latestSnoozes);
        var procThreshold = cfg.ProcessWarnGbPerHour * ByteFormat.GB;
        string? physicalDiskWrites = null;
        string PhysicalDiskWrites() => physicalDiskWrites ??= FormatPhysicalDiskWrites(diskList, nowUtc);
        foreach (var p in topProcs)
        {
            TryRaise(raised, cfg, cooldown, nowUtc,
                ruleKey: $"proc-1h:{p.ProcessName}",
                value: p.WriteBytes,
                thresholdBytes: procThreshold,
                severity: AlertSeverity.Warning,
                title: $"Process '{p.ProcessName}' is requesting heavy file writes",
                buildMessage: (v, t) =>
                    $"{p.ProcessName} logical file-write requests \u2014 {FormatBreakdown(nowUtc, (f, to) => _repo.GetProcessWrite(p.ProcessName, f, to))} (threshold {ByteFormat.Humanize(t)}/h). Physical disk writes may be lower. {PhysicalDiskWrites()}");
        }

        // Combined: all processes together in the last hour.
        var allHourWrite = _repo.GetAllProcessesWrite(nowUtc.AddHours(-1), nowUtc);
        TryRaise(raised, cfg, cooldown, nowUtc,
            ruleKey: "procs-all-1h",
            value: allHourWrite,
            thresholdBytes: cfg.AllProcessesWarnGbPerHour * ByteFormat.GB,
            severity: AlertSeverity.Warning,
            title: "All processes combined are requesting heavy file writes",
            buildMessage: (v, t) =>
                $"All processes combined logical file-write requests \u2014 {FormatBreakdown(nowUtc, (f, to) => _repo.GetAllProcessesWrite(f, to))} (threshold {ByteFormat.Humanize(t)}/h). Physical disk writes may be lower. {PhysicalDiskWrites()}");

        return raised;
    }

    /// <summary>
    /// Evaluates aggregated Windows System log Disk event 11 records. Device numbers are mapped
    /// to the currently detected disk/volumes when possible, while retaining the reported device
    /// path because removable-disk numbers can be reassigned after reconnecting hardware.
    /// </summary>
    public List<AlertRecord> EvaluateControllerErrors(
        IEnumerable<DiskInfo> disks,
        IEnumerable<DiskControllerErrorSummary> errors,
        AppConfig cfg,
        DateTime nowUtc)
    {
        var raised = new List<AlertRecord>();
        if (!cfg.EnableControllerErrorAlerts || cfg.ControllerErrorWarnCount <= 0 || _repo.IsGlobalSnoozeActive(nowUtc))
            return raised;

        var cooldown = TimeSpan.FromMinutes(Math.Max(1, cfg.AlertCooldownMinutes));
        int windowDays = Math.Clamp(cfg.ControllerErrorWindowDays, 1, 365);
        int warnCount = Math.Max(1, cfg.ControllerErrorWarnCount);
        int criticalCount = cfg.ControllerErrorCriticalCount > 0
            ? Math.Max(warnCount, cfg.ControllerErrorCriticalCount)
            : int.MaxValue;
        // Disk event 11 names the Windows disk number, so match it to the drive attached there now.
        var disksByNumber = disks
            .Where(d => d.DeviceNumber is not null)
            .GroupBy(d => d.DeviceNumber!.Value.ToString(CultureInfo.InvariantCulture), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var error in errors.Where(e => e.Count >= warnCount))
        {
            disksByNumber.TryGetValue(error.DiskId, out var disk);
            bool critical = error.Count >= criticalCount;
            var severity = critical ? AlertSeverity.Critical : AlertSeverity.Warning;
            int threshold = critical ? criticalCount : warnCount;
            string target = disk is not null && !string.IsNullOrWhiteSpace(disk.Volumes)
                ? disk.Volumes.Trim()
                : $"Harddisk{error.DiskId}";
            string mapping = disk is null
                ? "The physical disk is not currently present, so no volume mapping is available."
                : $"That device number currently maps to {disk.DisplayName}.";
            string latest = LocalTimeDisplay.FormatUtcWithZone(error.LatestUtc, "MMM d, yyyy h:mm tt");
            string countWord = error.Count == 1 ? "error" : "errors";

            Emit(raised, cooldown, nowUtc,
                ruleKey: $"disk-controller:{error.DiskId}",
                severity: severity,
                title: $"{(critical ? "Repeated" : "Storage")} controller errors on {target}",
                message: $"Windows logged {error.Count} Disk event 11 controller {countWord} for {error.DevicePath} in the last {windowDays} days; latest {latest}. {mapping} A drive may still report Healthy/Online while USB/SATA cable, port, power, enclosure, or controller instability causes intermittent read failures. Back up important data and inspect or change the connection.",
                value: error.Count,
                threshold: threshold);
        }

        return raised;
    }

    // Rolling windows shown in process write-volume alert messages.
    private static readonly (string Label, int Minutes)[] BreakdownWindows =
    {
        ("1m", 1), ("5m", 5), ("15m", 15), ("30m", 30), ("1h", 60),
    };

    /// <summary>Rule key of the alert raised when per-process attribution falls back to Win32 counters.</summary>
    public const string ProcessAttributionRuleKey = "process-attribution";

    /// <summary>
    /// Raises, at <paramref name="nowUtc"/>, a warning that ETW per-process attribution stopped at
    /// <paramref name="stoppedUtc"/> and the collector switched to the Win32 process I/O counters at
    /// <paramref name="switchedUtc"/>; those counters measure differently and have no per-file
    /// breakdown. Snoozes and cooldown are checked at <paramref name="nowUtc"/>, which is later than
    /// the switch when an earlier attempt to record the alert failed. Returns the persisted alert,
    /// or null when alerts are snoozed or the rule is in cooldown.
    /// </summary>
    public AlertRecord? ReportProcessAttributionFallback(AppConfig cfg, DateTime nowUtc, DateTime switchedUtc, DateTime stoppedUtc, string reason)
    {
        if (_repo.IsGlobalSnoozeActive(nowUtc))
            return null;

        const string format = "MMM d, h:mm:ss tt";
        var raised = new List<AlertRecord>();
        Emit(raised, TimeSpan.FromMinutes(Math.Max(1, cfg.AlertCooldownMinutes)), nowUtc,
            ruleKey: ProcessAttributionRuleKey,
            severity: AlertSeverity.Warning,
            title: "Process write tracking switched to Win32 counters",
            message: $"The ETW kernel file-I/O session that attributes writes to processes stopped at {LocalTimeDisplay.FormatUtcWithZone(stoppedUtc, format)} ({reason}), and the collector could not keep it running. Since {LocalTimeDisplay.FormatUtcWithZone(switchedUtc, format)}, process totals come from Win32 process I/O counters: they also count pipe and device I/O, so they read higher, and per-file breakdowns are unavailable. Process I/O between those two times was not recorded. Restart the DiskActivityMonitor service to return to ETW.",
            value: 1,
            threshold: 1);
        return raised.FirstOrDefault();
    }

    private string FormatPhysicalDiskWrites(IEnumerable<DiskInfo> disks, DateTime nowUtc)
    {
        var end = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, 0, DateTimeKind.Utc);
        var writes = disks
            .Select(d => (Disk: d, Write: _repo.GetDiskTotals(d.DiskId, end.AddHours(-1), end).Write))
            .Where(x => x.Write > 0)
            .OrderByDescending(x => x.Write)
            .ToList();

        if (writes.Count == 0)
            return "No per-drive physical writes were recorded in the last completed hour.";

        string summary = string.Join("; ", writes.Select(x => $"{x.Disk.DisplayName}: {ByteFormat.Humanize(x.Write)}"));
        return $"Physical writes by drive (all processes, last hour): {summary}. Process requests cannot be assigned to one drive exactly.";
    }

    /// <summary>Formats write totals across the recent rolling windows, e.g. "1m: 0.8 GB, 5m: 4.1 GB, ...".</summary>
    private static string FormatBreakdown(DateTime nowUtc, Func<DateTime, DateTime, long> windowWrite)
    {
        // Writes are bucketed per minute and the current partial minute isn't flushed yet, so
        // align the windows to the last completed minute; otherwise the 1-minute window reads 0.
        var end = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, 0, DateTimeKind.Utc);
        return string.Join(", ", BreakdownWindows.Select(w => $"{w.Label}: {ByteFormat.Humanize(windowWrite(end.AddMinutes(-w.Minutes), end))}"));
    }

    private void TryRaise(
        List<AlertRecord> raised,
        AppConfig cfg,
        TimeSpan cooldown,
        DateTime nowUtc,
        string ruleKey,
        double value,
        double thresholdBytes,
        AlertSeverity severity,
        string title,
        Func<double, double, string> buildMessage)
    {
        if (thresholdBytes <= 0 || value < thresholdBytes)
            return;

        Emit(raised, cooldown, nowUtc, ruleKey, severity, title, buildMessage(value, thresholdBytes), value, thresholdBytes);
    }

    private void Emit(
        List<AlertRecord> raised,
        TimeSpan cooldown,
        DateTime nowUtc,
        string ruleKey,
        AlertSeverity severity,
        string title,
        string message,
        double value,
        double threshold)
    {
        if (_repo.IsAlertRuleSnoozed(ruleKey, nowUtc))
            return;

        var last = _repo.GetLastAlertTime(ruleKey);
        if (last is not null && nowUtc - last.Value < cooldown)
            return;

        var alert = new AlertRecord
        {
            TimestampUtc = nowUtc,
            Severity = severity,
            RuleKey = ruleKey,
            Title = title,
            Message = message,
            Value = value,
            Threshold = threshold,
        };
        alert.Id = _repo.InsertAlert(alert);
        raised.Add(alert);
    }

    private void EvaluateEndurance(
        List<AlertRecord> raised,
        DiskInfo disk,
        AppConfig config,
        TimeSpan cooldown,
        DateTime nowUtc,
        double highCoveragePercent)
    {
        EnduranceAlertThreshold threshold = config.EffectiveEnduranceAlert(disk.DiskId);
        var reasons = new List<string>();
        double alertValue = 0;
        double alertThreshold = 0;
        // Only SMART wear measures this drive's actual wear; a TBW rating is a write budget, not end of life.
        bool smartEvidence = false;
        bool configuredRatingEvidence = false;
        bool smartMentioned = false;

        bool ratingConfigured = config.HasConfiguredTbw(disk.DiskId);
        double tbwLow = config.EffectiveTbw(disk.DiskId);
        double? tbwHigh = config.EffectiveTbwUpper(disk.DiskId);
        double tbwLowBytes = tbwLow * ByteFormat.TB;
        double tbwHighBytes = (tbwHigh ?? tbwLow) * ByteFormat.TB;
        string tbwLabel = tbwHigh is double high ? $"{tbwLow:0.#} to {high:0.#} TBW" : $"{tbwLow:0.#} TBW";
        string ratingText = ratingConfigured
            ? $"this drive's configured {tbwLabel} rating"
            : $"the assumed {tbwLabel} default rating";
        int? smartWear = disk.WearPercent;
        long? lifetimeWritten = disk.LifetimeBytesWritten;

        if (threshold.EnableRemainingPercent && smartWear is int wear)
        {
            double remaining = Math.Clamp(100.0 - wear, 0, 100);
            if (remaining <= threshold.RemainingPercent)
            {
                reasons.Add($"The drive's SMART data reports {wear}% of its endurance used ({remaining:0.##}% remaining); the warning threshold is {threshold.RemainingPercent:0.##}% remaining.");
                alertValue = remaining;
                alertThreshold = threshold.RemainingPercent;
                smartEvidence = true;
                smartMentioned = true;
            }
        }

        // The assumed default rating is only a fallback for drives that report no SMART wear.
        if (threshold.EnableTbwConsumed
            && lifetimeWritten is long written
            && tbwLowBytes > 0
            && (ratingConfigured || smartWear is null))
        {
            double usedOfLower = written / tbwLowBytes * 100.0;
            if (usedOfLower >= threshold.TbwConsumedPercent)
            {
                string share = tbwHigh.HasValue
                    ? $"{written / tbwHighBytes * 100.0:0.##}% to {usedOfLower:0.##}%"
                    : $"{usedOfLower:0.##}%";
                string basis = tbwHigh.HasValue ? "of the rating's lower bound" : "of the rating";
                string caveat = ratingConfigured
                    ? ""
                    : " This drive reports no SMART wear and has no configured TBW rating, so this is only an estimate.";
                reasons.Add($"Lifetime writes of {ByteFormat.Humanize(written)} are {share} of {ratingText}; the warning threshold is {threshold.TbwConsumedPercent:0.##}% {basis}.{caveat}");
                alertValue = usedOfLower;
                alertThreshold = threshold.TbwConsumedPercent;
                configuredRatingEvidence |= ratingConfigured;
            }
        }

        DateTime? earliest = _repo.GetEarliestSample(disk.DiskId);
        if (threshold.EnableProjectedLife)
        {
            // A limit that has already been passed is known without a write rate or coverage.
            bool smartProjection = !ratingConfigured && smartWear is > 0 && (lifetimeWritten is not null || smartWear >= 100);
            bool tbwProjection = !smartProjection && tbwLowBytes > 0;
            double? consumed = tbwProjection
                ? lifetimeWritten ?? (earliest is DateTime since ? _repo.GetDiskTotals(disk.DiskId, since, nowUtc).Write : null)
                : null;
            bool limitReached = smartProjection ? smartWear >= 100 : tbwProjection && consumed >= tbwHighBytes;
            bool lowerBoundReached = tbwProjection && consumed >= tbwLowBytes;

            double avgPerDay = 0;
            bool highCoverage = false;
            if (earliest is DateTime first && nowUtc - first >= TimeSpan.FromHours(24))
            {
                MonitoringRateStats recentRate = _repo.GetRecentDiskWriteRate(
                    disk.DiskId,
                    nowUtc,
                    highCoveragePercent,
                    config.EnduranceCoverageWindowDays);
                highCoverage = recentRate.HasHighCoverage;
                if (highCoverage)
                    avgPerDay = recentRate.MonitoredBytesPerHour * 24.0;
            }

            if ((smartProjection || tbwProjection) && (limitReached || lowerBoundReached || avgPerDay > 0))
            {
                string rate = ByteFormat.Humanize(avgPerDay);
                double daysLow;
                double daysHigh;
                string description;
                if (smartProjection)
                {
                    int w = smartWear!.Value;
                    if (limitReached)
                    {
                        daysLow = daysHigh = 0;
                        description = $"The drive's SMART wear has already reached {w}%.";
                    }
                    else
                    {
                        // Whole-percent SMART wear means the true value lies between w and w+1.
                        double lifetime = lifetimeWritten!.Value;
                        daysLow = Math.Max(0, lifetime * (100.0 / (w + 1) - 1)) / avgPerDay;
                        daysHigh = Math.Max(0, lifetime * (100.0 / w - 1)) / avgPerDay;
                        description = $"At {rate}/day, the drive's SMART wear reaches 100% in {FormatSpan(daysLow, daysHigh)}, extrapolated from {w}% used after {ByteFormat.Humanize(lifetime)} written.";
                    }
                }
                else if (limitReached)
                {
                    daysLow = daysHigh = 0;
                    description = $"Lifetime writes have already passed {ratingText}.";
                }
                else if (lowerBoundReached)
                {
                    daysLow = 0;
                    daysHigh = avgPerDay > 0 ? (tbwHighBytes - consumed!.Value) / avgPerDay : double.NaN;
                    description = avgPerDay > 0
                        ? $"Lifetime writes have passed the lower bound of {ratingText}; at {rate}/day the upper bound is reached in {FormatRemainingTime(daysHigh)}."
                        : highCoverage
                            ? $"Lifetime writes have passed the lower bound of {ratingText}; no writes were recorded recently, so the time to its upper bound cannot be projected."
                            : $"Lifetime writes have passed the lower bound of {ratingText}; the time to its upper bound needs more monitoring coverage.";
                }
                else
                {
                    double used = consumed ?? 0;
                    daysLow = (tbwLowBytes - used) / avgPerDay;
                    daysHigh = (tbwHighBytes - used) / avgPerDay;
                    description = $"At {rate}/day, {ratingText} is reached in {FormatSpan(daysLow, daysHigh)}.";
                }

                if (daysLow <= threshold.RemainingLifeDays)
                {
                    bool upperPending = !limitReached && avgPerDay > 0;
                    reasons.Add($"{description} The projected-time warning threshold is {FormatRemainingTime(threshold.RemainingLifeDays)}."
                        + (lifetimeWritten is null && upperPending
                            ? " Writes made before monitoring began are unknown, so the actual time may be shorter."
                            : ""));
                    alertValue = daysLow;
                    alertThreshold = threshold.RemainingLifeDays;
                    smartEvidence |= smartProjection;
                    configuredRatingEvidence |= ratingConfigured;
                    smartMentioned |= smartProjection;
                }
            }
        }

        if (reasons.Count == 0)
            return;

        if (smartWear is int reported && !smartMentioned)
            reasons.Insert(1, $"The drive's SMART data reports {reported}% of its endurance used.");
        reasons.Add(smartEvidence
            ? "Back up important data and plan drive replacement."
            : configuredRatingEvidence
                ? "Drives often keep working past their rated TBW; back up important data and watch the drive's SMART health."
                : "Back up important data, and set this drive's rated TBW in Settings (or use Look up rated TBW) for an accurate estimate.");

        Emit(
            raised,
            cooldown,
            nowUtc,
            ruleKey: $"endurance-health:{disk.DiskId}",
            severity: AlertSeverity.Warning,
            title: $"Endurance warning for {disk.DisplayName}",
            message: string.Join(" ", reasons),
            value: alertValue,
            threshold: alertThreshold);
    }

    internal static string FormatRemainingTime(double days)
    {
        if (!double.IsFinite(days) || days < 0) return "an unknown time";
        if (days < 2) return $"{Math.Max(0, days):0.#} days";
        if (days < 60) return $"{days:0} days";
        if (days < 730) return $"{days / (365.25 / 12.0):0.#} months";
        return $"{days / 365.25:0.#} years";
    }

    private static string FormatSpan(double daysLow, double daysHigh)
    {
        string low = FormatRemainingTime(daysLow);
        string high = FormatRemainingTime(daysHigh);
        return high == low ? low : $"{low} to {high}";
    }
}
