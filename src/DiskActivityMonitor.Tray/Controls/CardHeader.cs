using System.Windows;

namespace DiskActivityMonitor.Tray.Controls;

/// <summary>
/// A card's title with its controls at the far end of the same row. When a translated title leaves
/// too little room for them, the controls move to a row of their own instead of covering the title.
/// </summary>
/// <remarks>Takes two children: the title, then the controls.</remarks>
public sealed class CardHeader : System.Windows.Controls.Panel
{
    private const double Gap = 6;

    private bool _oneRow;

    protected override Size MeasureOverride(Size availableSize)
    {
        UIElement title = InternalChildren[0], controls = InternalChildren[1];
        var available = new Size(availableSize.Width, double.PositiveInfinity);
        title.Measure(available);
        controls.Measure(available);

        Size titleSize = title.DesiredSize, controlsSize = controls.DesiredSize;
        double oneRowWidth = titleSize.Width + Gap + controlsSize.Width;
        _oneRow = oneRowWidth <= availableSize.Width;
        return _oneRow
            ? new Size(oneRowWidth, Math.Max(titleSize.Height, controlsSize.Height))
            : new Size(Math.Max(titleSize.Width, controlsSize.Width), titleSize.Height + Gap + controlsSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        UIElement title = InternalChildren[0], controls = InternalChildren[1];
        Size controlsSize = controls.DesiredSize;
        double controlsLeft = Math.Max(0, finalSize.Width - controlsSize.Width);
        if (_oneRow)
        {
            title.Arrange(new Rect(0, 0, controlsLeft, finalSize.Height));
            controls.Arrange(new Rect(controlsLeft, 0, controlsSize.Width, finalSize.Height));
        }
        else
        {
            double titleHeight = title.DesiredSize.Height;
            title.Arrange(new Rect(0, 0, finalSize.Width, titleHeight));
            controls.Arrange(new Rect(controlsLeft, titleHeight + Gap, controlsSize.Width, controlsSize.Height));
        }
        return finalSize;
    }
}
