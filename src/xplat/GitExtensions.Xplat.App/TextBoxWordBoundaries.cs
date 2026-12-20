using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using GitExtensions.Xplat.Core.Presentation;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>EnableProperWordBoundaries</c> (78e16775d) for every text box of the app, those of editable combo boxes
///  included: the word key (Ctrl, Option on macOS) with Left or Right, with Shift to select, moves by
///  <see cref="WordBoundaries"/>, a double click selects the word under the pointer and a triple click the whole text.
///  Password boxes are left alone, as upstream leaves its masked ones. Upstream leaves out its commit message editor, whose
///  rich edit control already breaks words so; here it is a text box like the others and gets the same rule.
/// </summary>
internal static class TextBoxWordBoundaries
{
    private const int WordSelectClicks = 2;
    private const int SelectAllClicks = 3;

    private static bool _registered;

    /// <summary>
    ///  Adds the behavior to all text boxes; once per process.
    /// </summary>
    public static void Register()
    {
        if (_registered)
        {
            return;
        }

        _registered = true;

        // On the window, before the text box's own handling, which takes these keys and clicks on the way in already.
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>(OnKeyDown, RoutingStrategies.Tunnel);
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>(OnPointerPressed, RoutingStrategies.Tunnel);
    }

    private static TextBox? TextBoxOf(RoutedEventArgs e)
        => (e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true);

    private static void OnKeyDown(TopLevel window, KeyEventArgs e)
    {
        KeyModifiers word = Application.Current?.PlatformSettings?.HotkeyConfiguration.WholeWordTextActionModifiers
                            ?? KeyModifiers.Control;
        if (e.Handled || e.Key is not (Key.Left or Key.Right) || (e.KeyModifiers & ~KeyModifiers.Shift) != word
            || TextBoxOf(e) is not { PasswordChar: '\0' } box)
        {
            return;
        }

        string text = box.Text ?? "";
        bool left = e.Key == Key.Left;

        // A selection runs from its fixed start to its moving end, and the caret index stays behind until it collapses;
        // without one the caret index is the caret.
        int start = Math.Clamp(box.SelectionStart, 0, text.Length);
        int end = Math.Clamp(box.SelectionEnd, 0, text.Length);
        (int anchor, int caret) = start != end ? (start, end) : (Math.Clamp(box.CaretIndex, 0, text.Length), Math.Clamp(box.CaretIndex, 0, text.Length));
        if ((e.KeyModifiers & KeyModifiers.Shift) != KeyModifiers.None)
        {
            int target = left ? WordBoundaries.Previous(text, caret) : WordBoundaries.Next(text, caret);
            if (target == anchor)
            {
                box.CaretIndex = target;
            }

            box.SelectionStart = anchor;
            box.SelectionEnd = target;
        }
        else
        {
            // Upstream moves from the selection's end whichever its direction and the key; setting the caret index
            // collapses the selection onto it.
            int from = Math.Max(anchor, caret);
            box.CaretIndex = left ? WordBoundaries.Previous(text, from) : WordBoundaries.Next(text, from);
            box.SelectionStart = box.SelectionEnd = box.CaretIndex;
        }

        e.Handled = true;
    }

    private static void OnPointerPressed(TopLevel window, PointerPressedEventArgs e)
    {
        if (e.Handled || e.ClickCount < WordSelectClicks || TextBoxOf(e) is not { PasswordChar: '\0' } box
            || !e.GetCurrentPoint(box).Properties.IsLeftButtonPressed)
        {
            return;
        }

        string text = box.Text ?? "";
        if (e.ClickCount >= SelectAllClicks)
        {
            box.SelectAll();
        }
        else if (box.FindDescendantOfType<TextPresenter>() is { } presenter)
        {
            int index = presenter.TextLayout.HitTestPoint(e.GetPosition(presenter)).CharacterHit.FirstCharacterIndex;
            (int start, int end) = WordBoundaries.WordAt(text, index);
            box.SelectionStart = start;
            box.SelectionEnd = end;
        }
        else
        {
            return;
        }

        e.Handled = true;
    }
}
