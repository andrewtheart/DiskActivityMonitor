using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Threading;
using DiskActivityMonitor.Core;
using DiskActivityMonitor.Core.Ai;
using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Localization;
using DiskActivityMonitor.Core.Models;
using DiskActivityMonitor.Core.Updates;
using Microsoft.Toolkit.Uwp.Notifications;

namespace DiskActivityMonitor.Tray;

/// <summary>
/// Owns the system-tray icon, its context menu, periodic tooltip/icon refresh, and balloon
/// notifications for new alerts. Lazily creates the dashboard window on demand.
/// </summary>
internal sealed class TrayController : IDisposable
{
    private const string ProductName = "Disk Activity Monitor";

    private readonly MonitorRepository _repo;
    private readonly ConfigStore _config;
    private readonly UserSettingsStore _userSettings;
    private readonly NotifyIcon _notifyIcon = new();
    private DarkTrayContextMenu? _trayMenu;
    private ToolStripMenuItem? _openDashboardItem;
    private ToolStripMenuItem? _openDataFolderItem;
    private ToolStripMenuItem? _exitItem;
    private (string Label, long TodayWrite)? _tooltipDisk;
    private bool _disposed;
    private readonly DispatcherTimer _timer;
    private readonly AutoSuspendManager _autoSuspend;

    private MainWindow? _window;
    private AlertSeverity? _iconSeverity;
    private Color _currentColor = TrayIconFactory.Ok;
    private long _lastBalloonAlertId;
    private Icon? _currentIcon;
    private readonly DispatcherTimer _toastTimer;
    private readonly Queue<AlertRecord> _toastQueue = new();
    internal Action<ToastContentBuilder> ToastPresenter { get; set; }
    internal Action<int, string, string, ToolTipIcon> BalloonPresenter { get; set; }
    internal Action<string, Exception> ToastErrorLogger { get; set; } = LogToastError;
    internal Action TbwSetupPresenter { get; set; }
    internal Action StartupPromptsRunner { get; set; }
    internal Action DashboardPresenter { get; set; }
    internal Action DataFolderPresenter { get; set; }
    internal Action ExitRequester { get; set; }
    internal Func<string, CancellationToken, Task<AppUpdateCheckResult?>> AppUpdateCheck { get; set; } =
        (version, cancellationToken) => AppUpdateChecker.CheckLatestAsync(version, cancellationToken: cancellationToken);
    internal Action<AppUpdateCheckResult, AppReleaseInfo> AppUpdateAvailablePresenter { get; set; }

    /// <summary>Alerts are treated as timestamped events shown once; the icon color and the
    /// dashboard log reflect only alerts raised within this trailing window, then auto-clear.</summary>
    private static readonly TimeSpan RecentAlertWindow = TimeSpan.FromHours(1);

    public TrayController(MonitorRepository repo, ConfigStore config, UserSettingsStore userSettings)
    {
        _repo = repo;
        _config = config;
        _userSettings = userSettings;
        _autoSuspend = new AutoSuspendManager(repo, userSettings);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _timer.Tick += (_, _) => SafeUpdate();
        // Drains queued alert toasts one at a time so each is visible (Windows replaces an
        // on-screen balloon when a new one is shown).
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _toastTimer.Tick += (_, _) => DrainToastQueue();
        ToastPresenter = typeof(ToastContentBuilder)
            .GetMethod(nameof(ToastContentBuilder.Show), Type.EmptyTypes)!
            .CreateDelegate<Action<ToastContentBuilder>>();
        BalloonPresenter = _notifyIcon.ShowBalloonTip;
        TbwSetupPresenter = () =>
        {
            ShowDashboard();
            _window!.ShowTbwOnlineSetup();
        };
        AppUpdateAvailablePresenter = (check, release) =>
        {
            ShowDashboard();
            _window!.ShowAppUpdateRelease(check, release);
        };
        StartupPromptsRunner = RunStartupPrompts;
        DashboardPresenter = ShowDashboard;
        DataFolderPresenter = OpenDataFolder;
        ExitRequester = () => System.Windows.Application.Current.Shutdown();
    }

