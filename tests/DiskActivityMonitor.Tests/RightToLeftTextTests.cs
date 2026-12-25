using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DiskActivityMonitor.Core.Localization;
using DiskActivityMonitor.Tray;
using DiskActivityMonitor.Tray.Localization;
using Brushes = System.Windows.Media.Brushes;
using FlowDirection = System.Windows.FlowDirection;
using Point = System.Windows.Point;

namespace DiskActivityMonitor.Tests;

/// <summary>Arabic text as WPF really draws it: each value in its place, and each bracket around what it encloses.</summary>
public sealed class RightToLeftTextTests
{
    private const char Lrm = '\u200E';
    private const char Rlm = '\u200F';
    private static readonly CultureInfo Arabic = AppLanguages.Find("ar")!.Culture;

    [Theory]
    [InlineData("", "")]
    [InlineData("1,234.5", "1,234.5")]
    [InlineData("100%", "100%")]
    [InlineData("قراءة", "قراءة")]
    [InlineData("4.4 GB", "4.4 GB\u200F")]
    [InlineData("41°C", "\u200E41°C\u200F")]
    [InlineData("7-Zip", "\u200E7-Zip\u200F")]
    [InlineData(".log", "\u200E.log\u200F")]
    [InlineData(@"\\.\PhysicalDrive0", "\u200E\\\\.\\PhysicalDrive0\u200F")]
    [InlineData("C:", "C:\u200E\u200F")]
    [InlineData("svchost (DiagTrack)", "svchost (DiagTrack)\u200E\u200F")]
    [InlineData("1:42 AM (Tokyo Standard Time)", "1:42 AM (Tokyo Standard Time)\u200E\u200F")]
    [InlineData("1:42 ص (Tokyo Standard Time)", "1:42 ص (Tokyo Standard Time)\u200F")]
    [InlineData("القرص 3  (WD Blue)", "القرص 3  (WD Blue)\u200F")]
    public void Isolate_AddsOnlyTheMarksAValueNeeds(string value, string expected)
    {
        Assert.Equal(expected, DirectionMarks.Isolate(value));
        Assert.Equal(value, DirectionMarks.Remove(expected));
    }

    [Theory]
    [InlineData("متاح", "متاح")]
    [InlineData("SMART متاح", "\u200FSMART متاح")]
    [InlineData("متاح على Windows.", "متاح على Windows.\u200F")]
    [InlineData("12:30", "12:30")]
    public void Enclose_KeepsATextRightToLeftAtBothEnds(string text, string expected)
        => Assert.Equal(expected, DirectionMarks.Enclose(text));

    /// <summary>{0} is a number that makes each value of a text different; the flag says that the value reads left to right throughout.</summary>
    [Theory]
    [InlineData("{0}.5 GB", false)]
    [InlineData("{0}:42 AM (Tokyo Standard Time)", false)]
    [InlineData("{0}:42 ص (Tokyo Standard Time)", false)]
    [InlineData("القرص {0}  (WD Blue)", false)]
    [InlineData("svchost{0} (DiagTrack)", true)]
    [InlineData("C:  (Samsung SSD 980 {0}TB)", true)]
    [InlineData("{0}-Zip", true)]
    [InlineData("~${0}.tmp", true)]
    public void ArabicTexts_KeepEveryValueInItsPlace(string pattern, bool leftToRight)
    {
        object[] values = [.. Enumerable.Range(30, 12).Select(number => string.Format(CultureInfo.InvariantCulture, pattern, number))];
        var problems = new List<string>();
        int checkedValues = 0;
        foreach ((string key, ResourceText resources) in ArabicKeys().Where(item => item.Text.Contains("{0")).Select(item => (item.Key, item.Resources)))
        {
            string text = resources.Format(Arabic, key, values);
            Assert.True(IsRightToLeft(text.First(c => char.IsLetter(c) || c is Lrm or Rlm)), $"{key} begins left to right: {Show(text)}");
            foreach (string line in text.Split('\n'))
            {
                var drawn = new DrawnLine(line);
                foreach (Match value in values.Cast<string>().SelectMany(value => Regex.Matches(line, Regex.Escape(value))))
                {
                    checkedValues++;
                    int start = value.Index, end = value.Index + value.Length;
                    Rect place = drawn.Where(start, end)!.Value;
                    // "PID 1234" and "Windows: 3" are phrases of their own that read left to right.
                    bool endsALatinPhrase = Regex.IsMatch(line[..start], @"[A-Za-z][^\p{IsArabic}\u200F]*$");
                    if (!endsALatinPhrase && drawn.Where(0, start) is { } before && before.Left < place.Right - 0.5
                        || drawn.Where(end, line.Length) is { } after && after.Right > place.Left + 0.5 && !endsALatinPhrase)
                        problems.Add($"{key}: '{value.Value}' is mixed with the text around it: {Show(line)}");
                    else if (leftToRight && (drawn.Where(start, start + 1)!.Value.Left > place.Left + 0.5 || drawn.Where(end - 1, end)!.Value.Right < place.Right - 0.5))
                        problems.Add($"{key}: '{value.Value}' does not read left to right: {Show(line)}");
                }
            }
        }
        Assert.True(checkedValues > 300, $"only {checkedValues} values");
        Assert.True(problems.Count == 0, $"{problems.Count} of {checkedValues} values:\n" + string.Join("\n", problems.Take(20)));
    }

