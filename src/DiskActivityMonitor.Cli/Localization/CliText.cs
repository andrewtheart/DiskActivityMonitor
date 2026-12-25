using DiskActivityMonitor.Core.Localization;

namespace DiskActivityMonitor.Cli.Localization;

/// <summary>Strings printed by the dam command-line tool.</summary>
internal static class CliText
{
    public static ResourceText Resources { get; } =
        new("DiskActivityMonitor.Cli.Localization.CliStrings", typeof(CliText).Assembly);

    public static string T(string key) => Resources.Get(key);

    /// <summary>Consoles print text in the order it is stored, so the marks that arrange it would do nothing there.</summary>
    public static string F(string key, params object?[] args) => DirectionMarks.Remove(Resources.Format(key, args));
}
