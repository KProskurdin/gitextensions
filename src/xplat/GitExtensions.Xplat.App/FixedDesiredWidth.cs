using Avalonia;
using Avalonia.Controls;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Asks for <see cref="DesiredWidth"/> where its window sizes itself to its content, whatever the content would like (the
///  widest entry of a combo box, such as a long folder), as WinForms' controls have the width their designer gives them;
///  it fills a wider window.
/// </summary>
public sealed class FixedDesiredWidth : Decorator
{
    public static readonly StyledProperty<double> DesiredWidthProperty =
        AvaloniaProperty.Register<FixedDesiredWidth, double>(nameof(DesiredWidth));

    static FixedDesiredWidth() => AffectsMeasure<FixedDesiredWidth>(DesiredWidthProperty);

    public double DesiredWidth
    {
        get => GetValue(DesiredWidthProperty);
        set => SetValue(DesiredWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // A window that sizes itself to its content offers the whole screen.
        double width = Math.Min(availableSize.Width, DesiredWidth);
        return base.MeasureOverride(availableSize.WithWidth(width)).WithWidth(width);
    }
}
