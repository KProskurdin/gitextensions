using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The arrow before a folder or group in a list of files, as the left panel's tree draws it (<c>TreeTheme.axaml</c>): thin,
///  pointing right while collapsed and down while expanded.
/// </summary>
public sealed class ExpanderArrow : Control
{
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<ExpanderArrow, bool>(nameof(IsExpanded));

    private const string CollapsedBrushKey = "SystemControlForegroundBaseMediumBrush";
    private const string ExpandedBrushKey = "SystemControlForegroundBaseHighBrush";

    // Half the arrow's length; it is half as deep as it is long.
    private const double Half = 4;

    static ExpanderArrow()
    {
        AffectsRender<ExpanderArrow>(IsExpandedProperty);
        WidthProperty.OverrideDefaultValue<ExpanderArrow>(12);
    }

    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        // The whole box takes the click, not only the lines.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        IBrush brush = this.TryFindResource(IsExpanded ? ExpandedBrushKey : CollapsedBrushKey, ActualThemeVariant,
            out object? resource) && resource is IBrush themed
            ? themed
            : Brushes.Gray;
        Pen pen = new(brush, 1);
        Point center = new(Bounds.Width / 2, Bounds.Height / 2);
        (Point start, Point tip, Point end) = IsExpanded
            ? (new Point(-Half, -Half / 2), new Point(0, Half / 2), new Point(Half, -Half / 2))
            : (new Point(-Half / 2, -Half), new Point(Half / 2, 0), new Point(-Half / 2, Half));
        context.DrawLine(pen, center + start, center + tip);
        context.DrawLine(pen, center + tip, center + end);
    }
}