    [Fact]
    public void ArabicTexts_DrawBracketsAroundWhatTheyEnclose()
    {
        var problems = new List<string>();
        int pairs = 0;
        foreach ((string key, string text, _) in ArabicKeys())
        {
            // A file dialog takes its filter apart, and shows only the names in it.
            foreach (string line in Regex.Replace(text, @"\{\d+[^}]*\}", "12").Split('\n', '|').Where(line => line.Any(IsRightToLeft)))
            {
                var drawn = new DrawnLine(line);
                foreach (Match pair in Regex.Matches(line, @"\([^()]+\)"))
                {
                    pairs++;
                    Rect open = drawn.Where(pair.Index, pair.Index + 1)!.Value;
                    Rect close = drawn.Where(pair.Index + pair.Length - 1, pair.Index + pair.Length)!.Value;
                    Rect inside = drawn.Where(pair.Index + 1, pair.Index + pair.Length - 1)!.Value;
                    if (inside.Left < Math.Min(open.Left, close.Left) || inside.Right > Math.Max(open.Right, close.Right))
                        problems.Add($"{key}: {Show(line)}");
                }
                // The dot of ".exe" and the star of "*.exe" come before the letters.
                foreach (Match name in Regex.Matches(line, @"(?<![^\s(\u200E\u200F])[.*]+[A-Za-z]"))
                    if (drawn.Where(name.Index, name.Index + 1)!.Value.Left > drawn.Where(name.Index + name.Length - 1, name.Index + name.Length)!.Value.Left)
                        problems.Add($"{key}: {Show(line)}");
            }
        }
        Assert.True(pairs > 100, $"only {pairs} pairs");
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void OtherLanguages_GetNoMarks()
    {
        object[] values = [.. Enumerable.Repeat("svchost (DiagTrack)", 12)];
        foreach (AppLanguage language in AppLanguages.Supported.Where(language => !language.IsRightToLeft))
        {
            Assert.Equal("7-Zip", ResourceText.Value(language.Culture, "7-Zip"));
            foreach ((string key, _, ResourceText resources) in ArabicKeys())
                Assert.DoesNotContain(resources.Format(language.Culture, key, values), c => c is Lrm or Rlm);
        }
    }

    private static IEnumerable<(string Key, string Text, ResourceText Resources)> ArabicKeys()
        => from resources in new[] { CoreText.Resources, Loc.Resources }
           from entry in resources.Manager.GetResourceSet(Arabic, true, false)!.Cast<DictionaryEntry>()
           orderby (string)entry.Key
           select ((string)entry.Key, (string)entry.Value!, resources);

    private static bool IsRightToLeft(char c) => c is Rlm or (>= '\u0600' and <= '\u06FF');

    private static string Show(string text) => text.Replace(Lrm.ToString(), "<LRM>").Replace(Rlm.ToString(), "<RLM>");

    private sealed class DrawnLine(string line)
    {
        private readonly FormattedText _text = new(
            line, CultureInfo.InvariantCulture, FlowDirection.RightToLeft, new Typeface("Segoe UI"), 12, Brushes.Black, 1);

        /// <summary>The room that the characters from <paramref name="start"/> to <paramref name="end"/> take up, if any.</summary>
        public Rect? Where(int start, int end)
        {
            // The marks have no width, but a place.
            while (start < end && line[start] is Lrm or Rlm) start++;
            while (start < end && line[end - 1] is Lrm or Rlm) end--;
            return end > start ? _text.BuildHighlightGeometry(new Point(), start, end - start).Bounds : null;
        }
    }
}