    public void Initialize()
    {
        SetIcon(TrayIconFactory.Ok, AlertSeverity.Info);
        _notifyIcon.Visible = true;
        _notifyIcon.Text = ProductName;
        _notifyIcon.DoubleClick += OnOpenDashboard;

        _trayMenu = new DarkTrayContextMenu();
        _openDashboardItem = _trayMenu.AddCommand("", OnOpenDashboard);
        _openDataFolderItem = _trayMenu.AddCommand("", OnOpenDataFolder);
        _trayMenu.AddDivider();
        _exitItem = _trayMenu.AddCommand("", OnExitRequested);
        LocalizeTrayMenu();
        _notifyIcon.ContextMenuStrip = _trayMenu;
        Loc.Instance.LanguageChanged += OnLanguageChanged;

        // Suppress balloons for alerts that already existed when the app launched.
        _lastBalloonAlertId = _repo.GetRecentAlerts(1).FirstOrDefault()?.Id ?? 0;

        SafeUpdate();
        _timer.Start();

        StartupPromptsRunner();
    }

    /// <summary>Writes the tray menu's command names, reading direction and font in the current language.</summary>
    private void LocalizeTrayMenu()
    {
        if (_trayMenu is null)
            return;
        _trayMenu.RightToLeft = Loc.Instance.Language.IsRightToLeft
            ? System.Windows.Forms.RightToLeft.Yes
            : System.Windows.Forms.RightToLeft.No;
        _trayMenu.UseFontFor(Loc.Instance.Language);
        if (_openDashboardItem is not null)
            _openDashboardItem.Text = Loc.T("Tray_OpenDashboard");
        if (_openDataFolderItem is not null)
            _openDataFolderItem.Text = Loc.T("Tray_OpenDataFolder");
        if (_exitItem is not null)
            _exitItem.Text = Loc.T("Tray_Exit");
    }

