using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace GitExtensions.Xplat.App;

/// <summary>
///  WinForms' TextBox and ComboBox behavior, which upstream's dialogs rely on: a one-line box that gets the focus from the
///  keyboard or from code (the field a dialog focuses when it opens) selects its text, so typing replaces a proposed value
///  such as a branch name. A click puts the caret where it lands, as in WinForms.
/// </summary>
internal static class TextBoxSelection
{
    private static bool _registered;

    public static void Register()
    {
        // The headless tests start the app again for each test; one handler is enough.
        if (_registered)
        {
            return;
        }

        _registered = true;
        InputElement.GotFocusEvent.AddClassHandler<TextBox>(OnGotFocus, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private static void OnGotFocus(TextBox box, FocusChangedEventArgs e)
    {
        if (e.Source == box && e.NavigationMethod != NavigationMethod.Pointer && !box.AcceptsReturn
            && !string.IsNullOrEmpty(box.Text))
        {
            box.SelectAll();
        }
    }
}
