using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Platform;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Tells macOS that the windows' colors are sRGB. Avalonia draws in sRGB but gives the Metal layer it draws into no color
///  space, and macOS does not convert such a layer's colors: on a wide-gamut screen (Display P3, every Mac of today) every
///  color was too strong. The window's own color space makes no difference to it.
/// </summary>
internal static class MacColorSpace
{
    /// <summary>
    ///  Applies to every window, menu, drop-down and tooltip that opens from now on; nothing on the other systems.
    /// </summary>
    public static void Install()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        Control.LoadedEvent.AddClassHandler<Window>((window, _) => UseSrgb(window), RoutingStrategies.Direct);
        Control.LoadedEvent.AddClassHandler<PopupRoot>((popup, _) => UseSrgb(popup), RoutingStrategies.Direct);
    }

    private static void UseSrgb(TopLevel topLevel)
    {
        if (topLevel.TryGetPlatformHandle() is not IMacOSTopLevelPlatformHandle { NSView: var view } || view == IntPtr.Zero)
        {
            return;
        }

        // A CAMetalLayer; drawn without the graphics card, the view has another layer without this property.
        IntPtr layer = ObjectiveC.Send(view, ObjectiveC.Selector("layer"));
        IntPtr setColorSpace = ObjectiveC.Selector("setColorspace:");
        if (layer != IntPtr.Zero
            && (ObjectiveC.Send(layer, ObjectiveC.Selector("respondsToSelector:"), setColorSpace) & 0xFF) != 0)
        {
            IntPtr srgb = ObjectiveC.Send(ObjectiveC.Class("NSColorSpace"), ObjectiveC.Selector("sRGBColorSpace"));
            ObjectiveC.Send(layer, setColorSpace, ObjectiveC.Send(srgb, ObjectiveC.Selector("CGColorSpace")));
        }
    }
}
