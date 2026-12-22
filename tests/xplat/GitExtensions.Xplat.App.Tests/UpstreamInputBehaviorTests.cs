using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
    public void A_menu_item_should_show_its_shortcut_and_a_second_way_to_run_it()
    {
        MenuItem withKey = new() { Header = "First", InputGesture = new KeyGesture(Key.Delete) };
        MenuItem withBoth = new() { Header = "Second", InputGesture = new KeyGesture(Key.F5) };
        UpstreamGestureText.SetAlso(withBoth, "Alt+LButton");
        MenuItem onlyOther = new() { Header = "Third" };
        UpstreamGestureText.SetAlso(onlyOther, "Alt+LButton");
        Window window = new() { Content = new StackPanel { Children = { withKey, withBoth, onlyOther } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        ShortcutText(withKey).Should().Be("Del");
        ShortcutText(withBoth).Should().Be("F5, Alt+LButton");
        ShortcutText(onlyOther).Should().Be("Alt+LButton");
        window.Close();
        return;

        static string? ShortcutText(MenuItem item)
            => item.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_InputGestureText").Text;
    }

    [AvaloniaTest]
    public void A_buttons_picture_should_be_at_its_left_edge_and_the_text_in_the_middle()
    {
        Border picture = new() { Width = 16, Height = 16 };
        Border text = new() { Width = 50, Height = 16 };
        Button button = new() { Width = 200, Padding = new Thickness(4), Content = new IconTextPanel { Children = { picture, text } } };
        Window window = new() { Content = new StackPanel { Children = { button } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        picture.TranslatePoint(default, button)!.Value.X.Should().BeLessThan(8);
        (text.TranslatePoint(default, button)!.Value.X + (text.Width / 2)).Should().BeApproximately(button.Width / 2, 1);

        button.Width = 80;
        Dispatcher.UIThread.RunJobs();

        text.TranslatePoint(default, button)!.Value.X.Should()
            .BeGreaterThanOrEqualTo(picture.TranslatePoint(default, button)!.Value.X + picture.Width, "a narrow button's text is beside the picture, never over it");
        window.Close();
    }

    [AvaloniaTest]
    public void A_trees_levels_should_be_indented_by_the_trees_indent()
    {
        TreeViewItem child = new() { Header = "child" };
        TreeViewItem root = new() { Header = "root", IsExpanded = true, Items = { child } };
        TreeView tree = new() { Items = { root } };
        TreeLines.SetIndent(tree, 14);
        Window window = new() { Content = tree };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        (LinesOf(child).Bounds.Width - LinesOf(root).Bounds.Width).Should().Be(14);
        window.Close();
        return;

        static TreeLines LinesOf(TreeViewItem item)
            => item.GetVisualDescendants().OfType<TreeLines>().First(lines => lines.TemplatedParent == item);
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
