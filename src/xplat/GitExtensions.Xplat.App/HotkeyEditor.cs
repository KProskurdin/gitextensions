using Avalonia.Input;
using GitExtensions.Xplat.Core.Settings;
using ResourceManager.Hotkey;
using WinFormsKeys = System.Windows.Forms.Keys;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The Settings rows of the windows' hotkeys (<see cref="HotkeysPageViewModel"/>) from their tables, and the key capture of
///  the page's box.
/// </summary>
internal static class HotkeyEditor
{
    /// <summary>
    ///  The rows of <paramref name="table"/>'s commands, which write their changes into the table's section.
    /// </summary>
    public static HotkeyGroup Group<TCommand>(HotkeyTable<TCommand> table)
        where TCommand : struct
        => new(table.Section,
            [
                .. table.Configurable.Select(command => new HotkeyRow(command, table.NameOf(command),
                    TextOf(table.KeysOf(command)), TextOf(table.KeysOf(command, byDefault: true))))
            ],
            (serialized, changed) => table.Save(serialized,
                changed.ToDictionary(row => (TCommand)row.Command, row => row.Gesture as KeyGesture)));

    /// <summary>
    ///  Shows the combination pressed in the page's box. As upstream's TextboxHotkey the box takes every key; a key on its own
    ///  (Shift, Ctrl, ...) is the start of a combination, not a hotkey.
    /// </summary>
    public static void Capture(HotkeysPageViewModel page, KeyEventArgs e)
    {
        e.Handled = true;
        if (e.Key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LWin or Key.RWin)
        {
            return;
        }

        KeyGesture gesture = new(e.Key, e.KeyModifiers);
        page.Capture(gesture, TextOf(Hotkeys.ToWinFormsKeys(gesture)));
    }

    // Upstream's KeysExtensions.ToText; with the macOS command key the platform's text, which upstream has no name for.
    private static string TextOf(WinFormsKeys keys)
        => keys == WinFormsKeys.None ? ""
            : OperatingSystem.IsMacOS() ? Hotkeys.ToGesture(keys)?.ToString() ?? keys.ToText()
            : UpstreamGestureText.Format(keys);
}
