using System.IO;
using System.Windows;
using DiskActivityMonitor.Core.Localization;
using DiskActivityMonitor.Tray.Localization;

namespace DiskActivityMonitor.Tray;

public partial class MainWindow
{
    private sealed record LanguageChoice(string? Code, string Display);

    private LanguagePreferences? _languagePreferences;
    private bool _loadingLanguageChoices;

    private void InitializeLanguagePicker()
    {
        _languagePreferences = new LanguagePreferences(_userSettings, _config);
        LoadLanguageChoices();
        Loc.Instance.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.Instance.LanguageChanged -= OnLanguageChanged;
    }

    private void LoadLanguageChoices()
    {
        if (_languagePreferences is null)
            return;
        _loadingLanguageChoices = true;
        try
        {
            var choices = new List<LanguageChoice>
            {
                new(null, Loc.F("Language_FollowWindows", LanguageDisplay(_languagePreferences.WindowsLanguage))),
            };
            choices.AddRange(AppLanguages.Supported.Select(language => new LanguageChoice(language.Code, LanguageDisplay(language))));
            LanguageSelector.ItemsSource = choices;
            string? saved = _languagePreferences.Saved;
            LanguageSelector.SelectedItem = choices.First(choice => choice.Code == saved);
        }
        finally
        {
            _loadingLanguageChoices = false;
        }
    }

    /// <summary>A language's own name, followed by its English name so anyone can find their way back.</summary>
    internal static string LanguageDisplay(AppLanguage language)
        => language.Code == AppLanguages.Default.Code
            ? language.NativeName
            : $"{language.NativeName} - {language.EnglishName}";

    private void LanguageSelector_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_loadingLanguageChoices || _languagePreferences is null)
            return;
        if (LanguageSelector.SelectedItem is LanguageChoice choice)
            _languagePreferences.Choose(choice.Code);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnLanguageChanged(sender, e));
            return;
        }
        LoadLanguageChoices();
        RefreshLocalizedCodeText();
        RefreshAll();
        ReloadHelpForLanguage();
    }

    /// <summary>
    /// The compiled help and its Markdown fallback for <paramref name="language"/>, or the English
    /// HELP.html and HELP.md when that language has no translated help.
    /// </summary>
    internal static (string Html, string Markdown) HelpDocumentPaths(string baseDirectory, AppLanguage language)
    {
        string localizedHtml = Path.Combine(baseDirectory, "help", $"HELP.{language.Code}.html");
        if (language.Code != AppLanguages.Default.Code && File.Exists(localizedHtml))
            return (localizedHtml, Path.Combine(baseDirectory, "help", $"HELP.{language.Code}.md"));
        return (Path.Combine(baseDirectory, "HELP.html"), Path.Combine(baseDirectory, "HELP.md"));
    }

    private void ReloadHelpForLanguage()
    {
        if (!_helpInitialized)
            return;
        if (HelpWebView.CoreWebView2 is null)
        {
            // Help showed its fallback text; build it again in the new language next time it opens.
            _helpInitialized = false;
            if (HelpOverlay.Visibility == Visibility.Visible)
                Help_Click(this, new RoutedEventArgs());
            return;
        }

        var (html, markdown) = HelpDocumentPaths(AppContext.BaseDirectory, Loc.Instance.Language);
        if (!File.Exists(html))
        {
            ShowHelpFallback(Loc.T("Help_HtmlMissing"), markdown);
            return;
        }
        _helpDocumentUri = new Uri(html);
        HelpWebView.Source = _helpDocumentUri;
    }
}
