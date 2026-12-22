using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;

namespace GitExtensions.Xplat.App;

/// <summary>
///  WinForms' look of a disabled button's or menu item's picture (<c>ToolStripRenderer.CreateDisabledImage</c>): light gray
///  shades instead of its colors. A link's picture is a picture box upstream, which keeps its colors.
/// </summary>
public static class DisabledImages
{
    private static readonly ConditionalWeakTable<Bitmap, Bitmap> _grays = [];
    private static readonly ConditionalWeakTable<Bitmap, Bitmap> _originals = [];
    private static bool _registered;

    /// <summary>
    ///  Grays the pictures from now on; the app calls it once at startup.
    /// </summary>
    public static void Register()
    {
        // The headless tests start the app again for each test; one handler is enough.
        if (_registered)
        {
            return;
        }

        _registered = true;
        InputElement.IsEffectivelyEnabledProperty.Changed.AddClassHandler<Image>((image, _) => Show(image));
        Image.SourceProperty.Changed.AddClassHandler<Image>((image, _) => Show(image));
    }

    /// <summary>
    ///  Gets the gray copy of <paramref name="original"/>.
    /// </summary>
    public static Bitmap Gray(Bitmap original)
        => _grays.GetValue(original, source =>
        {
            Bitmap gray = ThemedImages.Disabled(source);
            _originals.AddOrUpdate(gray, source);
            return gray;
        });

    private static void Show(Image image)
    {
        if (image.Source is not Bitmap shown)
        {
            return;
        }

        bool isGray = _originals.TryGetValue(shown, out Bitmap? original);
        if (image.IsEffectivelyEnabled)
        {
            if (isGray)
            {
                image.SetCurrentValue(Image.SourceProperty, original);
            }
        }
        else if (!isGray && image.GetLogicalAncestors().OfType<Control>()
                     .FirstOrDefault(parent => parent is Button or MenuItem or SplitButton) is not (null or HyperlinkButton))
        {
            image.SetCurrentValue(Image.SourceProperty, Gray(shown));
        }
    }
}
