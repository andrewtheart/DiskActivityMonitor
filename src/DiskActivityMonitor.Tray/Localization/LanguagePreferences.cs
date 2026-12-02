using System.Globalization;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Localization;

namespace DiskActivityMonitor.Tray.Localization;

/// <summary>
/// The user's language choice: saved per user, applied to the dashboard, and handed to the collector
/// service (through the shared config) so the alerts it writes use the same language.
/// </summary>
internal sealed class LanguagePreferences
{
    private readonly UserSettingsStore _settings;
    private readonly ConfigStore? _config;
    private readonly CultureInfo _windowsUiCulture;

    public LanguagePreferences(UserSettingsStore settings, ConfigStore? config, CultureInfo? windowsUiCulture = null)
    {
        _settings = settings;
        _config = config;
        _windowsUiCulture = windowsUiCulture ?? Loc.WindowsUiCulture;
    }

    /// <summary>The saved language code, or null when the app follows the Windows display language.</summary>
    public string? Saved => AppLanguages.Find(_settings.Current.Language)?.Code;

    /// <summary>The language the Windows display language maps to, used when nothing is saved.</summary>
    public AppLanguage WindowsLanguage => AppLanguages.Match(_windowsUiCulture) ?? AppLanguages.Default;

    public AppLanguage Resolved => AppLanguages.Resolve(_settings.Current.Language, _windowsUiCulture);

    /// <summary>Shows the dashboard in the saved language and asks the collector to write alerts in it.</summary>
    public AppLanguage ApplySaved()
    {
        var language = Resolved;
        Loc.Instance.Apply(language);
        SyncAlertLanguage(language);
        return language;
    }

    /// <summary>Saves <paramref name="code"/> (null follows Windows) and switches to it.</summary>
    public AppLanguage Choose(string? code)
    {
        string? normalized = AppLanguages.Find(code)?.Code;
        _settings.Update(settings => settings.Language = normalized);
        return ApplySaved();
    }

    private void SyncAlertLanguage(AppLanguage language)
    {
        if (_config is null)
            return;
        try
        {
            if (string.Equals(_config.Current.AlertLanguage, language.Code, StringComparison.OrdinalIgnoreCase))
                return;
            _config.Update(config => config.AlertLanguage = language.Code);
        }
        catch
        {
            // The shared config may not be writable for this account; alerts then keep their language.
        }
    }
}
