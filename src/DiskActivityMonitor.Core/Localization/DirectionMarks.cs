using System.Globalization;

namespace DiskActivityMonitor.Core.Localization;

/// <summary>
/// Invisible marks that keep a left-to-right value (a size, a drive, a process name) in its place inside
/// right-to-left text. Without them Windows draws such a value as one run with the number after it, so the
/// 15 of "5د: 4.4 GB، 15د: 13.2 GB" lands before its own comma, and it moves a bracket that ends a value,
/// as in "svchost (DiagTrack)", to the value's other end.
/// </summary>
public static class DirectionMarks
{
    private const char LeftToRight = '\u200E';
    private const char RightToLeft = '\u200F';
    private const char RightToLeftEmbedding = '\u202B';
    private const char PopDirectionalFormatting = '\u202C';
    private const string ArabicLetterMark = "\u061C";

    /// <summary><paramref name="value"/> with the marks it needs inside right-to-left text.</summary>
    public static string Isolate(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        // A name reads left to right from its first character: "7-Zip", "\\.\PhysicalDrive0". A size does not:
        // its number comes first, on the right of the unit, just as when the size stands alone.
        bool isNameWithSignFirst = value.Length > 0 && !IsStrong(value[0])
            && value.TakeWhile(c => !char.IsWhiteSpace(c)).Any(IsLeftToRight);
        string marked = isNameWithSignFirst ? LeftToRight + value : value;

        if (!IsLeftToRight(marked.LastOrDefault(IsStrong)))
            return marked;

        // A sign at the end belongs to the text it closes: the bracket of "AM (Tokyo Standard Time)" was opened
        // left to right, the one of "القرص 3 (WD Blue)" was not.
        bool endsWithSign = !char.IsLetterOrDigit(marked[^1])
            && IsLeftToRight(marked[^1] == ')'
                ? marked.Take(marked.LastIndexOf('(')).LastOrDefault(IsStrong)
                : marked.First(IsStrong));
        return marked + (endsWithSign ? $"{LeftToRight}{RightToLeft}" : $"{RightToLeft}");
    }

    /// <summary>
    /// A right-to-left <paramref name="text"/> that stays so when it begins or ends with a left-to-right value:
    /// joined to other text, and in Windows notifications, which take a text's direction from its first letter.
    /// </summary>
    public static string Enclose(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return (IsLeftToRight(text.FirstOrDefault(IsStrong)) ? RightToLeft : null)
            + text
            + (IsLeftToRight(text.LastOrDefault(IsStrong)) ? RightToLeft : null);
    }

    /// <summary>
    /// A right-to-left <paramref name="line"/> for the tray icon's tooltip, which reads left to right unless
    /// Windows itself is in a right-to-left language. WPF does not support this one; it has FlowDirection.
    /// </summary>
    public static string Embed(string line) => $"{RightToLeftEmbedding}{line}{PopDirectionalFormatting}";

    /// <summary><paramref name="text"/> without the marks, for a console and for searching.</summary>
    public static string Remove(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Concat(text.Where(c => c is not (LeftToRight or RightToLeft)));
    }

    /// <summary>
    /// <paramref name="text"/> without the mark that most Arabic regional formats put beside a percent or minus
    /// sign. In left-to-right text WPF draws that mark as a box and leaves out another character instead, which
    /// may be a digit.
    /// </summary>
    public static string RemoveLetterMarks(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Replace(ArabicLetterMark, null, StringComparison.Ordinal);
    }

    /// <summary>Whether <paramref name="text"/> has any letter that is written from right to left.</summary>
    public static bool HasRightToLeftLetter(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Any(c => char.IsLetter(c) && IsHebrewOrArabic(c));
    }

    private static bool IsStrong(char c) => char.IsLetter(c) || c is LeftToRight or RightToLeft;

    private static bool IsLeftToRight(char c) => IsStrong(c) && c != RightToLeft && !IsHebrewOrArabic(c);

    private static bool IsHebrewOrArabic(char c)
        => c is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFF';

    /// <summary>Formats values as the current region does and isolates them.</summary>
    internal sealed class ValueFormat : IFormatProvider, ICustomFormatter
    {
        public static ValueFormat Instance { get; } = new();

        public object? GetFormat(Type? formatType)
            => formatType == typeof(ICustomFormatter) ? this : CultureInfo.CurrentCulture.GetFormat(formatType);

        public string Format(string? format, object? arg, IFormatProvider? formatProvider)
            => Isolate(arg is IFormattable value
                ? value.ToString(format, CultureInfo.CurrentCulture)
                : arg?.ToString() ?? "");
    }
}
