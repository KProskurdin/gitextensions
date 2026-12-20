using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class TextBoxWordBoundariesTests
{
    [AvaloniaTest]
    public void The_word_key_with_left_and_right_stops_at_upstreams_punctuation_in_any_text_box()
    {
        (Window window, TextBox box) = Show("src/app:file.cs (x) foo_bar a+b  end");
        box.SelectionStart = box.SelectionEnd = 0;

        Stops(window, box, Key.Right, 13).Should().Equal(3, 4, 7, 8, 12, 13, 16, 17, 18, 20, 28, 33, 36);
        Stops(window, box, Key.Left, 13).Should().Equal(33, 28, 20, 18, 17, 16, 13, 12, 8, 7, 4, 3, 0);
        window.Close();
    }

    [AvaloniaTest]
    public void With_shift_the_selection_keeps_its_fixed_end_and_without_it_the_caret_leaves_from_the_selections_end()
    {
        (Window window, TextBox box) = Show("foo/bar");
        box.SelectAll();

        Press(window, Key.Left, RawInputModifiers.Shift);

        (box.SelectionStart, box.SelectionEnd).Should().Be((0, 4), "upstream's SelectAll_then_CtrlShiftLeft_shrinks_the_selection");
        Press(window, Key.Left, RawInputModifiers.Shift);
        (box.SelectionStart, box.SelectionEnd).Should().Be((0, 3));

        box.Text = "foo bar baz";
        box.SelectionStart = box.SelectionEnd = box.CaretIndex = 7;
        Press(window, Key.Left, RawInputModifiers.Shift);
        (box.SelectionStart, box.SelectionEnd).Should().Be((7, 4));
        Press(window, Key.Left, RawInputModifiers.Shift);
        (box.SelectionStart, box.SelectionEnd).Should().Be((7, 0), "the selection grows from its fixed end");
        Press(window, Key.Right, RawInputModifiers.Shift);
        (box.SelectionStart, box.SelectionEnd).Should().Be((7, 4));
        Press(window, Key.Right);
        (box.SelectionStart, box.SelectionEnd, box.CaretIndex).Should().Be((8, 8, 8),
            "upstream moves from the end of a backward selection");
        window.Close();
    }

    [AvaloniaTest]
    public void A_triple_click_selects_the_whole_text_and_a_password_box_keeps_its_own_keys()
    {
        (Window window, TextBox box) = Show("src/app:file.cs");
        Point point = box.TranslatePoint(new Point(10, box.Bounds.Height / 2), window)!.Value;

        for (int click = 0; click < 3; click++)
        {
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
        }

        Dispatcher.UIThread.RunJobs();
        (box.SelectionStart, box.SelectionEnd).Should().Be((0, 15));

        box.PasswordChar = '*';
        box.SelectionStart = box.SelectionEnd = 0;
        Press(window, Key.Right);
        box.CaretIndex.Should().NotBe(3, "upstream leaves masked boxes alone");
        window.Close();
    }

    private static (Window Window, TextBox Box) Show(string text)
    {
        TextBox box = new() { Text = text };
        Window window = new() { Content = box, Width = 600, Height = 100 };
        window.Show();
        box.Focus();
        Dispatcher.UIThread.RunJobs();
        return (window, box);
    }

    private static List<int> Stops(Window window, TextBox box, Key key, int count)
    {
        List<int> stops = [];
        for (int i = 0; i < count; i++)
        {
            Press(window, key);
            stops.Add(box.CaretIndex);
        }

        return stops;
    }

    // The key with the platform's word modifier (Ctrl, Option on macOS) and any other given.
    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        RawInputModifiers word = Application.Current!.PlatformSettings!.HotkeyConfiguration.WholeWordTextActionModifiers
                                 == KeyModifiers.Alt
            ? RawInputModifiers.Alt
            : RawInputModifiers.Control;
        PhysicalKey physical = key == Key.Left ? PhysicalKey.ArrowLeft : PhysicalKey.ArrowRight;
        window.KeyPress(key, word | modifiers, physical, null);
        window.KeyRelease(key, word | modifiers, physical, null);
        Dispatcher.UIThread.RunJobs();
    }
}
