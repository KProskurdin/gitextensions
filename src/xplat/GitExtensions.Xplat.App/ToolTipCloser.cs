using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace GitExtensions.Xplat.App;

/// <summary>
///  WinForms' tool tips go when another window is activated. Avalonia's stay open, above the new window too, until the
///  pointer leaves the control, which it cannot under a modal window: a tool tip on show closes when a window opens.
/// </summary>
internal static class ToolTipCloser
{
    private static bool _registered;
    private static WeakReference<Control>? _open;

    public static void Register()
    {
        // The headless tests start the app again for each test; one handler is enough.
        if (_registered)
        {
            return;
        }

        _registered = true;
        ToolTip.IsOpenProperty.Changed.AddClassHandler<Control>((control, _) =>
        {
            if (ToolTip.GetIsOpen(control))
            {
                _open = new WeakReference<Control>(control);
            }
        });
        Window.WindowOpenedEvent.AddClassHandler<Window>((_, _) => Close(), RoutingStrategies.Direct);
    }

    private static void Close()
    {
        if (_open?.TryGetTarget(out Control? control) == true)
        {
            ToolTip.SetIsOpen(control, false);
        }

        _open = null;
    }
}
