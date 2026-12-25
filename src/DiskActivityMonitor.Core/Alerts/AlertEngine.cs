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
    /// Writes alert text in the language the tray user chose (<see cref="AppConfig.AlertLanguage"/>),
    /// or in the service's own Windows display language when none is set, until disposed.
    /// </summary>
    private static UiCultureScope EnterAlertLanguage(AppConfig cfg)
        => UiCultureScope.Enter(AppLanguages.Find(cfg.AlertLanguage));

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
        using var language = EnterAlertLanguage(cfg);
        var raised = new List<AlertRecord>();
        var diskList = cfg.MonitoredDisks(disks);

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
                title: CoreText.F("Alert_HighSsdWriteRateTitle", disk.DisplayName),
                buildMessage: (v, t) => CoreText.F("Alert_HighSsdWriteRateMessage", ByteFormat.Humanize(v), ByteFormat.Humanize(t)));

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
                    title: CoreText.F("Alert_VeryHighDailySsdWritesTitle", disk.DisplayName),
                    buildMessage: (v, t) => CoreText.F("Alert_VeryHighDailySsdWritesMessage", ByteFormat.Humanize(v), ByteFormat.Humanize(t)));
            }
            else
            {
                TryRaise(raised, cfg, cooldown, nowUtc,
                    ruleKey: $"ssd-24h:{disk.DiskId}",
                    value: dayWrite,
                    thresholdBytes: warnThreshold,
                    severity: AlertSeverity.Warning,
                    title: CoreText.F("Alert_ElevatedDailySsdWritesTitle", disk.DisplayName),
                    buildMessage: (v, t) => CoreText.F("Alert_ElevatedDailySsdWritesMessage", ByteFormat.Humanize(v), ByteFormat.Humanize(t)));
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
                title: CoreText.F("Alert_ProcessHeavyWritesTitle", p.ProcessName),
                buildMessage: (v, t) => CoreText.F(
                    "Alert_ProcessHeavyWritesMessage",
                    p.ProcessName,
                    FormatBreakdown(nowUtc, (f, to) => _repo.GetProcessWrite(p.ProcessName, f, to)),
                    ByteFormat.Humanize(t),
                    PhysicalDiskWrites()));
        }

        // Combined: all processes together in the last hour.
        var allHourWrite = _repo.GetAllProcessesWrite(nowUtc.AddHours(-1), nowUtc);
        TryRaise(raised, cfg, cooldown, nowUtc,
            ruleKey: "procs-all-1h",
            value: allHourWrite,
            thresholdBytes: cfg.AllProcessesWarnGbPerHour * ByteFormat.GB,
            severity: AlertSeverity.Warning,
            title: CoreText.T("Alert_AllProcessesHeavyWritesTitle"),
            buildMessage: (v, t) => CoreText.F(
                "Alert_AllProcessesHeavyWritesMessage",
                FormatBreakdown(nowUtc, (f, to) => _repo.GetAllProcessesWrite(f, to)),
                ByteFormat.Humanize(t),
                PhysicalDiskWrites()));

        return raised;
    }

    /// <summary>
    /// Evaluates aggregated Windows System log Disk event 11 records. Device numbers are mapped
    /// to the currently detected disk/volumes when possible, while retaining the reported device
    /// path because removable-disk numbers can be reassigned after reconnecting hardware. Errors on a
    /// drive that is not monitored raise nothing.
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

        using var language = EnterAlertLanguage(cfg);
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
            if (disk is not null && !cfg.IsDiskMonitored(disk))
                continue;
            bool critical = error.Count >= criticalCount;
            var severity = critical ? AlertSeverity.Critical : AlertSeverity.Warning;
            int threshold = critical ? criticalCount : warnCount;
            string target = disk is not null && !string.IsNullOrWhiteSpace(disk.Volumes)
                ? disk.Volumes.Trim()
                : $"Harddisk{error.DiskId}";
            string mapping = disk is null
                ? CoreText.T("Alert_ControllerDiskNotPresent")
                : CoreText.F("Alert_ControllerDiskMapsTo", disk.DisplayName);
            string latest = LocalTimeDisplay.FormatUtcWithZone(error.LatestUtc, "MMM d, yyyy h:mm tt");

            Emit(raised, cooldown, nowUtc,
                ruleKey: $"disk-controller:{error.DiskId}",
                severity: severity,
                title: critical
                    ? CoreText.F("Alert_ControllerErrorsRepeatedTitle", target)
                    : CoreText.F("Alert_ControllerErrorsStorageTitle", target),
                message: error.Count == 1
                    ? CoreText.F("Alert_ControllerErrorsMessageOne", error.Count, error.DevicePath, windowDays, latest, mapping)
                    : CoreText.F("Alert_ControllerErrorsMessageMany", error.Count, error.DevicePath, windowDays, latest, mapping),
                value: error.Count,
                threshold: threshold);
        }

        return raised;
    }

    // Rolling windows, in minutes, shown in process write-volume alert messages.
    private static readonly int[] BreakdownWindowMinutes = { 1, 5, 15, 30, 60 };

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

        using var language = EnterAlertLanguage(cfg);
        const string format = "MMM d, h:mm:ss tt";
        var raised = new List<AlertRecord>();
        Emit(raised, TimeSpan.FromMinutes(Math.Max(1, cfg.AlertCooldownMinutes)), nowUtc,
            ruleKey: ProcessAttributionRuleKey,
            severity: AlertSeverity.Warning,
            title: CoreText.T("Alert_ProcessAttributionFallbackTitle"),
            message: CoreText.F(
                "Alert_ProcessAttributionFallbackMessage",
                LocalTimeDisplay.FormatUtcWithZone(stoppedUtc, format),
                reason,
                LocalTimeDisplay.FormatUtcWithZone(switchedUtc, format)),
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
            return CoreText.T("Alert_NoPhysicalWritesLastHour");

        string summary = string.Join("; ", writes.Select(x => $"{x.Disk.DisplayName}: {ByteFormat.Humanize(x.Write)}"));
        return CoreText.F("Alert_PhysicalWritesByDrive", summary);
    }

    /// <summary>Formats write totals across the recent rolling windows, e.g. "1m: 0.8 GB, 5m: 4.1 GB, ...".</summary>
    private static string FormatBreakdown(DateTime nowUtc, Func<DateTime, DateTime, long> windowWrite)
    {
        // Writes are bucketed per minute and the current partial minute isn't flushed yet, so
        // align the windows to the last completed minute; otherwise the 1-minute window reads 0.
        var end = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, 0, DateTimeKind.Utc);
        return string.Join(", ", BreakdownWindowMinutes.Select(minutes =>
        {
            string written = ByteFormat.Humanize(windowWrite(end.AddMinutes(-minutes), end));
            return minutes % 60 == 0
                ? CoreText.F("Alert_BreakdownHours", minutes / 60, written)
                : CoreText.F("Alert_BreakdownMinutes", minutes, written);
        }));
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
        string tbwLabel = tbwHigh is double high
            ? CoreText.F("Alert_TbwRangeLabel", tbwLow, high)
            : CoreText.F("Alert_TbwLabel", tbwLow);
        string ratingText = ratingConfigured
            ? CoreText.F("Alert_ConfiguredRating", tbwLabel)
            : CoreText.F("Alert_AssumedDefaultRating", tbwLabel);
        int? smartWear = disk.WearPercent;
        long? lifetimeWritten = disk.LifetimeBytesWritten;

        if (threshold.EnableRemainingPercent && smartWear is int wear)
        {
            double remaining = Math.Clamp(100.0 - wear, 0, 100);
            if (remaining <= threshold.RemainingPercent)
            {
                reasons.Add(CoreText.F("Alert_SmartWearReason", wear, remaining, threshold.RemainingPercent));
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
                    ? CoreText.F("Alert_TbwShareRange", written / tbwHighBytes * 100.0, usedOfLower)
                    : CoreText.F("Alert_TbwShare", usedOfLower);
                string caveat = ratingConfigured
                    ? ""
                    : " " + CoreText.T("Alert_TbwEstimateCaveat");
                string reason = tbwHigh.HasValue
                    ? CoreText.F("Alert_TbwConsumedReasonLowerBound", ByteFormat.Humanize(written), share, ratingText, threshold.TbwConsumedPercent)
                    : CoreText.F("Alert_TbwConsumedReason", ByteFormat.Humanize(written), share, ratingText, threshold.TbwConsumedPercent);
                reasons.Add(reason + caveat);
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
                        description = CoreText.F("Alert_SmartWearReached", w);
                    }
                    else
                    {
                        // Whole-percent SMART wear means the true value lies between w and w+1.
                        double lifetime = lifetimeWritten!.Value;
                        daysLow = Math.Max(0, lifetime * (100.0 / (w + 1) - 1)) / avgPerDay;
                        daysHigh = Math.Max(0, lifetime * (100.0 / w - 1)) / avgPerDay;
                        description = CoreText.F("Alert_SmartWearProjection", rate, FormatSpan(daysLow, daysHigh), w, ByteFormat.Humanize(lifetime));
                    }
                }
                else if (limitReached)
                {
                    daysLow = daysHigh = 0;
                    description = CoreText.F("Alert_LifetimePassedRating", ratingText);
                }
                else if (lowerBoundReached)
                {
                    daysLow = 0;
                    daysHigh = avgPerDay > 0 ? (tbwHighBytes - consumed!.Value) / avgPerDay : double.NaN;
                    description = avgPerDay > 0
                        ? CoreText.F("Alert_LowerBoundPassedProjection", ratingText, rate, FormatRemainingTime(daysHigh))
                        : highCoverage
                            ? CoreText.F("Alert_LowerBoundPassedNoWrites", ratingText)
                            : CoreText.F("Alert_LowerBoundPassedNeedsCoverage", ratingText);
                }
                else
                {
                    double used = consumed ?? 0;
                    daysLow = (tbwLowBytes - used) / avgPerDay;
                    daysHigh = (tbwHighBytes - used) / avgPerDay;
                    description = CoreText.F("Alert_RatingProjection", rate, ratingText, FormatSpan(daysLow, daysHigh));
                }

                if (daysLow <= threshold.RemainingLifeDays)
                {
                    bool upperPending = !limitReached && avgPerDay > 0;
                    reasons.Add(description + " " + CoreText.F("Alert_ProjectedTimeThreshold", FormatRemainingTime(threshold.RemainingLifeDays))
                        + (lifetimeWritten is null && upperPending
                            ? " " + CoreText.T("Alert_EarlierWritesUnknown")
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
            reasons.Insert(1, CoreText.F("Alert_SmartWearUsed", reported));
        reasons.Add(smartEvidence
            ? CoreText.T("Alert_AdvicePlanReplacement")
            : configuredRatingEvidence
                ? CoreText.T("Alert_AdviceWatchSmartHealth")
                : CoreText.T("Alert_AdviceSetRatedTbw"));

        Emit(
            raised,
            cooldown,
            nowUtc,
            ruleKey: $"endurance-health:{disk.DiskId}",
            severity: AlertSeverity.Warning,
            title: CoreText.F("Alert_EnduranceWarningTitle", disk.DisplayName),
            message: string.Join(" ", reasons),
            value: alertValue,
            threshold: alertThreshold);
    }

    internal static string FormatRemainingTime(double days)
    {
        if (!double.IsFinite(days) || days < 0) return CoreText.T("Alert_UnknownTime");
        if (days < 2) return CoreText.F("Alert_DaysFraction", Math.Max(0, days));
        if (days < 60) return CoreText.F("Alert_Days", days);
        if (days < 730) return CoreText.F("Alert_Months", days / (365.25 / 12.0));
        return CoreText.F("Alert_Years", days / 365.25);
    }

    private static string FormatSpan(double daysLow, double daysHigh)
    {
        string low = FormatRemainingTime(daysLow);
        string high = FormatRemainingTime(daysHigh);
        return high == low ? low : CoreText.F("Alert_TimeRange", low, high);
    }
}
