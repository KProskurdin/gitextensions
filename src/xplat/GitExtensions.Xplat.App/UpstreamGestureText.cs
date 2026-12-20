using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using ResourceManager.Hotkey;
using WinFormsKeys = System.Windows.Forms.Keys;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's shortcut text on menu items (<c>ShortcutKeyDisplayString</c>, from <see cref="KeysExtensions.ToText"/>):
///  "Ctrl+Down" and "Ctrl+OemPeriod" where Avalonia's platform text says "Ctrl+Down Arrow" and "Ctrl+." (decided with the
///  user 2026-12-03). A gesture with the macOS command key keeps the platform's text, which upstream has no name for.
/// </summary>
public static class UpstreamGestureText
{
    // The part of Fluent's MenuItem template that shows InputGesture.
    private const string GestureTextPart = "PART_InputGestureText";

    private static readonly ConditionalWeakTable<MenuItem, TextBlock> _parts = [];
    private static bool _registered;

    /// <summary>
    ///  Shows upstream's text on every menu item from now on; the app calls it once at startup.
    /// </summary>
    public static void Register()
    {
        // The headless tests start the app again for each test; one handler is enough.
        if (_registered)
        {
            return;
        }

        _registered = true;

        // A local value wins over the template's binding to InputGesture, so the text follows the gesture here.
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<MenuItem>((item, e) =>
        {
            if (e.NameScope.Find<TextBlock>(GestureTextPart) is { } text)
            {
                _parts.AddOrUpdate(item, text);
                Show(item, text);
            }
        });
        MenuItem.InputGestureProperty.Changed.AddClassHandler<MenuItem>((item, _) =>
        {
            if (_parts.TryGetValue(item, out TextBlock? text))
            {
                Show(item, text);
            }
        });
    }

    /// <summary>
    ///  Upstream's text of <paramref name="gesture"/>, or null when it is none or has a key WinForms has no name for.
    /// </summary>
    public static string? Format(KeyGesture? gesture)
    {
        if (gesture is null || gesture.KeyModifiers.HasFlag(KeyModifiers.Meta)
            || !Enum.TryParse(gesture.Key.ToString(), ignoreCase: false, out WinFormsKeys keys))
        {
            return null;
        }

        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            keys |= WinFormsKeys.Control;
        }

        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            keys |= WinFormsKeys.Shift;
        }

        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            keys |= WinFormsKeys.Alt;
        }

        return Format(keys);
    }

    /// <summary>
    ///  Upstream's text of <paramref name="keys"/>.
    /// </summary>
    public static string Format(WinFormsKeys keys)
    {
        // Two names of one key: .NET's WinForms prints the first, the shim's keys the second.
        return keys.ToText().Replace(nameof(WinFormsKeys.Oem102), nameof(WinFormsKeys.OemBackslash), StringComparison.Ordinal);
    }

    private static void Show(MenuItem item, TextBlock text)
    {
        if (Format(item.InputGesture) is { } upstream)
        {
            text.Text = upstream;
        }
        else
        {
            text.ClearValue(TextBlock.TextProperty);
        }
    }
}
