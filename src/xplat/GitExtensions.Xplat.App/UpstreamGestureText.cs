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

    // An item without a shortcut needs less room at its end; App.axaml sets it.
    private const string NoTextClass = "none";

    /// <summary>
    ///  A second way to run the item, shown after its shortcut (upstream's "Alt+LButton").
    /// </summary>
    public static readonly AttachedProperty<string?> AlsoProperty =
        AvaloniaProperty.RegisterAttached<MenuItem, string?>("Also", typeof(UpstreamGestureText));

    private static readonly ConditionalWeakTable<MenuItem, TextBlock> _parts = [];
    private static bool _registered;

    public static string? GetAlso(MenuItem item) => item.GetValue(AlsoProperty);

    public static void SetAlso(MenuItem item, string? value) => item.SetValue(AlsoProperty, value);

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
            || !Enum.TryParse(gesture.Key.ToString(), ignoreCase: true, out WinFormsKeys keys))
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
        string? upstream = Format(item.InputGesture);
        if (GetAlso(item) is { } also)
        {
            text.Text = string.IsNullOrEmpty(upstream) ? also : $"{upstream}, {also}";
        }
        else if (upstream is not null)
        {
            text.Text = upstream;
        }
        else
        {
            text.ClearValue(TextBlock.TextProperty);
        }

        text.Classes.Set(NoTextClass, string.IsNullOrEmpty(text.Text));
    }
}
