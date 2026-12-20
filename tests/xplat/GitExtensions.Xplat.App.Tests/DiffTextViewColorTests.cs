using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using AvaloniaEdit.Rendering;
using GitExtensions.Xplat.Core.Diff;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

// Upstream's editor draws the selection over a changed line's colors and colors the line numbers of added and removed lines.
internal sealed class DiffTextViewColorTests
{
    [AvaloniaTest]
    public void Git_colored_changes_leave_their_backgrounds_to_be_drawn_below_the_selection()
    {
        (Window window, DiffTextView lines) = ShowGitColoredChange();

        lines.Editor.SelectAll();
        Dispatcher.UIThread.RunJobs();

        lines.ItemsSource[1].Runs.Should().Contain(run => run.Background != null, "git colored the removed line's text");
        for (int number = 1; number <= lines.ItemsSource.Count; number++)
        {
            VisualLine line = lines.Editor.TextArea.TextView.GetOrConstructVisualLine(
                lines.Editor.Document.GetLineByNumber(number));
            line.Elements.Should().AllSatisfy(element => element.TextRunProperties.BackgroundBrush.Should().BeNull(
                "a text run's background is drawn with the text, over the selection"));
        }

        lines.Editor.TextArea.TextView.BackgroundRenderers.Select(renderer => renderer.GetType().Name)
            .Should().Contain("RunBackgrounds");
        window.Close();
    }

    [AvaloniaTest]
    public void Git_colored_lines_keep_their_kind_for_the_line_numbers_colors()
    {
        (Window window, DiffTextView lines) = ShowGitColoredChange();

        lines.ItemsSource.Select(item => item.Kind).Should()
            .Equal(DiffLineKind.Hunk, DiffLineKind.Removed, DiffLineKind.Added, DiffLineKind.Context);
        lines.ItemsSource[1].Background.Should().BeNull("git's colors are in the line's parts");
        window.Close();
    }

    [AvaloniaTest]
    public void The_line_numbers_get_their_width_when_the_lines_come_after_the_window_was_shown()
    {
        (Window window, DiffTextView lines) = ShowGitColoredChange();
        double widthOfOneDigit = lines.NumbersWidth;

        // The layout rounds the width up to whole pixels.
        Margin().Bounds.Width.Should().BeApproximately(widthOfOneDigit, 1).And.BeGreaterThan(lines.FontSize);

        lines.ItemsSource = [.. lines.ItemsSource.Select(item => item with { NewNumber = "12345" })];
        Dispatcher.UIThread.RunJobs();

        lines.NumbersWidth.Should().BeGreaterThan(widthOfOneDigit);
        Margin().Bounds.Width.Should().BeApproximately(lines.NumbersWidth, 1, "the same text with longer numbers needs more room");
        window.Close();
        return;

        Control Margin() => lines.Editor.TextArea.LeftMargins.Single(margin => margin.GetType().Name == "NumberMargin");
    }

    [AvaloniaTest]
    public void The_caret_after_a_bracket_boxes_it_and_its_match_as_upstreams_editor()
    {
        (Window window, DiffTextView lines) = ShowGitColoredChange();
        string text = lines.Editor.Text;

        lines.Editor.CaretOffset = text.IndexOf('(') + 1;
        Dispatcher.UIThread.RunJobs();

        lines.MatchingBrackets.Should().Be((text.IndexOf('('), text.IndexOf(')')));
        lines.Editor.TextArea.TextView.BackgroundRenderers.Select(renderer => renderer.GetType().Name)
            .Should().Contain("BracketBoxes");

        lines.Editor.CaretOffset = text.IndexOf('(');
        Dispatcher.UIThread.RunJobs();

        lines.MatchingBrackets.Should().BeNull("only the character before the caret counts");
        window.Close();
    }

    private static (Window Window, DiffTextView Lines) ShowGitColoredChange()
    {
        DiffView diff = new();
        Window window = new() { Content = diff, Width = 900, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        diff.ShowDiffLines("keymap.c",
        [
            new DiffLine("@@ -1,2 +1,2 @@", DiffLineKind.Hunk),
            new DiffLine("-    unregister_mods(KC_LALT);", DiffLineKind.Removed, OldNumber: 1)
            {
                ColorRuns = [new DiffColorRun(0, 29, System.Drawing.Color.DarkRed, System.Drawing.Color.MistyRose)],
            },
            new DiffLine("+     unregister_mods(KC_LALT);", DiffLineKind.Added, NewNumber: 1)
            {
                ColorRuns =
                [
                    new DiffColorRun(0, 1, System.Drawing.Color.DarkGreen, System.Drawing.Color.Honeydew),
                    new DiffColorRun(1, 1, System.Drawing.Color.DarkGreen, System.Drawing.Color.LightGreen),
                    new DiffColorRun(2, 28, System.Drawing.Color.DarkGreen, System.Drawing.Color.Honeydew),
                ],
            },
            new DiffLine(" return false;", DiffLineKind.Context, OldNumber: 2, NewNumber: 2),
        ]);
        Dispatcher.UIThread.RunJobs();
        return (window, diff.FindControl<DiffTextView>("DiffList")!);
    }
}
