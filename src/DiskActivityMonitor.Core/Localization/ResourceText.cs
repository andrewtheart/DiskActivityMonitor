using System.Globalization;
using System.Reflection;
using System.Resources;

namespace DiskActivityMonitor.Core.Localization;

/// <summary>
/// Looks strings up in one .resx resource family for the current UI culture, falling back to the
/// English source text, and formats them with the current (regional) culture.
/// </summary>
public sealed class ResourceText
{
    private readonly ResourceManager _manager;

    public ResourceText(string baseName, Assembly assembly)
    {
        _manager = new ResourceManager(baseName, assembly);
    }

    public ResourceManager Manager => _manager;

    /// <summary>The string for <paramref name="key"/> in the current UI culture, or the key itself when it is missing.</summary>
    public string Get(string key) => Get(key, CultureInfo.CurrentUICulture);

    public string Get(string key, CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _manager.GetString(key, uiCulture) ?? key;
    }

    /// <summary>
    /// Formats the string for <paramref name="key"/> with <paramref name="args"/>. A translation whose
    /// placeholders do not fit the arguments falls back to the English text instead of throwing.
    /// </summary>
    public string Format(string key, params object?[] args) => Format(CultureInfo.CurrentUICulture, key, args);

    public string Format(CultureInfo uiCulture, string key, params object?[] args)
    {
        string format = Get(key, uiCulture);
        string text;
        try
        {
            text = uiCulture.TextInfo.IsRightToLeft
                ? DirectionMarks.Enclose(string.Format(DirectionMarks.ValueFormat.Instance, format, args))
                : string.Format(CultureInfo.CurrentCulture, format, args);
        }
        catch (FormatException)
        {
            text = string.Format(CultureInfo.CurrentCulture, Get(key, CultureInfo.InvariantCulture), args);
        }
        return DirectionMarks.RemoveLetterMarks(text);
    }

    /// <summary>A value that is shown alone or joined to other text without a format string.</summary>
    public static string Value(CultureInfo uiCulture, string value)
    {
        value = DirectionMarks.RemoveLetterMarks(value);
        return uiCulture.TextInfo.IsRightToLeft ? DirectionMarks.Isolate(value) : value;
    }
}

/// <summary>Strings produced by the shared library: alert text, health-scan reports and status messages.</summary>
public static class CoreText
{
    public static ResourceText Resources { get; } =
        new("DiskActivityMonitor.Core.Localization.CoreStrings", typeof(CoreText).Assembly);

    public static string T(string key) => Resources.Get(key);

    public static string F(string key, params object?[] args) => Resources.Format(key, args);

    /// <inheritdoc cref="ResourceText.Value"/>
    public static string V(string value) => ResourceText.Value(CultureInfo.CurrentUICulture, value);
}
