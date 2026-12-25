using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using FlowDirection = System.Windows.FlowDirection;
using DiskActivityMonitor.Core.Localization;

namespace DiskActivityMonitor.Tray.Localization;

/// <summary>
/// The dashboard's current language. XAML binds to its indexer through <see cref="LocExtension"/>,
/// so switching language updates every bound string at once; code that builds text itself listens
/// to <see cref="LanguageChanged"/> and rebuilds it.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static ResourceText Resources { get; } =
        new("DiskActivityMonitor.Tray.Localization.Strings", typeof(Loc).Assembly);

    /// <summary>The Windows display language this process started with, before any choice was applied.</summary>
    public static CultureInfo WindowsUiCulture { get; } = CultureInfo.CurrentUICulture;

    public static Loc Instance { get; } = new();

    /// <summary>The Simplified Chinese UI font that ships with Windows.</summary>
    internal const string ChineseFont = "Microsoft YaHei UI";

    private static readonly FontFamily TextFont = new("Segoe UI");
    private static readonly FontFamily TextFontWithChinese = new($"Segoe UI, {ChineseFont}");
    private static readonly FontFamily MonospaceFont = new("Cascadia Mono, Consolas, Courier New");
    private static readonly FontFamily MonospaceFontWithChinese = new($"Cascadia Mono, Consolas, Courier New, {ChineseFont}");

    private Loc()
    {
        Language = AppLanguages.Match(WindowsUiCulture) ?? AppLanguages.Default;
    }

    public AppLanguage Language { get; private set; }

    public CultureInfo Culture => Language.Culture;

    public FlowDirection FlowDirection => Language.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <summary>The font for text in the current language.</summary>
    public FontFamily FontFamily => NeedsChineseFont(Language) ? TextFontWithChinese : TextFont;

    /// <summary>The font for paths, code and other fixed-width text in the current language.</summary>
    public FontFamily MonospaceFontFamily => NeedsChineseFont(Language) ? MonospaceFontWithChinese : MonospaceFont;

    /// <summary><see cref="FontFamily"/> for controls that draw their own text.</summary>
    internal Typeface Typeface => new(FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    /// <summary>
    /// Whether <paramref name="language"/> has to name a font for its characters. Segoe UI has no Chinese
    /// ones, and Windows does not fill them in by the text's language: it takes what it can from a Japanese
    /// font and the rest from a Traditional Chinese one, so a Simplified Chinese sentence mixes both. Every
    /// other script the app uses comes from a single font without help.
    /// </summary>
    internal static bool NeedsChineseFont(AppLanguage language) => language.Code == "zh-Hans";

    /// <summary>The string for <paramref name="key"/> in the current language.</summary>
    public string this[string key] => Resources.Get(key, Culture);

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after the language changed and bound strings were refreshed.</summary>
    public event EventHandler? LanguageChanged;

    /// <summary>Switches the UI language; does nothing when <paramref name="language"/> is already current.</summary>
    public void Apply(AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        AppLanguages.ApplyToProcess(language);
        if (Equals(Language, language))
            return;

        Language = language;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(System.Windows.Data.Binding.IndexerName));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Culture)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FlowDirection)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FontFamily)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MonospaceFontFamily)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The string for <paramref name="key"/> in the current language.</summary>
    public static string T(string key) => Resources.Get(key, Instance.Culture);

    /// <summary>The string for <paramref name="key"/> in the current language, formatted with <paramref name="args"/>.</summary>
    public static string F(string key, params object?[] args) => Resources.Format(Instance.Culture, key, args);

    /// <inheritdoc cref="ResourceText.Value"/>
    public static string V(string value) => ResourceText.Value(Instance.Culture, value);
}
