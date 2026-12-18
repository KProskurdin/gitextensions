using System.Collections.Immutable;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Draws the icon of a WinForms message box. WinForms takes it from Windows; the same four pictures are drawn here, so
///  that they show on every system.
/// </summary>
public sealed class MessageBoxIconConverter : IValueConverter
{
    // Outlines in a square of 24 units.
    private const string Circle = "M12,1 A11,11 0 1 0 12,23 A11,11 0 1 0 12,1 Z";
    private const string Triangle = "M12,2 L23.5,22 L0.5,22 Z";
    private const string Cross =
        "M7,8.4 L8.4,7 L12,10.6 L15.6,7 L17,8.4 L13.4,12 L17,15.6 L15.6,17 L12,13.4 L8.4,17 L7,15.6 L10.6,12 Z";

    private const string Exclamation = "M11,9 H13 V16 H11 Z M11,17.5 H13 V19.5 H11 Z";
    private const string LetterI = "M11,10 H13 V18 H11 Z M11,6 H13 V8 H11 Z";
    private const string QuestionMark =
        "M11,18 H13 V16 H11 Z M12,6 A4,4 0 0 0 8,10 H10 A2,2 0 0 1 12,8 A2,2 0 0 1 14,10 C14,12 11,11.75 11,15 H13 C13,12.75 16,12.5 16,10 A4,4 0 0 0 12,6 Z";

    private static readonly ImmutableDictionary<MessageBoxIcon, IImage> _images = new Dictionary<MessageBoxIcon, IImage>
    {
        [MessageBoxIcon.Error] = Draw(Circle, Brushes.Firebrick, Cross, Brushes.White),
        [MessageBoxIcon.Question] = Draw(Circle, Brushes.SteelBlue, QuestionMark, Brushes.White),
        [MessageBoxIcon.Warning] = Draw(Triangle, Brushes.Gold, Exclamation, Brushes.Black),
        [MessageBoxIcon.Information] = Draw(Circle, Brushes.SteelBlue, LetterI, Brushes.White),
    }.ToImmutableDictionary();

    public static MessageBoxIconConverter Instance { get; } = new();

    /// <summary>
    ///  True for a box with an icon.
    /// </summary>
    public static FuncValueConverter<MessageBoxIcon, bool> IsShown { get; } = new(icon => icon != MessageBoxIcon.None);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is MessageBoxIcon icon ? _images.GetValueOrDefault(icon) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();

    private static DrawingImage Draw(string shape, IBrush fill, string mark, IBrush markFill)
        => new(new DrawingGroup
        {
            Children =
            {
                new GeometryDrawing { Geometry = Geometry.Parse(shape), Brush = fill },
                new GeometryDrawing { Geometry = Geometry.Parse(mark), Brush = markFill },
            },
        });
}
