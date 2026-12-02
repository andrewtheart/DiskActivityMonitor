using System.Globalization;

namespace DiskActivityMonitor.Core.Localization;

/// <summary>A language the app ships translations for.</summary>
/// <param name="Code">Neutral culture name used for satellite resources, for example "zh-Hans".</param>
/// <param name="NativeName">The language's name in its own script, as shown in the language picker.</param>
/// <param name="EnglishName">The language's English name.</param>
public sealed record AppLanguage(string Code, string NativeName, string EnglishName)
{
    public CultureInfo Culture => CultureInfo.GetCultureInfo(Code);

    public bool IsRightToLeft => Culture.TextInfo.IsRightToLeft;
}

/// <summary>
/// The languages the app is translated into (the ten most spoken languages by total speakers,
/// Ethnologue 2025) and how a saved preference or a Windows display language maps onto them.
/// </summary>
public static class AppLanguages
{
    public static IReadOnlyList<AppLanguage> Supported { get; } =
    [
        new("en", "English", "English"),
        new("zh-Hans", "中文（简体）", "Chinese (Simplified)"),
        new("hi", "हिन्दी", "Hindi"),
        new("es", "Español", "Spanish"),
        new("ar", "العربية", "Arabic"),
        new("fr", "Français", "French"),
        new("bn", "বাংলা", "Bengali"),
        new("pt", "Português", "Portuguese"),
        new("ru", "Русский", "Russian"),
        new("id", "Bahasa Indonesia", "Indonesian"),
    ];

    /// <summary>The language the source strings are written in, used when nothing else matches.</summary>
    public static AppLanguage Default => Supported[0];

    /// <summary>
    /// The supported language closest to <paramref name="culture"/>, walking up its parent chain
    /// (fr-CA to fr, zh-CN to zh-Hans), or null when none of its ancestors is supported.
    /// </summary>
    public static AppLanguage? Match(CultureInfo? culture)
    {
        for (var current = culture; current is not null && !string.IsNullOrEmpty(current.Name); current = current.Parent)
        {
            var match = Supported.FirstOrDefault(language =>
                string.Equals(language.Code, current.Name, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }
        return null;
    }

    /// <summary>The supported language a saved code names, or null when the code is empty or unknown.</summary>
    public static AppLanguage? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;
        try
        {
            return Match(CultureInfo.GetCultureInfo(code.Trim()));
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// The language to show: the saved <paramref name="preference"/> when it names a supported
    /// language, otherwise the one matching <paramref name="windowsUiCulture"/>, otherwise English.
    /// An empty preference means "follow Windows".
    /// </summary>
    public static AppLanguage Resolve(string? preference, CultureInfo windowsUiCulture)
        => Find(preference) ?? Match(windowsUiCulture) ?? Default;

    /// <summary>
    /// Makes <paramref name="language"/> the UI language of the calling thread and of threads that
    /// have not chosen their own. Number and date formats keep following the Windows region settings.
    /// </summary>
    public static void ApplyToProcess(AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        var culture = language.Culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}

/// <summary>
/// Switches the calling thread's UI culture until disposed, so text built inside the scope uses
/// one language (for example alerts written in <see cref="Configuration.AppConfig.AlertLanguage"/>).
/// </summary>
public readonly struct UiCultureScope : IDisposable
{
    private readonly CultureInfo? _previous;

    private UiCultureScope(CultureInfo previous)
    {
        _previous = previous;
    }

    /// <summary>Uses <paramref name="language"/> inside the scope; null leaves the culture unchanged.</summary>
    public static UiCultureScope Enter(AppLanguage? language)
    {
        var previous = CultureInfo.CurrentUICulture;
        if (language is not null)
            CultureInfo.CurrentUICulture = language.Culture;
        return new UiCultureScope(previous);
    }

    public void Dispose()
    {
        if (_previous is not null)
            CultureInfo.CurrentUICulture = _previous;
    }
}
