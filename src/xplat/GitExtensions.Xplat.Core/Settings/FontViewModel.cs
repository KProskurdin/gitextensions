using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitExtensions.Xplat.Core.Presentation;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  The font dialog the buttons of upstream's Fonts page open: WinForms' <c>FontDialog</c>, which only Windows has, with the
///  parts of a font upstream stores: the family, the style and the size in points.
/// </summary>
public sealed partial class FontViewModel : ObservableObject
{
    private const float MinSize = 1;
    private const float MaxSize = 200;

    private readonly IDialogHost _host;

    /// <param name="host">The dialog.</param>
    /// <param name="families">The installed families, in the order the list shows them.</param>
    /// <param name="font">The font in use, listed even when it is not installed.</param>
    public FontViewModel(IDialogHost host, IReadOnlyList<string> families, FontSetting font)
    {
        _host = host;
        Families = families.Contains(font.Family) ? families : [font.Family, .. families];
        Styles =
        [
            new FontStyleChoice(host.Translate("Regular"), Bold: false, Italic: false),
            new FontStyleChoice(host.Translate("Italic"), Bold: false, Italic: true),
            new FontStyleChoice(host.Translate("Bold"), Bold: true, Italic: false),
            new FontStyleChoice(host.Translate("Bold Italic"), Bold: true, Italic: true),
        ];
        Family = font.Family;
        Style = Styles.First(style => (style.Bold, style.Italic) == (font.Bold, font.Italic));
        Size = font.Size.ToString(CultureInfo.CurrentCulture);
    }

    public IReadOnlyList<string> Families { get; }

    public IReadOnlyList<FontStyleChoice> Styles { get; }

    /// <summary>
    ///  The sizes the Windows dialog offers; any other can be typed.
    /// </summary>
    public IReadOnlyList<string> Sizes { get; } =
    [
        "8", "9", "10", "11", "12", "14", "16", "18", "20", "22", "24", "26", "28", "36", "48", "72",
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Font))]
    public partial string? Family { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Font))]
    public partial FontStyleChoice? Style { get; set; }

    /// <summary>
    ///  The size's text.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Font), nameof(ListedSize))]
    public partial string? Size { get; set; }

    /// <summary>
    ///  The size selected in the list, or null for one typed that the list does not have.
    /// </summary>
    public string? ListedSize
    {
        get => Sizes.Contains(Size) ? Size : null;
        set
        {
            if (value is not null)
            {
                Size = value;
            }
        }
    }

    /// <summary>
    ///  The font as chosen, which the sample shows; null while the size is no size.
    /// </summary>
    public FontSetting? Font
        => Family is { Length: > 0 } family && Style is { } style
           && float.TryParse(Size, NumberStyles.Float, CultureInfo.CurrentCulture, out float size)
           && size is >= MinSize and <= MaxSize
            ? new FontSetting(family, size, style.Bold, style.Italic)
            : null;

    [RelayCommand]
    private void Cancel() => _host.Close(null);

    [RelayCommand]
    private async Task OkAsync()
    {
        if (Font is { } font)
        {
            _host.Close(font);
            return;
        }

        await _host.ShowMessageAsync(string.Format(_host.Translate("Size must be between {0} and {1} points."), MinSize, MaxSize));
    }
}

/// <summary>
///  A style of the font dialog's list.
/// </summary>
public sealed record FontStyleChoice(string Name, bool Bold, bool Italic)
{
    public override string ToString() => Name;
}
