using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace GitExtensions.Xplat.App;

/// <summary>
///  WinForms' Enter key on a focused check box or radio button, which upstream's dialogs rely on: it presses the window's
///  default button and leaves the box as it is (only Space changes it), where Avalonia's box would take Enter as a click.
/// </summary>
internal static class CheckBoxEnterKey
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
        InputElement.KeyDownEvent.AddClassHandler<CheckBox>(OnKeyDown, RoutingStrategies.Tunnel);
        InputElement.KeyDownEvent.AddClassHandler<RadioButton>(OnKeyDown, RoutingStrategies.Tunnel);
    }

    private static void OnKeyDown(Control box, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || e.Source != box)
        {
            return;
        }

        e.Handled = true;
        Button? defaultButton = TopLevel.GetTopLevel(box)?.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => button is { IsDefault: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true });
        if (defaultButton is not null)
        {
            new ButtonAutomationPeer(defaultButton).Invoke();
        }
    }
}
