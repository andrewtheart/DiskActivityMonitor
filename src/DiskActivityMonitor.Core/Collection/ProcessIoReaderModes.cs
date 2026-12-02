using System.Globalization;
using DiskActivityMonitor.Core.Localization;

namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// How the per-process I/O readers describe themselves. The collector stores the description in
/// the database as the current tracking mode, so it is kept in English, whatever the service
/// account's language; <see cref="Display"/> shows it in the reader's language.
/// </summary>
public static class ProcessIoReaderModes
{
    public const string Win32CountersKey = "Disk_Win32ProcessCountersDescription";
    public const string EtwKey = "Service_EtwDescription";

    private static readonly string[] Keys = [Win32CountersKey, EtwKey];

    /// <summary>The English description stored for <paramref name="key"/>.</summary>
    public static string Stored(string key) => CoreText.Resources.Get(key, CultureInfo.InvariantCulture);

    /// <summary>
    /// <paramref name="stored"/> in the current UI language when it is a known reader description,
    /// otherwise unchanged (for example a description written by another version).
    /// </summary>
    public static string Display(string stored)
    {
        foreach (string key in Keys)
        {
            if (string.Equals(stored, Stored(key), StringComparison.Ordinal))
                return CoreText.T(key);
        }
        return stored;
    }
}
