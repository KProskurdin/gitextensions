using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The parts of a <see cref="FontSetting"/> as Avalonia's font properties, for a text that shows itself in that font; no
///  font leaves the text's own.
/// </summary>
public static class FontSettingConverters
{
    public static IValueConverter Family { get; } = Of(font => new FontFamily(font.Family));

    public static IValueConverter Size { get; } = Of(font => font.SizeInPixels);

    public static IValueConverter Weight { get; } = Of(font => font.Bold ? FontWeight.Bold : FontWeight.Normal);

    public static IValueConverter Style { get; } = Of(font => font.Italic ? FontStyle.Italic : FontStyle.Normal);

    private static FuncValueConverter<FontSetting?, object?> Of(Func<FontSetting, object> part)
        => new(font => font is null ? AvaloniaProperty.UnsetValue : part(font));
}
