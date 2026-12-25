using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace DiskActivityMonitor.Tray.Controls;

/// <summary>The sentence a chart shows while it has nothing to plot.</summary>
internal static class ChartMessage
{
    /// <summary>
    /// Draws <paramref name="text"/> in the middle of the chart. A chart runs from left to right in every
    /// language, but a sentence follows the UI language, or its full stop would be on the wrong side in Arabic.
    /// </summary>
    public static void Draw(DrawingContext drawingContext, string text, double size, Brush brush, double pixelsPerDip, double width, double height)
    {
        var message = new FormattedText(
            text, CultureInfo.CurrentCulture, Loc.Instance.FlowDirection, Loc.Instance.Typeface, size, brush, pixelsPerDip)
        {
            TextAlignment = TextAlignment.Center,
        };
        drawingContext.DrawText(message, new Point(width / 2, (height - message.Height) / 2));
    }
}
