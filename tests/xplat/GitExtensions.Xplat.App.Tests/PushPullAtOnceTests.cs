using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  Upstream's pushes and pulls that run without their dialog (<c>PushAndShowDialogWhenFailed</c>,
///  <c>PullAndShowDialogWhenFailed</c>), with real git: they follow the dialog's rules, and the dialog shows when they stop.
/// </summary>
internal sealed class PushPullAtOnceTests
{
    private const string LocalName = "mine";
    private const string RemoteName = "feature/export";

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private TestRepository _repo = null!;
    private string _remote = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = new TestRepository();
        _remote = Path.Combine(Path.GetTempPath(), "xplat-remote-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_remote);
        GitProcess.Run(_remote, "init", "--bare", "-q");
        _repo.Run("remote", "add", "origin", _remote);
        TestAppBuilder.Preferences.ResetConfirmations();
        TestAppBuilder.Preferences.AutoStash = false;
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Preferences.ResetConfirmations();
        GitProcess.DeleteFolder(_remote);
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void A_push_at_once_goes_to_the_tracked_branch_of_another_name()
    {
        TrackBranchOfAnotherName();
        _repo.Run("commit", "-q", "--allow-empty", "-m", "next");
        MainWindow window = OpenWindow();

        UiClicks.Press(window, BrowseCommand.QuickPush);

        WaitUntil(() => window.Toolbar.OperationStatusText == "Pushed");
        window.OwnedWindows.OfType<ConfirmWindow>().Should().BeEmpty("the remote has the branch");
        RemoteBranches().Should().Equal(RemoteName);
        GitProcess.Run(_remote, "log", "-1", "--format=%s", RemoteName).Trim().Should().Be("next");
        _repo.Run("config", $"branch.{LocalName}.merge").Trim().Should().Be($"refs/heads/{RemoteName}");
        window.Close();
    }

    [AvaloniaTest]
    public void Commit_and_push_goes_to_the_tracked_branch_of_another_name()
    {
        TrackBranchOfAnotherName();
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        _repo.Run("add", "new.txt");
        MainWindow window = OpenWindow();
        Click(window, "CommitDialogButton");
        CommitWindow commit = WaitForOwned<CommitWindow>(window);
        WaitUntil(() => Find<Button>(commit, "CommitAndPushButton").IsEnabled);
        Find<TextBox>(commit, "CommitMessageBox").Text = "from the commit window";

        Click(commit, "CommitAndPushButton");

        WaitUntil(() => window.Toolbar.OperationStatusText == "Pushed");
        RemoteBranches().Should().Equal(RemoteName);
        GitProcess.Run(_remote, "log", "-1", "--format=%s", RemoteName).Trim().Should().Be("from the commit window");
        window.Close();
    }

    [AvaloniaTest]
    public void A_push_at_once_that_is_stopped_shows_the_push_dialog()
    {
        MainWindow window = OpenWindow();

        UiClicks.Press(window, BrowseCommand.QuickPush);
        Click(WaitForOwned<ConfirmWindow>(window), "CancelButton");

        PushWindow dialog = WaitForOwned<PushWindow>(window);
        RemoteBranches().Should().BeEmpty();
        dialog.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void The_toolbars_push_opens_the_push_dialog_which_stays_open_after_a_failed_push()
    {
        TrackBranchOfAnotherName();
        MainWindow window = OpenWindow();
        GitProcess.DeleteFolder(_remote);

        Click(window, "PushButton");
        PushWindow dialog = WaitForOwned<PushWindow>(window);
        Click(dialog, "PushButton");

        ProcessWindow process = WaitForOwned<ProcessWindow>(dialog);
        WaitUntil(() => process.ViewModel.StateImage == "StatusBadgeError" && !window.IsBusy);
        ErrorsOver(window).Should().BeEmpty("the process window says what went wrong");
        process.Close();
        dialog.IsVisible.Should().BeTrue("the push can be changed and tried again");
        dialog.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void A_pull_at_once_takes_the_tracked_branch_of_another_name_and_the_new_tags()
    {
        TrackBranchOfAnotherName();
        CommitOnRemote("theirs", tag: "v2");
        MainWindow window = OpenWindow();

        Click(window, "PullMergeMenuItem");

        WaitUntil(() => window.Toolbar.OperationStatusText == "Pulled");
        _repo.Run("log", "-1", "--format=%s").Trim().Should().Be("theirs");
        _repo.Run("tag", "--list").Trim().Should().Be("v2");
        window.Close();
    }

    [AvaloniaTest]
    public void On_a_detached_head_a_fetch_runs_and_a_pull_asks_first()
    {
        TrackBranchOfAnotherName();
        _repo.Run("checkout", "-q", "--detach");
        CommitOnRemote("theirs", tag: "v2");
        MainWindow window = OpenWindow();

        Click(window, "PullFetchMenuItem");
        WaitUntil(() => window.Toolbar.OperationStatusText == "Fetched");
        _repo.Run("tag", "--list").Trim().Should().Be("v2");
        WaitUntil(() => !window.IsBusy);

        Click(window, "PullMergeMenuItem");
        MessageBoxWindow question = WaitForOwned<MessageBoxWindow>(window);
        question.Title.Should().Be(PullDialog.NotOnBranchCaption);
        question.Close();
        Dispatcher.UIThread.RunJobs();
        window.OwnedWindows.OfType<PullWindow>().Should().BeEmpty("upstream's Cancel ends the pull");
        window.Close();
    }

    private void TrackBranchOfAnotherName()
    {
        _repo.Run("checkout", "-q", "-b", LocalName);
        _repo.Run("push", "-q", "-u", "origin", $"{LocalName}:{RemoteName}");
    }

    // A commit on the remote branch, with a tag on it, as someone else would push them.
    private void CommitOnRemote(string message, string tag)
    {
        string tree = GitProcess.Run(_remote, "rev-parse", $"{RemoteName}^{{tree}}").Trim();
        string commit = GitProcess.Run(_remote, "-c", "user.name=Other", "-c", "user.email=other@example.com",
            "commit-tree", tree, "-p", RemoteName, "-m", message).Trim();
        GitProcess.Run(_remote, "update-ref", $"refs/heads/{RemoteName}", commit);
        GitProcess.Run(_remote, "tag", tag, commit);
    }

    private string[] RemoteBranches()
        => GitProcess.Run(_remote, "for-each-ref", "--format=%(refname:short)", "refs/heads")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private MainWindow OpenWindow()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        return window;
    }

    // An error opens over the active window, so every window is searched.
    private static IEnumerable<ErrorWindow> ErrorsOver(Window window)
        => window.OwnedWindows.SelectMany(owned => owned is ErrorWindow error ? [error] : ErrorsOver(owned));

    private static T WaitForOwned<T>(Window owner) where T : Window
    {
        WaitUntil(() => owner.OwnedWindows.OfType<T>().Any());
        return owner.OwnedWindows.OfType<T>().Single();
    }

    private static void Click(Window window, string name) => UiClicks.Click(Find<Control>(window, name));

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
