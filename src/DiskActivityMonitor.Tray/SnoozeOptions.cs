namespace DiskActivityMonitor.Tray;

/// <summary>
/// The snooze durations offered in the alert toast. "24 hours" and "1 day" are the same span,
/// so they are represented once as "1 day".
/// </summary>
internal static class SnoozeOptions
{
    public const string DefaultId = "1h";

    /// <summary>
    /// (choiceId, label) pairs for the toast selection box, labelled in the current language each
    /// time they are read. Windows toast combo boxes are limited to 5 items.
    /// </summary>
    public static (string Id, string Label)[] Choices =>
    [
        ("5m", Loc.T("Suspend_Duration5Minutes")),
        ("30m", Loc.T("Suspend_Duration30Minutes")),
        ("1h", Loc.T("Suspend_Duration1Hour")),
        ("1d", Loc.T("Suspend_Duration1Day")),
        ("1w", Loc.T("Suspend_Duration1Week")),
    ];

    public static TimeSpan ToTimeSpan(string id) => id switch
    {
        "5m" => TimeSpan.FromMinutes(5),
        "30m" => TimeSpan.FromMinutes(30),
        "1h" => TimeSpan.FromHours(1),
        "1d" => TimeSpan.FromDays(1),
        "1w" => TimeSpan.FromDays(7),
        "1mo" => TimeSpan.FromDays(30),
        _ => TimeSpan.FromHours(1),
    };
}
