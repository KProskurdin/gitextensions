using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  What upstream's windows have focused, selected or filled in when they open.
/// </summary>
internal sealed class UpstreamOpeningStateTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    [AvaloniaTest]
    public void The_branch_list_of_the_delete_branch_window_has_the_focus_with_its_text_selected()
    {
        DeleteBranchWindow window = new(["main", "topic"], "main", ["topic"], delete: null);
        window.Show();

        ShouldHaveSelectedText(window, "Branches", "topic");
    }

    [AvaloniaTest]
    public void The_tag_list_of_the_delete_tag_window_has_the_focus_with_its_text_selected()
    {
        DeleteTagWindow window = new("v1", ["v1", "v2"], ["origin"], "origin", delete: null);
        window.Show();

        ShouldHaveSelectedText(window, "Tags", "v1");
    }

    [AvaloniaTest]
    public void The_pull_windows_url_box_shows_the_chosen_remotes_address()
    {
        PullWindow pull = new(
            new PullDialog(["origin", "upstream"], "main", GitPullAction.None, GitPullAction.Merge, null, "origin"),
            TestAppBuilder.Preferences, "C:/repo/", [], ["main"], isShallow: false,
            new PullWindowGit(_ => Task.FromResult<string?>("origin"), (_, _, _) => Task.FromResult(false),
                RemoteUrlOf: remote => $"https://example.com/{remote}.git"));
        pull.Show();

        ComboBox url = Find<ComboBox>(pull, "UrlBox");
        WaitUntil(() => url.Text == "https://example.com/origin.git");
        Find<ComboBox>(pull, "RemotesBox").SelectedItem = "upstream";
        WaitUntil(() => url.Text == "https://example.com/upstream.git");
        pull.Close();
    }

    [AvaloniaTest]
    public void A_tool_tip_closes_when_another_window_opens()
    {
        Button button = new() { Content = "Button" };
        ToolTip.SetTip(button, "Tip");
        Window window = new() { Content = button };
        window.Show();
        ToolTip.SetIsOpen(button, true);

        Window other = new();
        other.Show();

        ToolTip.GetIsOpen(button).Should().BeFalse();
        other.Close();
        window.Close();
    }

    private static void ShouldHaveSelectedText(Window window, string list, string text)
    {
        Dispatcher.UIThread.RunJobs();
        Find<ComboBox>(window, list).IsKeyboardFocusWithin.Should().BeTrue();
        window.FocusManager!.GetFocusedElement().Should().BeOfType<TextBox>("typing goes to the box")
            .Which.SelectedText.Should().Be(text);
        window.Close();
    }

    private static T Find<T>(Window window, string name) where T : Control
        => window.FindControl<T>(name) ?? throw new InvalidOperationException($"Control {name} not found");

    private static void WaitUntil(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow + _timeout;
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
}
