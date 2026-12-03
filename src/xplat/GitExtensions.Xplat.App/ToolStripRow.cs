using Avalonia;
using Avalonia.Controls;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's toolstrip row (the WinForms <c>ToolStripPanel</c> row that FormBrowse's main, filter and scripts toolstrips
///  share): the strips side by side on one row. When the row is too narrow, the last strip gives up its room first, down
///  to what it needs at least (an <see cref="OverflowToolStrip"/> keeps its "»" button), then the one before it; the items
///  that no longer fit go into each strip's overflow drop-down, as upstream's do.
/// </summary>
public sealed class ToolStripRow : Panel
{
    public ToolStripRow()
    {
        ClipToBounds = true;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        List<Control> strips = [.. Children.Where(child => child.IsVisible)];
        double[] widths = new double[strips.Count];
        double total = 0;
        for (int index = 0; index < strips.Count; index++)
        {
            strips[index].Measure(Size.Infinity);
            widths[index] = strips[index].DesiredSize.Width;
            total += widths[index];
        }

        double excess = total - availableSize.Width;
        for (int index = strips.Count - 1; index >= 0 && excess > 0; index--)
        {
            double cut = Math.Min(excess, Math.Max(0, widths[index] - MinimumWidth(strips[index])));
            widths[index] -= cut;
            excess -= cut;
        }

        double width = 0;
        double height = 0;
        for (int index = 0; index < strips.Count; index++)
        {
            strips[index].Measure(new Size(widths[index], availableSize.Height));
            width += strips[index].DesiredSize.Width;
            height = Math.Max(height, strips[index].DesiredSize.Height);
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0;
        foreach (Control strip in Children.Where(child => child.IsVisible))
        {
            strip.Arrange(new Rect(x, 0, strip.DesiredSize.Width, finalSize.Height));
            x += strip.DesiredSize.Width;
        }

        return finalSize;
    }

    // What a strip shows with no room: an overflow strip its "»" button; another control is cut off.
    private static double MinimumWidth(Control strip)
        => strip is OverflowToolStrip overflow ? overflow.MinimumWidth
            : strip is UserControl { Content: OverflowToolStrip inner } ? inner.MinimumWidth
            : 0;
}
