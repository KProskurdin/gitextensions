using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Threading;
using GitCommands;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

// The lines around the panels a splitter divides: upstream's OtherColors.PanelBorderColor. Without them the white panels of
// the light theme run into each other.
internal sealed class PanelFrameTests
{
    private static readonly Color _panelBorder = Color.FromRgb(224, 224, 224);

    [AvaloniaTest]
    public void The_browse_windows_panels_have_upstreams_line_around_them()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();

        foreach (string name in (string[])["LeftPanel", "RevisionGridContainer", "RevisionInfoHost"])
        {
            ShouldBeFramed(window.FindControl<Border>(name)!);
        }

        window.Close();
    }

    [AvaloniaTest]
    public void The_commit_windows_four_panels_have_upstreams_line_around_them()
    {
        using TestRepository repo = new();
        MainWindow main = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        main.Show();
        main.OpenRepository(repo.Path);
        Button button = main.FindControl<Button>("CommitDialogButton")!;
        WaitUntil(() => !main.IsBusy && button.IsEnabled);
        UiClicks.Raise(button, Button.ClickEvent);
        WaitUntil(() => main.OwnedWindows.OfType<CommitWindow>().Any());
        CommitWindow window = main.OwnedWindows.OfType<CommitWindow>().Single();
        Border[] panels =
        [
            .. new[] { "SplitLeftGrid", "SplitRightGrid" }
                .SelectMany(name => window.FindControl<Grid>(name)!.Children.OfType<Border>())
        ];

        panels.Should().HaveCount(4);
        foreach (Border panel in panels)
        {
            ShouldBeFramed(panel);
        }

        window.Close();
        main.Close();
    }

    private static void WaitUntil(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("Timed out waiting for the UI");
            }

            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }
    }

    private static void ShouldBeFramed(Border panel)
    {
        panel.BorderThickness.Should().Be(new Avalonia.Thickness(1));
        panel.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(_panelBorder, panel.Name);
    }
}
