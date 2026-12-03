using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class UpstreamInputBehaviorTests
{
    [TestCase(Key.Down, KeyModifiers.Control, "Ctrl+Down")]
    [TestCase(Key.OemPeriod, KeyModifiers.Control, "Ctrl+OemPeriod")]
    [TestCase(Key.F5, KeyModifiers.None, "F5")]
    [TestCase(Key.B, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl+Shift+B")]
    public void Format_should_write_a_gesture_as_upstreams_shortcut_text(Key key, KeyModifiers modifiers, string expected)
        => UpstreamGestureText.Format(new KeyGesture(key, modifiers)).Should().Be(expected);

    [Test]
    public void Format_should_leave_the_command_key_and_no_gesture_to_the_platform()
    {
        UpstreamGestureText.Format(new KeyGesture(Key.B, KeyModifiers.Meta)).Should().BeNull();
        UpstreamGestureText.Format(null).Should().BeNull();
    }

    [AvaloniaTest]
    public void A_text_box_focused_from_the_keyboard_selects_its_text_and_a_click_does_not()
    {
        TextBox first = new() { Text = "feature/x" };
        TextBox second = new() { Text = "other" };
        TextBox multiline = new() { Text = "a\nb", AcceptsReturn = true };
        Window window = new() { Content = new StackPanel { Children = { first, second, multiline } } };
        window.Show();

        first.Focus(NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();
        (first.SelectionStart, first.SelectionEnd).Should().Be((0, "feature/x".Length));

        second.Focus(NavigationMethod.Pointer);
        Dispatcher.UIThread.RunJobs();
        second.SelectedText.Should().BeEmpty("a click puts the caret where it lands, as in WinForms");

        multiline.Focus(NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();
        multiline.SelectedText.Should().BeEmpty("WinForms selects only a one-line box's text");
        window.Close();
    }
}
