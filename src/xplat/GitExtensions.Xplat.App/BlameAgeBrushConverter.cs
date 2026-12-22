using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtUtils.GitUI.Theming;
using DrawingColor = System.Drawing.Color;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's blame age colors (<c>BlameControl.GetAgeBucketGradientColors</c>, ColorBrewer's seven greens), from the
///  oldest bucket to the newest, adapted to the theme as upstream's are.
/// </summary>
public sealed class BlameAgeBrushConverter : IValueConverter
{
    private static readonly DrawingColor[] _gradient =
    [
        DrawingColor.FromArgb(247, 252, 245),
        DrawingColor.FromArgb(199, 233, 192),
        DrawingColor.FromArgb(161, 217, 155),
        DrawingColor.FromArgb(116, 196, 118),
        DrawingColor.FromArgb(65, 171, 93),
        DrawingColor.FromArgb(35, 139, 69),
        DrawingColor.FromArgb(0, 68, 27),
    ];

    public static BlameAgeBrushConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        int bucket = value is int index ? Math.Clamp(index, 0, BlameOptions.AgeBucketCount - 1) : 0;
        DrawingColor color = _gradient[bucket].AdaptBackColor();
        return new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
