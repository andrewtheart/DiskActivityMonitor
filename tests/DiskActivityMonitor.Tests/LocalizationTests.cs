using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Localization;
using DiskActivityMonitor.Tray;
using DiskActivityMonitor.Tray.Controls;
using DiskActivityMonitor.Tray.Localization;

namespace DiskActivityMonitor.Tests;

public sealed class LocalizationTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    /// <summary>Each neutral resource file and the source folder whose code looks strings up in it.</summary>
    public static TheoryData<string, string, string> ResourceFamilies => new()
    {
        { @"src\DiskActivityMonitor.Tray\Localization\Strings.resx", @"src\DiskActivityMonitor.Tray", @"(?:\bLoc\.[TF]\(\s*""(?<key>[^""]+)""|\{l:Loc\s+(?<key>[A-Za-z0-9_]+)\})" },
        { @"src\DiskActivityMonitor.Core\Localization\CoreStrings.resx", @"src", @"\bCoreText\.[TF]\(\s*""(?<key>[^""]+)""" },
        { @"src\DiskActivityMonitor.Cli\Localization\CliStrings.resx", @"src\DiskActivityMonitor.Cli", @"\bCliText\.[TF]\(\s*""(?<key>[^""]+)""" },
    };

    [Theory]
    [MemberData(nameof(ResourceFamilies))]
    public void EveryKeyUsedInSourceExistsInTheEnglishResources(string resx, string sourceFolder, string pattern)
    {
        var keys = ReadResx(Path.Combine(RepoRoot, resx)).Keys.ToHashSet(StringComparer.Ordinal);
        var missing = new List<string>();
        foreach (string file in SourceFiles(Path.Combine(RepoRoot, sourceFolder)))
        {
            // Comments may show the syntax with placeholder keys; only code and markup must resolve.
            string text = string.Join("\n", File.ReadLines(file).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            foreach (Match match in Regex.Matches(text, pattern))
            {
                string key = match.Groups["key"].Value;
                if (!keys.Contains(key))
                    missing.Add($"{Path.GetRelativePath(RepoRoot, file)}: {key}");
            }
        }
        Assert.True(missing.Count == 0, "Keys missing from " + resx + ":\n" + string.Join("\n", missing.Distinct()));
    }

    [Theory]
    [MemberData(nameof(ResourceFamilies))]
    public void TranslationsHaveExactlyTheEnglishKeysAndPlaceholders(string resx, string sourceFolder, string pattern)
    {
        _ = sourceFolder;
        _ = pattern;
        string neutralPath = Path.Combine(RepoRoot, resx);
        var neutral = ReadResx(neutralPath);
        string stem = Path.GetFileNameWithoutExtension(neutralPath);
        var problems = new List<string>();
        foreach (string translatedPath in Directory.GetFiles(Path.GetDirectoryName(neutralPath)!, stem + ".*.resx"))
        {
            string culture = Path.GetFileNameWithoutExtension(translatedPath)[(stem.Length + 1)..];
            var translated = ReadResx(translatedPath);
            foreach (string key in neutral.Keys.Except(translated.Keys))
                problems.Add($"{culture}: missing {key}");
            foreach (string key in translated.Keys.Except(neutral.Keys))
                problems.Add($"{culture}: extra {key}");
            foreach (var (key, english) in neutral)
            {
                if (!translated.TryGetValue(key, out string? value))
                    continue;
                if (string.IsNullOrWhiteSpace(value) && !string.IsNullOrWhiteSpace(english))
                    problems.Add($"{culture}: empty {key}");
                if (!Placeholders(english).SetEquals(Placeholders(value)))
                    problems.Add($"{culture}: {key} placeholders {{{string.Join(",", Placeholders(value))}}} differ from English {{{string.Join(",", Placeholders(english))}}}");
                if (!IsValidFormat(value, Placeholders(english).Count))
                    problems.Add($"{culture}: {key} is not a valid format string");
            }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Theory]
    [MemberData(nameof(ResourceFamilies))]
    public void EnglishFormatStringsAreValid(string resx, string sourceFolder, string pattern)
    {
        _ = sourceFolder;
        _ = pattern;
        var invalid = ReadResx(Path.Combine(RepoRoot, resx))
            .Where(pair => !IsValidFormat(pair.Value, Placeholders(pair.Value).Count))
            .Select(pair => pair.Key)
            .ToList();
        Assert.True(invalid.Count == 0, "Invalid format strings: " + string.Join(", ", invalid));
    }

    [Theory]
    [InlineData("fr-CA", "fr")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh-Hans-SG", "zh-Hans")]
    [InlineData("pt-PT", "pt")]
    [InlineData("pt-BR", "pt")]
    [InlineData("en-GB", "en")]
    [InlineData("ar-EG", "ar")]
    [InlineData("bn-IN", "bn")]
    [InlineData("hi-IN", "hi")]
    [InlineData("id-ID", "id")]
    [InlineData("ru-RU", "ru")]
    [InlineData("es-419", "es")]
    public void Match_WalksUpToTheSupportedParentLanguage(string culture, string expected)
        => Assert.Equal(expected, AppLanguages.Match(CultureInfo.GetCultureInfo(culture))?.Code);

    [Theory]
    [InlineData("de-DE")]
    [InlineData("zh-TW")]
    [InlineData("ja")]
    public void Match_ReturnsNullForUnsupportedLanguages(string culture)
        => Assert.Null(AppLanguages.Match(CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void Resolve_PrefersTheSavedChoiceThenWindowsThenEnglish()
    {
        var french = CultureInfo.GetCultureInfo("fr-FR");
        Assert.Equal("ru", AppLanguages.Resolve("ru", french).Code);
        Assert.Equal("fr", AppLanguages.Resolve(null, french).Code);
        Assert.Equal("fr", AppLanguages.Resolve("", french).Code);
        Assert.Equal("fr", AppLanguages.Resolve("not-a-culture-xx", french).Code);
        Assert.Equal("fr", AppLanguages.Resolve("de", french).Code);
        Assert.Equal("en", AppLanguages.Resolve(null, CultureInfo.GetCultureInfo("de-DE")).Code);
    }

    [Fact]
    public void ArabicIsTheOnlyRightToLeftLanguage()
        => Assert.Equal(["ar"], AppLanguages.Supported.Where(language => language.IsRightToLeft).Select(language => language.Code));

    [Fact]
    public void UiCultureScope_RestoresThePreviousCulture()
    {
        var before = CultureInfo.CurrentUICulture;
        using (UiCultureScope.Enter(AppLanguages.Find("ru")))
            Assert.Equal("ru", CultureInfo.CurrentUICulture.Name);
        Assert.Equal(before, CultureInfo.CurrentUICulture);

        using (UiCultureScope.Enter(null))
            Assert.Equal(before, CultureInfo.CurrentUICulture);
        Assert.Equal(before, CultureInfo.CurrentUICulture);
    }

    [Fact]
    public void SettingsKeepOnlySupportedLanguageCodes()
    {
        string settingsPath = Path.Combine(Path.GetTempPath(), $"dam_lang_{Guid.NewGuid():N}.json");
        string configPath = Path.Combine(Path.GetTempPath(), $"dam_lang_{Guid.NewGuid():N}.config.json");
        try
        {
            var settings = new UserSettingsStore(settingsPath);
            settings.Update(s => s.Language = "pt-BR");
            Assert.Equal("pt", new UserSettingsStore(settingsPath).Current.Language);
            settings.Update(s => s.Language = "klingon");
            Assert.Null(new UserSettingsStore(settingsPath).Current.Language);

            using var config = new ConfigStore(configPath);
            config.Update(c => c.AlertLanguage = "ZH-hans");
            Assert.Equal("zh-Hans", config.Current.AlertLanguage);
            config.Update(c => c.AlertLanguage = "de");
            Assert.Null(config.Current.AlertLanguage);
        }
        finally
        {
            foreach (string path in new[] { settingsPath, settingsPath + ".tmp", configPath, configPath + ".tmp" })
                try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void HelpGuides_ShowNoPandocSyntaxAsPlainText()
    {
        foreach (AppLanguage language in AppLanguages.Supported)
        {
            string guide = File.ReadAllText(MainWindow.HelpDocumentPaths(AppContext.BaseDirectory, language).Markdown);
            foreach (string lineEnding in new[] { "\n", "\r\n" })
            {
                string text = MainWindow.MarkdownToPlainText(guide.ReplaceLineEndings(lineEnding));
                Assert.DoesNotContain("pagetitle", text);
                Assert.DoesNotContain("{#", text);
            }
        }
    }

    [Fact]
    public void HelpDocumentPaths_UsesTranslatedHelpOnlyWhenItExists()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"dam_help_{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "help"));
        try
        {
            File.WriteAllText(Path.Combine(folder, "help", "HELP.fr.html"), "<html></html>");
            var french = MainWindow.HelpDocumentPaths(folder, AppLanguages.Find("fr")!);
            Assert.Equal(Path.Combine(folder, "help", "HELP.fr.html"), french.Html);
            Assert.Equal(Path.Combine(folder, "help", "HELP.fr.md"), french.Markdown);

            var russian = MainWindow.HelpDocumentPaths(folder, AppLanguages.Find("ru")!);
            Assert.Equal(Path.Combine(folder, "HELP.html"), russian.Html);
            Assert.Equal(Path.Combine(folder, "HELP.md"), russian.Markdown);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void LanguageDisplay_ShowsTheNativeNameAndTheEnglishName()
    {
        Assert.Equal("English", MainWindow.LanguageDisplay(AppLanguages.Default));
        Assert.Equal("Français - French", MainWindow.LanguageDisplay(AppLanguages.Find("fr")!));
    }

    [Theory]
    [InlineData("Disk", 4)]
    [InlineData("磁盘", 4)]
    [InlineData("写入：", 6)]
    [InlineData("e\u0301", 1)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void CliTextWidth_CountsConsoleColumns(string? text, int expected)
        => Assert.Equal(expected, DiskActivityMonitor.Cli.TextWidth.Of(text));

    [Fact]
    public void CliTextWidth_PadsWideTextToTheSameColumnAsAsciiText()
    {
        Assert.Equal("磁盘  |", DiskActivityMonitor.Cli.TextWidth.PadRight("磁盘", 6) + "|");
        Assert.Equal("Disk  |", DiskActivityMonitor.Cli.TextWidth.PadRight("Disk", 6) + "|");
        Assert.Equal("  磁盘", DiskActivityMonitor.Cli.TextWidth.PadLeft("磁盘", 6));
        Assert.Equal("磁盘磁盘", DiskActivityMonitor.Cli.TextWidth.PadRight("磁盘磁盘", 6));
    }

    [Fact]
    public void ProcessIoReaderModes_StoreEnglishAndDisplayInTheReadersLanguage()
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr");
            string stored = DiskActivityMonitor.Core.Collection.ProcessIoReaderModes.Stored(
                DiskActivityMonitor.Core.Collection.ProcessIoReaderModes.Win32CountersKey);
            Assert.Equal(stored, new DiskActivityMonitor.Core.Collection.ProcessIoReader().Description);
            Assert.StartsWith("Win32 process I/O counters", stored);

            string shown = DiskActivityMonitor.Core.Collection.ProcessIoReaderModes.Display(stored);
            Assert.NotEqual(stored, shown);
            Assert.Equal(CoreText.T(DiskActivityMonitor.Core.Collection.ProcessIoReaderModes.Win32CountersKey), shown);
            Assert.StartsWith("ETW", DiskActivityMonitor.Core.Collection.ProcessIoReaderModes.Stored(
                DiskActivityMonitor.Core.Collection.ProcessIoReaderModes.EtwKey));
            Assert.Equal("something older", DiskActivityMonitor.Core.Collection.ProcessIoReaderModes.Display("something older"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    [Fact]
    public void CliFieldLabels_KeepTheEnglishColumnWidth()
        => Assert.Equal(17, DiskActivityMonitor.Cli.CliRunner.FieldLabelWidth());

    internal static Dictionary<string, string> ReadResx(string path)
        => XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(
                data => (string)data.Attribute("name")!,
                data => (string?)data.Element("value") ?? "",
                StringComparer.Ordinal);

    private static HashSet<int> Placeholders(string value)
        => Regex.Matches(value.Replace("{{", "").Replace("}}", ""), @"\{(\d+)(?:[,:][^}]*)?\}")
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToHashSet();

    private static bool IsValidFormat(string value, int argumentCount)
    {
        try
        {
            _ = string.Format(CultureInfo.InvariantCulture, value, Enumerable.Range(0, Math.Max(argumentCount, 10)).Select(i => (object)i).ToArray());
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static IEnumerable<string> SourceFiles(string folder)
        => Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));

    internal static string FindRepoRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DiskActivityMonitor.slnx")))
                return directory.FullName;
        }
        throw new InvalidOperationException("Repository root not found above " + AppContext.BaseDirectory);
    }
}

[Collection(UiLanguageCollection.Name)]
public sealed class LanguageSwitchingTests
{
    [Fact]
    public void Choose_SavesAppliesAndHandsTheLanguageToTheCollector()
    {
        string settingsPath = Path.Combine(Path.GetTempPath(), $"dam_choose_{Guid.NewGuid():N}.json");
        string configPath = Path.Combine(Path.GetTempPath(), $"dam_choose_{Guid.NewGuid():N}.config.json");
        var changes = 0;
        EventHandler onChanged = (_, _) => changes++;
        Loc.Instance.LanguageChanged += onChanged;
        try
        {
            var settings = new UserSettingsStore(settingsPath);
            using var config = new ConfigStore(configPath);
            var preferences = new LanguagePreferences(settings, config, CultureInfo.GetCultureInfo("es-MX"));

            Assert.Null(preferences.Saved);
            Assert.Equal("es", preferences.ApplySaved().Code);
            Assert.Equal("es", Loc.Instance.Language.Code);
            Assert.Equal("es", config.Current.AlertLanguage);

            Assert.Equal("ar", preferences.Choose("ar-SA").Code);
            Assert.Equal("ar", settings.Current.Language);
            Assert.Equal("ar", config.Current.AlertLanguage);
            Assert.Equal(System.Windows.FlowDirection.RightToLeft, Loc.Instance.FlowDirection);
            Assert.Equal("ar", CultureInfo.CurrentUICulture.Name);

            Assert.Equal("es", preferences.Choose(null).Code);
            Assert.Null(settings.Current.Language);
            Assert.Equal(System.Windows.FlowDirection.LeftToRight, Loc.Instance.FlowDirection);
            Assert.Equal(3, changes);
        }
        finally
        {
            Loc.Instance.LanguageChanged -= onChanged;
            Loc.Instance.Apply(AppLanguages.Default);
            foreach (string path in new[] { settingsPath, settingsPath + ".tmp", configPath, configPath + ".tmp" })
                try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void Loc_RaisesIndexerChangesSoBoundTextRefreshes()
    {
        var changed = new List<string?>();
        System.ComponentModel.PropertyChangedEventHandler handler = (_, e) => changed.Add(e.PropertyName);
        Loc.Instance.PropertyChanged += handler;
        try
        {
            Loc.Instance.Apply(AppLanguages.Find("fr")!);
            Loc.Instance.Apply(AppLanguages.Find("fr")!);
            Assert.Contains(System.Windows.Data.Binding.IndexerName, changed);
            Assert.Single(changed, name => name == System.Windows.Data.Binding.IndexerName);
        }
        finally
        {
            Loc.Instance.PropertyChanged -= handler;
            Loc.Instance.Apply(AppLanguages.Default);
        }
    }

    [Fact]
    public void Fonts_NameAChineseOneOnlyForSimplifiedChinese()
    {
        try
        {
            foreach (AppLanguage language in AppLanguages.Supported)
            {
                Loc.Instance.Apply(language);
                string chinese = language.Code == "zh-Hans" ? ", Microsoft YaHei UI" : "";
                Assert.Equal("Segoe UI" + chinese, Loc.Instance.FontFamily.Source);
                Assert.Equal("Cascadia Mono, Consolas, Courier New" + chinese, Loc.Instance.MonospaceFontFamily.Source);
                Assert.Same(Loc.Instance.FontFamily, Loc.Instance.Typeface.FontFamily);
            }
        }
        finally { Loc.Instance.Apply(AppLanguages.Default); }
    }

    [Fact]
    public void Fonts_FollowALiveLanguageSwitch()
        => WithWindow(window =>
        {
            var plainText = new System.Windows.Controls.TextBlock();
            ((System.Windows.Controls.Panel)window.DashboardPanel).Children.Add(plainText);
            System.Windows.Media.FontFamily[] Fonts() => [window.FontFamily, plainText.FontFamily, window.FileDeletePath.FontFamily];
            Assert.All(Fonts(), font => Assert.DoesNotContain("YaHei", font.Source));

            Loc.Instance.Apply(AppLanguages.Find("zh-Hans")!);
            Assert.All(Fonts(), font => Assert.EndsWith(", Microsoft YaHei UI", font.Source));

            Loc.Instance.Apply(AppLanguages.Find("ru")!);
            Assert.All(Fonts(), font => Assert.DoesNotContain("YaHei", font.Source));
        });

    [Fact]
    public void LanguagePicker_AlwaysListsChineseInAChineseFont()
        => WithWindow(window =>
        {
            var name = Assert.IsType<System.Windows.Controls.TextBlock>(window.LanguageSelector.ItemTemplate.LoadContent());
            name.DataContext = window.LanguageSelector.Items.Cast<object>().Single(item => item.ToString()!.Contains("zh-Hans"));
            name.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Loaded); // Let the bindings run.
            Assert.Equal(MainWindow.LanguageDisplay(AppLanguages.Find("zh-Hans")!), name.Text);
            Assert.EndsWith(", Microsoft YaHei UI", name.FontFamily.Source);
        });

    [Fact]
    public void TrayMenu_UsesAChineseFontOnlyForSimplifiedChinese()
    {
        using var menu = new DarkTrayContextMenu();
        using System.Drawing.Font shell = System.Drawing.SystemFonts.MenuFont!;
        Assert.Equal(shell.Name, menu.Font.Name);

        menu.UseFontFor(AppLanguages.Find("zh-Hans")!);
        // A menu font other than Segoe UI was chosen by a Chinese Windows or by the user, and stays.
        Assert.Equal(shell.Name == "Segoe UI" ? "Microsoft YaHei UI" : shell.Name, menu.Font.Name);
        Assert.Equal(shell.SizeInPoints, menu.Font.SizeInPoints);

        menu.UseFontFor(AppLanguages.Find("ru")!);
        Assert.Equal(shell.Name, menu.Font.Name);
    }

    [Fact]
    public void TrayTooltip_IsEmbeddedRightToLeftOnlyInArabic()
    {
        try
        {
            foreach (AppLanguage language in AppLanguages.Supported)
            {
                Loc.Instance.Apply(language);
                string text = TrayController.TooltipText("C: D: E:", 123_450_000_000);
                string written = text.Split('\n')[1];
                Assert.Equal(language.IsRightToLeft, written.StartsWith('\u202B') && written.EndsWith('\u202C'));
                Assert.True(text.Length <= 63, $"{language.Code}: Windows cuts {text.Length} characters");
            }
        }
        finally { Loc.Instance.Apply(AppLanguages.Default); }
    }

    [Fact]
    public void ChartText_FollowsTheReadingDirection()
        => WithWindow(_ =>
        {
            foreach (string language in new[] { "en", "ar" })
            {
                Loc.Instance.Apply(AppLanguages.Find(language)!);
                int level = language == "ar" ? 1 : 0;
                System.Windows.FrameworkElement[] emptyCharts = [new BarChart(), new PieChart(), new LiveDiskChart(), new TotalWrittenChart()];
                foreach (var chart in emptyCharts)
                    Assert.All(GlyphRuns(chart), run => Assert.Equal(level, run.BidiLevel)); // The full stop too.

                var tooltip = ChartHoverTooltip.BuildContent("7-Zip\n4.4 GB");
                var lines = ((System.Windows.Controls.StackPanel)tooltip.Child).Children.Cast<System.Windows.Controls.TextBlock>().ToList();
                Assert.Equal(System.Windows.FlowDirection.LeftToRight, lines[0].FlowDirection);
                Assert.Equal(Loc.Instance.FlowDirection, lines[1].FlowDirection);
            }

            // A chart and its legend stay left to right: the share comes after the Arabic label, not inside it.
            var pie = new PieChart();
            pie.SetData([new PieSlice(Loc.T("Files_OtherProcesses"), 3), new PieSlice("7-Zip", 1)], value => $"{value} GB");
            var legend = GlyphRuns(pie).Where(run => run.Characters.Any(char.IsDigit)).ToList();
            Assert.NotEmpty(legend);
            Assert.All(legend, run => Assert.Equal(0, run.BidiLevel));
        });

    /// <summary>WPF draws the mark in such a percent sign as a box, and leaves out a digit of the size after it.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("ar")]
    public void Percentages_HaveNoLetterMarkInArabicRegionalFormats(string language)
        => WithWindow(_ =>
        {
            var egypt = (CultureInfo)CultureInfo.GetCultureInfo("ar-EG").Clone();
            egypt.NumberFormat.PercentSymbol = "\u066A\u061C";
            CultureInfo.CurrentCulture = egypt;
            Loc.Instance.Apply(AppLanguages.Find(language)!);

            string sentence = Loc.F("Files_ProcessShare", "System", 0.36);
            Assert.Contains('\u066A', sentence);
            Assert.DoesNotContain('\u061C', sentence);

            var pie = new PieChart();
            pie.SetData([new PieSlice("System", 14.26), new PieSlice("chrome", 25)], value => $"{value} GB");
            Assert.All(GlyphRuns(pie), run => Assert.DoesNotContain('\u061C', run.Characters));
            Assert.DoesNotContain('\u061C', pie.HitTextAt(new System.Windows.Point(113, 30))!);
        });

    [Fact]
    public void EnglishContent_StaysLeftToRightInAnArabicWindow()
        => WithWindow(window =>
        {
            Loc.Instance.Apply(AppLanguages.Find("ar")!);
            Assert.Equal(System.Windows.FlowDirection.RightToLeft, window.HelpFallbackText.FlowDirection);
            System.Windows.FrameworkElement[] english =
            [
                window.HandleTraceOutput, window.FileTailOutput, window.TbwRawSearchText, window.TbwRawModelText,
                window.AppUpdateNotes, window.TxtBinaryExtensions, window.TxtGoogleKey, window.TxtGoogleCx,
                window.TxtSerperKey, window.TbwSetupSerperKey, window.TbwSetupSerperKeyReveal,
            ];
            Assert.All(english, element => Assert.Equal(System.Windows.FlowDirection.LeftToRight, element.FlowDirection));
        });

    private static List<System.Windows.Media.GlyphRun> GlyphRuns(System.Windows.FrameworkElement chart)
    {
        chart.Measure(new System.Windows.Size(420, 170));
        chart.Arrange(new System.Windows.Rect(0, 0, 420, 170));
        chart.UpdateLayout();
        static IEnumerable<System.Windows.Media.GlyphRun> Runs(System.Windows.Media.Drawing? drawing) => drawing switch
        {
            System.Windows.Media.GlyphRunDrawing text => [text.GlyphRun],
            System.Windows.Media.DrawingGroup group => group.Children.SelectMany(Runs),
            _ => [],
        };
        var runs = Runs(System.Windows.Media.VisualTreeHelper.GetDrawing(chart)).ToList();
        Assert.NotEmpty(runs);
        return runs;
    }

    [Fact]
    public void TextSetFromCode_FollowsALiveLanguageSwitch()
        => WithWindow(window =>
        {
            typeof(MainWindow).GetMethod("DatabaseCompactFromSettings_Click", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(window, [window, new System.Windows.RoutedEventArgs()]);
            string english = window.DatabaseSizeMessage.Text;
            Assert.Equal("Compact now", window.BtnDatabaseCompact.Content);

            Loc.Instance.Apply(AppLanguages.Find("fr")!);

            Assert.NotEqual(english, window.DatabaseSizeMessage.Text);
            Assert.Equal(Loc.T("Ui_CompactNow"), window.BtnDatabaseCompact.Content);
            Assert.NotEqual("Compact now", window.BtnDatabaseCompact.Content);
        });

    [Fact]
    public void SettingsValidationErrors_FollowALiveLanguageSwitch()
        => WithWindow(window =>
        {
            window.ChkEnduranceAlertOverride.IsChecked = true;
            window.ChkEnduranceLife.IsChecked = true;
            window.TxtEnduranceLifeValue.Text = "not a number";
            window.Save_Click(window, new System.Windows.RoutedEventArgs());
            string english = window.SaveStatus.Text;
            Assert.False(string.IsNullOrWhiteSpace(english));

            Loc.Instance.Apply(AppLanguages.Find("fr")!);

            Assert.NotEqual(english, window.SaveStatus.Text);
            MainWindow.TryParseEnduranceAlert(true, "not a number", MainWindow.ParseEnduranceUnit(window.EnduranceLifeUnitSelector.SelectedItem),
                window.ChkEndurancePercent.IsChecked == true, window.TxtEnduranceRemainingPercent.Text,
                window.ChkEnduranceTbw.IsChecked == true, window.TxtEnduranceTbwPercent.Text, out _, out string french);
            Assert.Equal(french, window.SaveStatus.Text);
        });

    /// <summary>Runs <paramref name="body"/> on an STA thread with a dashboard over temporary data, then restores English.</summary>
    private static void WithWindow(Action<MainWindow> body)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            string db = Path.Combine(Path.GetTempPath(), $"dam_loc_live_{Guid.NewGuid():N}.db");
            string cfg = Path.Combine(Path.GetTempPath(), $"dam_loc_live_{Guid.NewGuid():N}.json");
            string settingsPath = Path.Combine(Path.GetTempPath(), $"dam_loc_live_user_{Guid.NewGuid():N}.json");
            MainWindow? window = null;
            try
            {
                EnsureQuietApplication();
                var repo = new DiskActivityMonitor.Core.Data.MonitorRepository(db);
                repo.EnsureSchema();
                using var config = new ConfigStore(cfg);
                window = new MainWindow(repo, config, new UserSettingsStore(settingsPath));
                body(window);
            }
            catch (Exception ex) { error = ex; }
            finally
            {
                Loc.Instance.Apply(AppLanguages.Default);
                window?.ForceClose();
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                foreach (string path in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(db) + "*").Concat([cfg, settingsPath]))
                    try { File.Delete(path); } catch { }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
            throw new Xunit.Sdk.XunitException(error.ToString());
    }

    /// <summary>
    /// Creates the WPF application if no test has yet, with its startup made inert: a real startup
    /// would find the installed tray's single-instance lock and signal that tray to show its dashboard.
    /// </summary>
    private static void EnsureQuietApplication()
    {
        if (System.Windows.Application.Current is not null)
            return;
        var app = new App
        {
            WasToastActivated = () => true,
            GuardAcquirer = (string _, out DiskActivityMonitor.Core.SingleInstanceGuard? guard) =>
            {
                guard = null;
                return false;
            },
            ShowWindowSignaler = () => { },
            ShutdownRequester = () => { },
        };
        app.InitializeComponent();
    }
}
