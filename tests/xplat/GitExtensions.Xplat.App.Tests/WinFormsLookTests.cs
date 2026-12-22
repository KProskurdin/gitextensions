using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using GitExtensions.Xplat.Core.Operations;
using GitExtUtils.GitUI.Theming;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class WinFormsLookTests
{
    [AvaloniaTest]
    public void The_branches_of_a_commit_should_be_light_on_dark_in_the_dark_theme_and_dark_on_light_in_the_light_one()
    {
        ThemeId theme = TestAppBuilder.Preferences.Theme;
        try
        {
            (Color back, Color text) = BranchColors(ThemeId.DefaultLight);
            back.Should().Be(Colors.LightSalmon);
            Brightness(text).Should().BeLessThan(Brightness(back));

            (back, text) = BranchColors(ThemeId.DefaultDark);
            Brightness(back).Should().BeLessThan(Brightness(Colors.LightSalmon));
            Brightness(text).Should().BeGreaterThan(Brightness(back));
        }
        finally
        {
            TestAppBuilder.Preferences.Theme = theme;
            ThemeApplier.Apply(TestAppBuilder.Preferences);
        }
    }

    [TestCase(200, true)]
    [TestCase(2, false)]
    [AvaloniaTest]
    public void A_list_should_keep_its_rows_beside_the_scroll_bar_only_while_it_scrolls(int rows, bool isKept)
    {
        ListBox list = new() { ItemsSource = Enumerable.Range(0, rows).ToList() };
        ScrollBarRoom.SetIsKept(list, true);
        Window window = new() { Width = 300, Height = 200, Content = list };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        (list.Padding.Right > 0).Should().Be(isKept);
        list.GetVisualDescendants().OfType<ListBoxItem>().First().Bounds.Width.Should().Be(list.Bounds.Width - list.Padding.Right);
        window.Close();
    }

    private static (Color Back, Color Text) BranchColors(ThemeId theme)
    {
        TestAppBuilder.Preferences.Theme = theme;
        ThemeApplier.Apply(TestAppBuilder.Preferences);
        CommitSummaryView view = new();
        view.Show(new CommitSummary("1234567", "Ann", "today", "Subject", Tags: "", Branches: "master"));
        Border border = view.FindControl<Border>("BranchesBorder")!;
        TextBlock text = view.FindControl<TextBlock>("BranchesText")!;
        return (((ISolidColorBrush)border.Background!).Color, ((ISolidColorBrush)text.Foreground!).Color);
    }

    private static int Brightness(Color color) => color.R + color.G + color.B;
}