    /// <summary>Rewrites the tray menu and tooltip when the user picks another language.</summary>
    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Dispatcher dispatcher = _timer.Dispatcher;
        if (!dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => OnLanguageChanged(sender, e));
            return;
        }
        if (_disposed)
            return;
        LocalizeTrayMenu();
        RefreshTooltip();
    }

    internal void OnOpenDashboard(object? sender, EventArgs e)
        => DashboardPresenter();

    internal void OnOpenDataFolder(object? sender, EventArgs e)
        => DataFolderPresenter();

    internal void OnExitRequested(object? sender, EventArgs e)
        => ExitRequester();

    internal void RunStartupPrompts()
    {
        PromptTbwOnlineSetupIfNeeded();
        if (MainWindow.ShouldPromptAppUpdateConsent(_userSettings.Current))
        {
            ShowDashboard();
            _window!.ShowAppUpdateConsent();
        }
        else
        {
            _ = MaybeRunAutomaticAppUpdateCheckAsync();
        }
    }

    internal bool PromptTbwOnlineSetupIfNeeded()
    {
        if (!MainWindow.ShouldPromptTbwOnlineSetup(_userSettings.Current, AiSecretsStore.Load()))
            return false;
        TbwSetupPresenter();
        return true;
    }

    internal async Task<AppUpdateCheckResult?> MaybeRunAutomaticAppUpdateCheckAsync()
    {
        UserSettings settings = _userSettings.Current;
        if (settings.AppUpdateCheckMode != AppUpdateCheckMode.Automatic
            || !AppUpdateChecker.ShouldAutoCheck(
                settings.LastAppUpdateCheckUtc,
                DateTimeOffset.UtcNow,
                AppUpdateChecker.DefaultAutoCheckInterval))
        {
            return null;
        }

        AppUpdateCheckResult? check;
        try
        {
            check = await AppUpdateCheck(MainWindow.CurrentAppVersion(), CancellationToken.None);
        }
        catch
        {
            check = null;
        }
        _userSettings.Update(value => value.LastAppUpdateCheckUtc = DateTimeOffset.UtcNow);

        if (check?.UpdateAvailable == true && check.Release is { } release
            && !string.Equals(
                release.Version.ToString(),
                _userSettings.Current.LastAppUpdateAlertedVersion,
                StringComparison.Ordinal))
        {
            AppUpdateAvailablePresenter(check, release);
        }
        return check;
    }

    private void SafeUpdate()
    {
        try { Update(); }
        catch { /* a transient DB lock should never crash the tray */ }
    }

    private void Update()
    {
        var disks = _repo.GetDisks();
        // Alerts raised within the trailing window. Dismissed records stay in history but no longer
        // keep the tray icon in a warning state.
        var recent = _repo.GetRecentAlerts(50, sinceUtc: DateTime.UtcNow - RecentAlertWindow);
        var visibleRecent = recent.Where(a => !a.Acknowledged).ToList();

        // Icon color follows the worst non-dismissed alert in the recent window, then returns to green.
        var severity = visibleRecent.Count == 0 ? AlertSeverity.Info : visibleRecent.Max(a => a.Severity);
        var color = severity switch
        {
            AlertSeverity.Critical => TrayIconFactory.Critical,
            AlertSeverity.Warning => TrayIconFactory.Warning,
            _ => TrayIconFactory.Ok,
        };
        if (_iconSeverity != severity)
            SetIcon(color, severity);

        // Tooltip: today's writes on the drive the user chose, else the SSD that holds Windows.
        var primary = DiskInfo.PickPrimary(disks, _userSettings.Current.VerifiedTrayDiskId(disks));
        if (primary is not null)
        {
            var midnightUtc = DateTime.Now.Date.ToUniversalTime();
            var todayWrite = _repo.GetDiskTotals(primary.DiskId, midnightUtc, DateTime.UtcNow).Write;
            var label = string.IsNullOrWhiteSpace(primary.Volumes) ? primary.DiskLabel : primary.Volumes.Trim();
            _tooltipDisk = (label, todayWrite);
            RefreshTooltip();
        }

        // Raise a desktop toast only for the FIRST alert of each episode. The collector re-raises
        // the same rule every cooldown while a condition stays tripped; toasting every repeat
        // floods Windows (which then throttles banners) and annoys the user. So we skip a fresh
        // alert when an earlier alert for the same rule already fired inside the recent window.
        // Each toast lands in the Windows notification center (stamped with its time) and stays
        // there until the user clears it, so it is shown exactly once per episode.
        var fresh = _repo.GetRecentAlerts(50)
            .Where(a => a.Id > _lastBalloonAlertId)
            .OrderBy(a => a.Id)
            .ToList();
        if (fresh.Count > 0)
        {
            _lastBalloonAlertId = fresh[^1].Id;
            if (_userSettings.Current.EnableNotifications)
            {
                // Earliest alert id per rule within the recent window = the "episode opener".
                var firstInWindowByRule = recent
                    .GroupBy(a => a.RuleKey)
                    .ToDictionary(g => g.Key, g => g.Min(a => a.Id));

                foreach (var a in fresh)
                {
                    if (firstInWindowByRule.TryGetValue(a.RuleKey, out var firstId) && firstId != a.Id)
                        continue; // a repeat while the episode is still inside the window - don't re-toast
                    _toastQueue.Enqueue(a);
                }

                DrainToastQueue();              // show the first one immediately
                if (_toastQueue.Count > 0)
                    _toastTimer.Start();        // space out the rest
            }
        }

        // Auto-suspend rules: stop (or ask to stop) runaway writers. These toasts are always
        // shown - they are protective prompts, not routine alerts - so they ignore the
        // notification toggle that governs the alert balloons above.
        try
        {
            // One tick is one instant, so resume deadlines and rule windows cannot disagree.
            var nowUtc = DateTime.UtcNow;

            // Hand back control first: a suspension whose interval elapsed must never outlive it.
            foreach (var expired in _autoSuspend.ResumeExpired(nowUtc))
                ShowResumedToast(expired);

            ShowSuspendEvents(_autoSuspend.Evaluate(nowUtc));
        }
        catch { /* never crash the tray on suspend evaluation */ }
    }

    /// <summary>
    /// Shows the toasts for one evaluation. Warnings about suspensions that could not be recorded go
    /// first and read nothing from the database, so a failing database cannot hide them; each other
    /// toast is isolated, so one that fails to read its write totals does not hide the rest.
    /// </summary>
    internal void ShowSuspendEvents(IReadOnlyList<SuspendEvent> events)
    {
        foreach (var ev in events)
        {
            if (ev.NotRecorded is not null)
                ShowSuspensionNotRecordedToast(ev.NotRecorded);
        }

        foreach (var ev in events)
        {
            if (ev.NotRecorded is not null)
                continue;
            try
            {
                if (ev.Outcome == SuspendOutcome.ConfirmNeeded)
                    ShowSuspendConfirmToast(ev.Rule, ev.WrittenBytes);
                else
                    ShowAutoSuspendedToast(ev.Rule, ev.WrittenBytes, ev.Result);
            }
            catch
            {
                // The next event's toast is still shown.
            }
        }
    }

    private void DrainToastQueue()
    {
        if (_toastQueue.Count == 0)
        {
            _toastTimer.Stop();
            return;
        }

        ShowAlertToast(_toastQueue.Dequeue());
    }

    /// <summary>
    /// Shows a modern Windows toast for an alert. Process alerts can be snoozed or suspended -
    /// each with its own duration picker - while other alerts are informational only.
    /// Falls back to a legacy balloon if toasts are unavailable.
    /// </summary>
    internal void ShowAlertToast(AlertRecord a)
    {
        var text = FormatAlertToastText(a, GetAlertWriteWindows(a));
        try
        {
            var builder = new ToastContentBuilder()
                .AddText(text.Title)
                .AddText(text.Body)
                .SetToastDuration(ToastDuration.Long);

            // Labelled duration picker shared by the snooze actions below.
            builder.AddComboBox("snoozeDuration", Loc.T("Toast_SnoozeFor"), SnoozeOptions.DefaultId, SnoozeOptions.Choices);

            // Windows puts all buttons in one row and cuts off long texts; it has room for three short ones.
            // So the title and the suspend picker name the process instead of the buttons, and an alert
            // with a snooze of its own offers "Snooze all alerts" in the notification's menu.
            bool hasOwnSnooze = false;
            const string procPrefix = "proc-1h:";
            if (a.RuleKey.StartsWith(procPrefix, StringComparison.Ordinal))
            {
                var process = a.RuleKey[procPrefix.Length..];
                hasOwnSnooze = true;

                // Suspending is the strongest action offered here, so it gets its own interval
                // picker; the app resumes the process automatically when that interval elapses.
                builder.AddComboBox(
                    "suspendDuration",
                    Loc.F("Toast_SuspendFor", process),
                    SuspendDurationOptions.DefaultIdFor(_userSettings.Current.DefaultSuspendMinutes),
                    SuspendDurationOptions.Choices);

                builder.AddButton(new ToastButton()
                    .SetContent(Loc.T("Toast_Suspend"))
                    .AddArgument("action", "suspend")
                    .AddArgument("process", process));

                builder.AddButton(new ToastButton()
                    .SetContent(Loc.T("Ui_Snooze"))
                    .AddArgument("action", "snooze")
                    .AddArgument("process", process));
            }

                    if (a.RuleKey.StartsWith("endurance-health:", StringComparison.Ordinal))
                    {
                    hasOwnSnooze = true;
                    builder.AddButton(new ToastButton()
                        .SetContent(Loc.T("Toast_SnoozeThisDisk"))
                        .AddArgument("action", "snooze-rule")
                        .AddArgument("rule", a.RuleKey));
                    }

            if (hasOwnSnooze)
            {
                // A menu item receives the duration chosen in the notification, just as a button does.
                ((ToastActionsCustom)builder.Content.Actions).ContextMenuItems.Add(new ToastContextMenuItem(
                    Loc.T("Toast_SnoozeAllAlerts"),
                    new ToastArguments { { "action", "snooze-all" } }.ToString()));
            }
            else
            {
                builder.AddButton(new ToastButton()
                    .SetContent(Loc.T("Toast_SnoozeAllAlerts"))
                    .AddArgument("action", "snooze-all"));
            }

            builder.AddButton(new ToastButton()
                .SetContent(Loc.T("Toast_Dismiss"))
                .AddArgument("action", "dismiss")
                .AddArgument("alertId", a.Id.ToString()));

            ToastPresenter(builder);
        }
        catch (Exception ex)
        {
            try
            {
                System.IO.File.AppendAllText(
                    System.IO.Path.Combine(Paths.BaseDirectory, "toast-error.log"),
                    $"{DateTime.Now:O}  {a.RuleKey}: {ex.GetType().Name}: {ex.Message}{Environment.NewLine}");
            }
            catch { /* ignore logging failures */ }

            var icon = a.Severity == AlertSeverity.Critical ? ToolTipIcon.Error : ToolTipIcon.Warning;
            if (!_notifyIcon.Visible) _notifyIcon.Visible = true;
            BalloonPresenter(8000, text.Title, text.Body, icon);
        }
    }

    internal readonly record struct WriteWindowStats(
        long FiveMinutes,
        long FifteenMinutes,
        long ThirtyMinutes,
        long TwentyFourHours);

    internal WriteWindowStats GetAlertWriteWindows(AlertRecord alert)
    {
        if (alert.RuleKey.StartsWith("proc-1h:", StringComparison.Ordinal))
        {
            string process = alert.RuleKey["proc-1h:".Length..];
            return GetWriteWindows(alert.TimestampUtc, (from, to) => _repo.GetProcessWrite(process, from, to));
        }

        if (alert.RuleKey == "procs-all-1h")
            return GetWriteWindows(alert.TimestampUtc, _repo.GetAllProcessesWrite);

        if (alert.RuleKey.StartsWith("ssd-1h:", StringComparison.Ordinal)
            || alert.RuleKey.StartsWith("ssd-24h:", StringComparison.Ordinal))
        {
            string diskId = alert.RuleKey[(alert.RuleKey.IndexOf(':') + 1)..];
            return GetWriteWindows(alert.TimestampUtc, (from, to) => _repo.GetDiskTotals(diskId, from, to).Write);
        }

        return default;
    }

    private WriteWindowStats GetProcessWriteWindows(string processName, DateTime nowUtc)
        => GetWriteWindows(nowUtc, (from, to) => _repo.GetProcessWrite(processName, from, to));

    internal static WriteWindowStats GetWriteWindows(
        DateTime nowUtc,
        Func<DateTime, DateTime, long> windowWrite)
    {
        var end = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, 0, DateTimeKind.Utc);
        return new WriteWindowStats(
            windowWrite(end.AddMinutes(-5), end),
            windowWrite(end.AddMinutes(-15), end),
            windowWrite(end.AddMinutes(-30), end),
            windowWrite(end.AddHours(-24), end));
    }

    internal static (string Title, string Body) FormatAlertToastText(AlertRecord alert, WriteWindowStats windows)
    {
        if (alert.RuleKey.StartsWith("proc-1h:", StringComparison.Ordinal))
        {
            string process = alert.RuleKey["proc-1h:".Length..];
            return (Loc.F("Toast_HighWritesTitle", process), FormatHourLimitBody(windows, alert.Threshold));
        }

        if (alert.RuleKey == "procs-all-1h")
            return (Loc.T("Toast_HighCombinedWritesTitle"), FormatHourLimitBody(windows, alert.Threshold));

        if (alert.RuleKey.StartsWith("ssd-wear:", StringComparison.Ordinal))
            return (alert.Title, Loc.F("Toast_SsdWearBody", alert.Value, alert.Threshold));

        if (alert.RuleKey.StartsWith("ssd-1h:", StringComparison.Ordinal))
            return (alert.Title, FormatHourLimitBody(windows, alert.Threshold));

        if (alert.RuleKey.StartsWith("ssd-24h:", StringComparison.Ordinal))
        {
            string written = FormatWriteWindows(windows);
            string limit = ByteFormat.Humanize(alert.Threshold);
            return (alert.Title, alert.Severity == AlertSeverity.Critical
                ? Loc.F("Toast_DayCriticalLimitBody", written, limit)
                : Loc.F("Toast_DayLimitBody", written, limit));
        }

        if (alert.RuleKey.StartsWith("tbw-life:", StringComparison.Ordinal))
            return (alert.Title, double.IsFinite(alert.Value) && alert.Value > 0
                ? Loc.F("Toast_ProjectedLifeBody", FormatToastYears(alert.Value))
                : Loc.T("Toast_ProjectedLifeUnknownBody"));

        if (alert.RuleKey.StartsWith("disk-controller:", StringComparison.Ordinal))
            return (alert.Title, alert.Value == 1
                ? Loc.F("Toast_ControllerErrorBody", alert.Value)
                : Loc.F("Toast_ControllerErrorsBody", alert.Value));

        return (alert.Title, alert.Message);
    }

    private static string FormatHourLimitBody(WriteWindowStats windows, double threshold)
        => Loc.F("Toast_HourLimitBody", FormatWriteWindows(windows), ByteFormat.Humanize(threshold));

    private static string FormatWriteWindows(WriteWindowStats windows)
        => Loc.F(
            "Toast_WriteWindows",
            ByteFormat.Humanize(windows.FiveMinutes),
            ByteFormat.Humanize(windows.FifteenMinutes),
            ByteFormat.Humanize(windows.ThirtyMinutes),
            ByteFormat.Humanize(windows.TwentyFourHours));

    internal static string FormatToastYears(double years)
    {
        if (!double.IsFinite(years) || years <= 0)
            return Loc.T("Toast_UnknownTime");
        if (years >= 1)
            return Loc.F("Toast_Years", years);
        int months = Math.Max(1, (int)Math.Round(years * 12));
        return months == 1 ? Loc.T("Toast_OneMonth") : Loc.F("Toast_Months", months);
    }

    /// <summary>Asks the user (via a toast with a Suspend button) to confirm suspending a heavy writer.</summary>
    internal void ShowSuspendConfirmToast(AutoSuspendRule rule, long written)
    {
        var text = FormatSuspendConfirmationText(rule, GetProcessWriteWindows(rule.ProcessName, DateTime.UtcNow));
        try
        {
            var suspendButton = new ToastButton()
                .SetContent(Loc.T("Toast_SuspendNow"))
                .AddArgument("action", "suspend")
                .AddArgument("process", rule.ProcessName)
                .AddArgument("source", SuspendOriginArguments.Rule);
            if (!string.IsNullOrWhiteSpace(rule.ExecutablePath))
                suspendButton.AddArgument("path", rule.ExecutablePath);

            var builder = new ToastContentBuilder()
                .AddText(text.Title)
                .AddText(text.Body)
                .SetToastDuration(ToastDuration.Long)
                .AddComboBox(
                    "suspendDuration",
                    Loc.F("Toast_SuspendFor", rule.ProcessName),
                    SuspendDurationOptions.DefaultIdFor(_userSettings.Current.DefaultSuspendMinutes),
                    SuspendDurationOptions.Choices)
                .AddButton(suspendButton)
                .AddButton(new ToastButton()
                    .SetContent(Loc.T("Toast_Ignore"))
                    .AddArgument("action", "suspend-ignore")
                    .AddArgument("process", rule.ProcessName));
            ToastPresenter(builder);
        }
        catch (Exception ex)
        {
            ToastErrorLogger($"suspend-confirm:{rule.ProcessName}", ex);
            if (!_notifyIcon.Visible) _notifyIcon.Visible = true;
            BalloonPresenter(8000, text.Title, text.Body, ToolTipIcon.Warning);
        }
    }

    internal static (string Title, string Body) FormatSuspendConfirmationText(
        AutoSuspendRule rule,
        WriteWindowStats windows)
        => (Loc.F("Toast_HighWritesTitle", rule.ProcessName),
            Loc.F("Toast_SuspendConfirmBody", FormatWriteWindows(windows), rule.ThresholdGbPerHour));

    /// <summary>Notifies the user that an auto-suspend rule fired, offering a Resume button on success.</summary>
    internal void ShowAutoSuspendedToast(AutoSuspendRule rule, long written, ProcessControl.Result result)
    {
        int minutes = _userSettings.Current.DefaultSuspendMinutes;
        var text = FormatAutoSuspendText(
            rule,
            GetProcessWriteWindows(rule.ProcessName, DateTime.UtcNow),
            result,
            minutes);
        try
        {
            var b = new ToastContentBuilder()
                .AddText(text.Title)
                .AddText(text.Body)
                .SetToastDuration(ToastDuration.Long);
            if (result.Affected > 0)
            {
                var resumeButton = new ToastButton()
                    .SetContent(Loc.T("Toast_Resume"))
                    .AddArgument("action", "resume")
                    .AddArgument("process", rule.ProcessName);
                if (!string.IsNullOrWhiteSpace(rule.ExecutablePath))
                    resumeButton.AddArgument("path", rule.ExecutablePath);
                b.AddButton(resumeButton);
            }
            ToastPresenter(b);
        }
        catch (Exception ex)
        {
            ToastErrorLogger($"auto-suspend:{rule.ProcessName}", ex);
            if (!_notifyIcon.Visible) _notifyIcon.Visible = true;
            BalloonPresenter(8000, text.Title, text.Body, ToolTipIcon.Warning);
        }
    }

    internal static (string Title, string Body) FormatAutoSuspendText(
        AutoSuspendRule rule,
        WriteWindowStats windows,
        ProcessControl.Result result,
        int minutes)
    {
        if (result.Affected > 0)
        {
            string written = FormatWriteWindows(windows);
            return (Loc.F("Toast_SuspendedTitle", rule.ProcessName),
                minutes > 0
                    ? Loc.F("Toast_AutoSuspendedTimedBody", written, rule.ThresholdGbPerHour, minutes)
                    : Loc.F("Toast_AutoSuspendedManualBody", written, rule.ThresholdGbPerHour));
        }

        return result.AccessDenied
            ? (Loc.F("Toast_CouldNotSuspendTitle", rule.ProcessName), Loc.T("Toast_AccessDeniedBody"))
            : (Loc.F("Toast_NotSuspendedTitle", rule.ProcessName), Loc.T("Toast_ProcessExitedBody"));
    }

    /// <summary>Tells the user a suspension interval elapsed and the process is running again.</summary>
    internal void ShowResumedToast(ExpiredSuspension expired)
    {
        var text = FormatResumeText(expired.ProcessName, expired.Result);
        try
        {
            var builder = new ToastContentBuilder()
                .AddText(text.Title)
                .AddText(text.Body);
            ToastPresenter(builder);
        }
        catch (Exception ex)
        {
            ToastErrorLogger($"auto-resume:{expired.ProcessName}", ex);
            if (!_notifyIcon.Visible) _notifyIcon.Visible = true;
            BalloonPresenter(8000, text.Title, text.Body, ToolTipIcon.Info);
        }
    }

    internal static (string Title, string Body) FormatResumeText(string processName, ProcessControl.Result result)
    {
        if (result.Unresolved.Count > 0)
        {
            return (Loc.F("Toast_StillSuspendedTitle", processName),
                result.Affected > 0
                    ? Loc.F("Toast_ResumePartialBody", result.Affected, result.Unresolved.Count)
                    : Loc.F("Toast_ResumeFailedBody", result.Unresolved.Count));
        }

        return result.Affected > 0
            ? (Loc.F("Toast_ResumedTitle", processName), Loc.T("Toast_ResumedBody"))
            : (Loc.F("Toast_NoLongerSuspendedTitle", processName), Loc.T("Toast_NoLongerSuspendedBody"));
    }

    /// <summary>Tells the user a suspension could not be recorded, and what became of the processes.</summary>
    internal void ShowSuspensionNotRecordedToast(SuspensionNotRecordedException notRecorded)
    {
        var text = FormatSuspensionNotRecordedText(notRecorded);
        try
        {
            ToastPresenter(new ToastContentBuilder()
                .AddText(text.Title)
                .AddText(text.Body)
                .SetToastDuration(ToastDuration.Long));
        }
        catch (Exception ex)
        {
            ToastErrorLogger($"suspend-not-recorded:{notRecorded.ProcessName}", ex);
            if (!_notifyIcon.Visible) _notifyIcon.Visible = true;
            BalloonPresenter(8000, text.Title, text.Body, ToolTipIcon.Warning);
        }
    }

    internal static (string Title, string Body) FormatSuspensionNotRecordedText(SuspensionNotRecordedException notRecorded)
    {
        string name = notRecorded.ProcessName;
        var stillSuspended = notRecorded.StillSuspended;
        if (stillSuspended.Count == 0)
            return (Loc.F("Toast_NotSuspendedTitle", name), Loc.T("Toast_NotRecordedReleasedBody"));

        string pids = string.Join(", ", stillSuspended.Select(identity => identity.ProcessId));
        return notRecorded.Recorded
            ? (Loc.F("Toast_StillSuspendedRecordedTitle", name), Loc.F("Toast_NotRecordedListedBody", pids))
            : (Loc.F("Toast_SuspendedWithoutRecordTitle", name), Loc.F("Toast_NotRecordedStrandedBody", pids));
    }

    private static void LogToastError(string context, Exception ex)
    {
        try
        {
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(Paths.BaseDirectory, "toast-error.log"),
                $"{DateTime.Now:O}  {context}: {ex.GetType().Name}: {ex.Message}{Environment.NewLine}");
        }
        catch { /* ignore logging failures */ }
    }

    private void SetIcon(Color color, AlertSeverity severity)
    {
        var newIcon = TrayIconFactory.Create(color);
        _notifyIcon.Icon = newIcon;
        _currentIcon?.Dispose();
        _currentIcon = newIcon;
        _iconSeverity = severity;
        _currentColor = color;
        // Keep the taskbar/window icon identical to the tray icon when the dashboard is open.
        if (_window is not null)
            _window.Icon = TrayIconFactory.CreateImageSource(color);
    }

    /// <summary>Shows today's writes on the tray drive, in the current language.</summary>
    private void RefreshTooltip()
    {
        if (_tooltipDisk is not { } disk)
            return;
        SetTooltip(TooltipText(disk.Label, disk.TodayWrite));
    }

    internal static string TooltipText(string diskLabel, long todayWrite)
    {
        string written = Loc.F("Tray_TooltipWrittenToday", diskLabel, ByteFormat.Humanize(todayWrite));
        if (Loc.Instance.Language.IsRightToLeft)
            written = DirectionMarks.Embed(written);
        return $"{ProductName}\n{written}";
    }

    private void SetTooltip(string text)
    {
        // NotifyIcon.Text is capped at 63 characters.
        if (text.Length > 63) text = text[..63];
        _notifyIcon.Text = text;
    }

    private void ShowDashboard()
    {
        if (_window is null)
        {
            _window = new MainWindow(_repo, _config, _userSettings);
            _window.AutomaticUpdateCheckRequested = () => _ = MaybeRunAutomaticAppUpdateCheckAsync();
        }
        _window.Icon = TrayIconFactory.CreateImageSource(_currentColor);
        _window.ShowAndActivate();
    }

    /// <summary>Opens the dashboard window programmatically (used for the --show launch arg).</summary>
    public void OpenDashboard() => ShowDashboard();

    private void OpenDataFolder()
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", Paths.BaseDirectory) { UseShellExecute = true }); }
        catch { /* ignore */ }
    }

    public void Dispose()
    {
        _disposed = true;
        Loc.Instance.LanguageChanged -= OnLanguageChanged;
        _timer.Stop();
        _toastTimer.Stop();
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip = null;
        _trayMenu?.Dispose();
        _trayMenu = null;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
        _window?.ForceClose();
    }
}
