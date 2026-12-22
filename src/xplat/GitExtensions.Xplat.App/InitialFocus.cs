using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace GitExtensions.Xplat.App;

/// <summary>
///  A WinForms form opens with a control focused: the one it selects on load, else the first in its tab order. An Avalonia
///  window opens with none, and the dialog's buttons come first in the XAML (the footer is docked before the content), so
///  the first Tab would reach them. This focuses the control upstream's form starts on.
/// </summary>
internal static class InitialFocus
{
    private const string FooterClass = "dialogFooter";

    /// <summary>
    ///  Focuses <paramref name="control"/> when <paramref name="window"/> opens, or, when it gives none, the first control
    ///  of the content that Tab stops at; a control the window focused itself meanwhile keeps the focus. A window that
    ///  disables its controls while it loads drops the focus, so the control gets it again when it is enabled next.
    /// </summary>
    public static void Attach(Window window, Func<Control?>? control = null)
    {
        window.Opened += (_, _) =>
        {
            if (FocusedIn(window) is not null
                || (control?.Invoke() ?? FirstTabStop(window)) is not { } target)
            {
                return;
            }

            target.Focus();
            target.PropertyChanged += Refocus;

            void Refocus(object? sender, AvaloniaPropertyChangedEventArgs e)
            {
                if (e.Property == InputElement.IsEffectivelyEnabledProperty && target.IsEffectivelyEnabled)
                {
                    target.PropertyChanged -= Refocus;
                    if (FocusedIn(window) is null)
                    {
                        target.Focus();
                    }
                }
            }
        };
    }

    /// <summary>
    ///  Focuses the selected row of <paramref name="list"/>, as a WinForms list that has the focus while it is filled shows
    ///  its row; a control that has the focus by then keeps it.
    /// </summary>
    public static void FocusSelectedRow(Window window, ListBox list)
        => Dispatcher.UIThread.Post(() =>
        {
            if (FocusedIn(window) is null or Window || list.IsKeyboardFocusWithin)
            {
                (list.ContainerFromIndex(Math.Max(0, list.SelectedIndex)) ?? list).Focus();
            }
        }, DispatcherPriority.Loaded);

    /// <summary>
    ///  The element of <paramref name="window"/> that has the focus. The focus manager also answers with one of the window
    ///  that was active before, until something in the new one takes the focus.
    /// </summary>
    public static IInputElement? FocusedIn(Window window)
        => window.FocusManager.GetFocusedElement() is { } focused
            && (focused is not Visual visual || TopLevel.GetTopLevel(visual) == window)
            ? focused
            : null;

    private static Control? FirstTabStop(Window window)
        => window.GetVisualDescendants().OfType<Control>().FirstOrDefault(control =>
            control is { Focusable: true, IsEffectivelyVisible: true }
            && KeyboardNavigation.GetIsTabStop(control)
            && !control.GetVisualAncestors().OfType<Border>().Any(border => border.Classes.Contains(FooterClass)));
}
