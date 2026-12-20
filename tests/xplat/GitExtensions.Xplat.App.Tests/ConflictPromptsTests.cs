using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Scripts;
using GitExtensions.Xplat.Core.Settings;
using GitUI.ScriptsEngine;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  Pulls and stashes of the browse window that stop on conflicts: upstream's question and windows instead of an error,
///  with real git.
/// </summary>
internal sealed class ConflictPromptsTests
{
    private const string AfterPullTag = "after-pull";
    private const string EventsKey = "xplat.events";

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);
    private static readonly string[] _pullEvents = ["BeforePull", "BeforeFetch", "AfterFetch", "AfterPull"];

    private TestRepository _repo = null!;
    private string _remote = null!;
    private string _other = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = new TestRepository();
        ConfigurePullAndMergeTool(_repo.Path);
        _remote = Path.Combine(Path.GetTempPath(), "xplat-remote-" + Guid.NewGuid().ToString("N"));
        _other = Path.Combine(Path.GetTempPath(), "xplat-other-" + Guid.NewGuid().ToString("N"));
        TestAppBuilder.Preferences.ResetConfirmations();
        TestAppBuilder.Preferences.AutoStash = false;
        TestAppBuilder.Preferences.AutoPullOnPushRejectedAction = null;
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Scripts.Save([]);
        TestAppBuilder.Preferences.ResetConfirmations();
        TestAppBuilder.Preferences.AutoStash = false;
        TestAppBuilder.Preferences.AutoPullOnPushRejectedAction = null;
        GitProcess.DeleteFolder(_remote);
        GitProcess.DeleteFolder(_other);
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void A_merge_pull_with_conflicts_asks_then_opens_the_conflicts_window_and_runs_the_scripts_after_it()
    {
        MakeConflictingRemote(_repo);
        TagAfterPull();
        MainWindow window = OpenWindow();

        Click(window, "PullMergeMenuItem");

        ConfirmWindow question = WaitForPrompt<ConfirmWindow>(window);
        question.Title.Should().Be(Confirmations.ResolveConflictsCaption);
        Find<TextBlock>(question, "MessageText").Text.Should().Be(Confirmations.ResolveConflictsQuestion);
        ErrorsOver(window).Should().BeEmpty();
        WaitUntil(() => Find<Border>(window, "StateBanner").IsVisible);
        _repo.Run("tag", "--list").Should().BeEmpty("the scripts wait for the conflicts windows, as upstream's");

        Click(question, "ConfirmButton");
        ConflictsWindow conflicts = WaitForPrompt<ConflictsWindow>(window);
        WaitUntil(() => conflicts.ConflictsLoaded.IsCompleted);
        conflicts.Conflicts.Select(conflict => conflict.Filename).Should().Equal("a.txt");
        conflicts.Close();

        WaitUntil(() => _repo.Run("tag", "--list").Contains(AfterPullTag, StringComparison.Ordinal));
        ErrorsOver(window).Should().BeEmpty();
        window.Close();
    }

    [AvaloniaTest]
    public void A_merge_pull_with_conflicts_answered_with_No_leaves_them_and_shows_the_fetched_commit()
    {
        MakeConflictingRemote(_repo);
        MainWindow window = OpenWindow();

        Click(window, "PullMergeMenuItem");
        Click(WaitForPrompt<ConfirmWindow>(window), "CancelButton");

        WaitUntil(() => Find<ListBox>(window, "CommitList").Items.OfType<CommitListItem>()
            .Any(item => item.Row.Subject == "theirs"));
        window.OwnedWindows.OfType<ConflictsWindow>().Should().BeEmpty();
        ErrorsOver(window).Should().BeEmpty();
        _repo.Run("ls-files", "--unmerged").Should().NotBeEmpty();
        window.Close();
    }

    [AvaloniaTest]
    public void A_merge_pull_with_conflicts_opens_the_conflicts_window_at_once_when_the_question_is_turned_off()
    {
        MakeConflictingRemote(_repo);
        TestAppBuilder.Preferences.SetAsks(Confirmation.ResolveConflicts, false);
        MainWindow window = OpenWindow();

        Click(window, "PullMergeMenuItem");

        WaitForPrompt<ConflictsWindow>(window).Close();
        window.OwnedWindows.OfType<ConfirmWindow>().Should().BeEmpty();
        window.Close();
    }

    [AvaloniaTest]
    public void A_rebase_pull_with_conflicts_opens_the_rebase_window_on_the_stopped_rebase()
    {
        MakeConflictingRemote(_repo);
        MainWindow window = OpenWindow();

        Click(window, "PullRebaseMenuItem");

        RebaseWindow rebase = WaitForPrompt<RebaseWindow>(window);
        WaitUntil(() => rebase.RebaseLoaded.IsCompleted);
        Find<Button>(rebase, "SolveConflictsButton").IsVisible.Should().BeTrue();
        ErrorsOver(window).Should().BeEmpty();
        window.OwnedWindows.OfType<ConfirmWindow>().Should().BeEmpty();
        rebase.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void A_pull_that_fails_without_conflicts_should_leave_the_process_window_with_gits_error()
    {
        MakeConflictingRemote(_repo);
        MainWindow window = OpenWindow();
        GitProcess.DeleteFolder(_remote);

        Click(window, "PullMergeMenuItem");

        ProcessWindow process = WaitForOwned<ProcessWindow>(window);
        WaitUntil(() => process.ViewModel.StateImage == "StatusBadgeError" && !window.IsBusy);
        Output(process).Should().Contain(line => line.StartsWith("fatal:", StringComparison.Ordinal));
        ErrorsOver(window).Should().BeEmpty("upstream's process dialog is all that tells of the failure");
        window.OwnedWindows.OfType<ConfirmWindow>().Should().BeEmpty();
        window.Close();
    }

    [AvaloniaTest]
    public void The_pull_after_a_rejected_push_asks_about_its_conflicts_and_does_not_push_again()
    {
        string branch = MakeConflictingRemote(_repo);
        TestAppBuilder.Preferences.AutoPullOnPushRejectedAction = GitPullAction.Merge;
        RecordPullEvents();
        MainWindow window = OpenWindow();

        PressQuickPush(window);
        Click(WaitForPrompt<ConfirmWindow>(window), "CancelButton");

        // As upstream's PushAndShowDialogWhenFailed, the push that did not go through leaves its dialog.
        WaitForOwned<PushWindow>(window).Close();
        WaitUntil(() => !window.IsBusy);
        ErrorsOver(window).Should().BeEmpty("the rejected push and the pull's conflicts are asked about instead");
        Events(_repo.Path).Should().Equal(_pullEvents, "the pull runs its scripts as any other");
        GitProcess.Run(_remote, "log", "-1", "--format=%s", branch).Trim().Should().Be("theirs");
        window.Close();
    }

    [AvaloniaTest]
    public void A_rejected_push_that_is_not_pulled_shows_only_the_question_and_gits_output()
    {
        MakeConflictingRemote(_repo);
        MainWindow window = OpenWindow();

        PressQuickPush(window);
        ProcessWindow process = WaitForOwned<ProcessWindow>(window);
        WaitForOwned<MessageBoxWindow>(process).Close();
        WaitUntil(() => process.OwnedWindows.Count == 0);

        ErrorsOver(window).Should().BeEmpty();
        process.IsVisible.Should().BeTrue();
        Output(process).Should().Contain(line => line.Contains("[rejected]", StringComparison.Ordinal));
        window.OwnedWindows.OfType<PushWindow>().Should().BeEmpty("the process window is closed first, as upstream's");

        process.Close();
        WaitForOwned<PushWindow>(window).Close();
        WaitUntil(() => !window.IsBusy);
        window.Close();
    }

    [AvaloniaTest]
    public void A_pull_runs_the_fetch_scripts_within_the_pull_scripts()
    {
        MakeConflictingRemote(_repo, commitOurs: false);
        RecordPullEvents();
        MainWindow window = OpenWindow();

        Click(window, "PullMergeMenuItem");

        WaitUntil(() => Events(_repo.Path).Count == _pullEvents.Length);
        Events(_repo.Path).Should().Equal(_pullEvents);
        window.Close();
    }

    [AvaloniaTest]
    public void The_left_panels_pull_runs_the_scripts()
    {
        string branch = MakeConflictingRemote(_repo, commitOurs: false);
        RecordPullEvents();
        MainWindow window = OpenWindow();

        Task<bool> pull = ((IRepoObjectWindow)window).PullBranchAsync(_repo.Path, "origin", branch, rebase: false);

        WaitUntil(() => pull.IsCompleted);
        Events(_repo.Path).Should().Equal(_pullEvents);
        window.Close();
    }

    [AvaloniaTest]
    public void Solving_a_stashs_conflicts_during_a_rebase_offers_to_continue_it()
    {
        StashConflictingChange();
        GitProcess.RunAllowingFailure(_repo.Path, "rebase", "--exec", "false", "HEAD~1").Should().NotBe(0);
        MainWindow window = OpenWindow();

        Click(window, "StashPopToolMenuItem");
        Click(WaitForPrompt<ConfirmWindow>(window), "ConfirmButton");
        ConflictsWindow conflicts = WaitForPrompt<ConflictsWindow>(window);
        WaitUntil(() => conflicts.ConflictsLoaded.IsCompleted);
        conflicts.Close();

        MessageBoxWindow question = WaitForOwned<MessageBoxWindow>(window);
        question.Title.Should().Be(Confirmations.MiddleOfRebaseCaption);
        question.GetLogicalDescendants().OfType<Button>().Single(button => button.Name == "YesButton")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        RebaseWindow rebase = WaitForPrompt<RebaseWindow>(window);
        WaitUntil(() => rebase.RebaseLoaded.IsCompleted);
        rebase.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void Solving_a_stashs_conflicts_during_a_patch_offers_to_continue_it()
    {
        StashConflictingChange();
        string patch = Path.Combine(_repo.Path, ".git", "stopped.patch");
        File.WriteAllText(patch,
            "From: Test <test@example.com>\nSubject: [PATCH] patch\n\n---\ndiff --git a/a.txt b/a.txt\n" +
            "--- a/a.txt\n+++ b/a.txt\n@@ -1 +1 @@\n-not there\n+patched\n-- \n2.0\n");
        GitProcess.RunAllowingFailure(_repo.Path, "am", patch).Should().NotBe(0);
        MainWindow window = OpenWindow();

        Click(window, "StashPopToolMenuItem");
        Click(WaitForPrompt<ConfirmWindow>(window), "ConfirmButton");
        ConflictsWindow conflicts = WaitForPrompt<ConflictsWindow>(window);
        WaitUntil(() => conflicts.ConflictsLoaded.IsCompleted);
        conflicts.Close();

        MessageBoxWindow question = WaitForOwned<MessageBoxWindow>(window);
        question.Title.Should().Be(Confirmations.MiddleOfPatchCaption);
        question.GetLogicalDescendants().OfType<Button>().Single(button => button.Name == "YesButton")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitForOwned<ApplyPatchWindow>(window).Close();
        window.Close();
    }

    [AvaloniaTest]
    public void Popping_a_stash_with_conflicts_offers_to_solve_them_and_keeps_the_stash()
    {
        StashConflictingChange();
        MainWindow window = OpenWindow();

        Click(window, "StashPopToolMenuItem");
        ProcessWindow process = WaitForOwned<ProcessWindow>(window);
        WaitUntil(() => process.ViewModel.StateImage == "StatusBadgeError");
        Output(process).Should()
            .Contain(line => line.StartsWith("CONFLICT", StringComparison.Ordinal), "git's output is shown as upstream's");
        window.OwnedWindows.OfType<ConfirmWindow>().Should().BeEmpty("the output is read first, as upstream's dialog is modal");
        ConfirmWindow question = WaitForPrompt<ConfirmWindow>(window);
        Click(question, "ConfirmButton");
        ConflictsWindow conflicts = WaitForPrompt<ConflictsWindow>(window);
        WaitUntil(() => conflicts.ConflictsLoaded.IsCompleted);
        conflicts.Conflicts.Select(conflict => conflict.Filename).Should().Equal("a.txt");
        conflicts.Close();

        ErrorsOver(window).Should().BeEmpty();
        _repo.Run("stash", "list").Should().NotBeEmpty();
        window.Close();
    }

    [AvaloniaTest]
    public void The_pop_after_an_auto_stash_pull_offers_to_solve_its_conflicts()
    {
        MakeConflictingRemote(_repo, commitOurs: false);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "local edit");
        TestAppBuilder.Preferences.AutoStash = true;
        TestAppBuilder.Preferences.AutoPopStashAfterPull = true;
        MainWindow window = OpenWindow();

        Click(window, "PullMergeMenuItem");

        Click(WaitForPrompt<ConfirmWindow>(window), "CancelButton");
        ErrorsOver(window).Should().BeEmpty();
        _repo.Run("log", "-1", "--format=%s").Trim().Should().Be("theirs", "the pull itself went through");
        _repo.Run("stash", "list").Should().NotBeEmpty();
        window.Close();
    }

    [AvaloniaTest]
    public void Pulling_a_submodule_with_conflicts_asks_over_the_submodules_window_and_keeps_the_repository_open()
    {
        using TestRepository library = new();
        _repo.Run("-c", "protocol.file.allow=always", "submodule", "add", "-q", library.Path, "lib");
        _repo.Run("commit", "-q", "-m", "add lib");
        string submodule = Path.Combine(_repo.Path, "lib");
        GitProcess.Run(submodule, "config", "user.name", "Test");
        GitProcess.Run(submodule, "config", "user.email", "test@example.com");
        ConfigurePullAndMergeTool(submodule);
        File.WriteAllText(Path.Combine(library.Path, "a.txt"), "theirs");
        library.Run("commit", "-q", "-am", "theirs");
        File.WriteAllText(Path.Combine(submodule, "a.txt"), "ours");
        GitProcess.Run(submodule, "commit", "-q", "-am", "ours");
        MainWindow window = OpenWindow();

        RecordPullEvents();
        Click(window, "ManageSubmodulesMenuItem");
        SubmodulesWindow submodules = WaitForOwned<SubmodulesWindow>(window);
        WaitUntil(() => submodules.SubmodulesLoaded.IsCompleted && submodules.Items.Count == 1);
        Click(submodules, "Pull");
        PullWindow pull = WaitForOwned<PullWindow>(submodules);
        Find<RadioButton>(pull, "MergeRadio").IsChecked = true;
        Click(pull, "PullButton");

        Click(WaitForPrompt<ConfirmWindow>(submodules), "ConfirmButton");
        ConflictsWindow conflicts = WaitForPrompt<ConflictsWindow>(submodules);
        WaitUntil(() => conflicts.ConflictsLoaded.IsCompleted);
        conflicts.Conflicts.Select(conflict => conflict.Filename).Should().Equal("a.txt");
        conflicts.Close();
        WaitUntil(() => Events(submodule).Count == _pullEvents.Length);
        Events(submodule).Should().Equal(_pullEvents, "the scripts run in the submodule");
        Events(_repo.Path).Should().BeEmpty();
        submodules.Close();

        WaitUntil(() => !window.IsBusy);
        Find<Border>(window, "StateBanner").IsVisible.Should().BeFalse("the conflicts are the submodule's");
        Find<ListBox>(window, "CommitList").Items.OfType<CommitListItem>().Select(item => item.Row.Subject).Should()
            .Contain("add lib", "the browse window stays on its repository");
        window.Close();
    }

    // The remote's branch gets "theirs" in a.txt from another clone, and the repository "ours"; returns the branch.
    private string MakeConflictingRemote(TestRepository repo, bool commitOurs = true)
    {
        Directory.CreateDirectory(_remote);
        GitProcess.Run(_remote, "init", "--bare", "-q");
        string branch = repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        repo.Run("remote", "add", "origin", _remote);
        repo.Run("push", "-q", "-u", "origin", branch);
        GitProcess.Run(Path.GetTempPath(), "clone", "-q", _remote, _other);
        File.WriteAllText(Path.Combine(_other, "a.txt"), "theirs");
        GitProcess.Run(_other, "-c", "user.name=Other", "-c", "user.email=other@example.com", "commit", "-q", "-am",
            "theirs");
        GitProcess.Run(_other, "push", "-q", "origin", branch);
        if (commitOurs)
        {
            File.WriteAllText(Path.Combine(repo.Path, "a.txt"), "ours");
            repo.Run("commit", "-q", "-am", "ours");
        }

        return branch;
    }

    // Without a merge tool the conflicts window shows an error before it lists the files. A pull without --rebase follows
    // pull.rebase, which the machine's own configuration may set.
    private static void ConfigurePullAndMergeTool(string repository)
    {
        GitProcess.Run(repository, "config", "pull.rebase", "false");
        GitProcess.Run(repository, "config", "merge.tool", "fake");
        GitProcess.Run(repository, "config", "merge.guitool", "fake");
        GitProcess.Run(repository, "config", "mergetool.fake.path", ConflictsWindowTests.GitPath());
    }

    // A stash of a.txt that conflicts with the commit made after it.
    private void StashConflictingChange()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "stashed");
        _repo.Run("stash", "push", "-q");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "ours");
        _repo.Run("commit", "-q", "-am", "ours");
    }

    // Scripts that note their event in the configuration of the repository they run in.
    private static void RecordPullEvents()
        => TestAppBuilder.Scripts.Save(
        [
            .. new[] { ScriptEvent.AfterPull, ScriptEvent.AfterFetch, ScriptEvent.BeforeFetch, ScriptEvent.BeforePull }
                .Select(scriptEvent => new ScriptDefinition
                {
                    Name = scriptEvent.ToString(),
                    Command = "git",
                    Arguments = $"config --add {EventsKey} {scriptEvent}",
                    OnEvent = scriptEvent,
                }),
        ]);

    private static IReadOnlyList<string> Events(string repository)
        => (GitProcess.TryRun(repository, "config", "--local", "--get-all", EventsKey) ?? "")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IEnumerable<string> Output(ProcessWindow process)
        => Find<ListBox>(process, "OutputList").Items.Select(line => line?.ToString() ?? "");

    private static void TagAfterPull()
        => TestAppBuilder.Scripts.Save(
        [
            new ScriptDefinition
            {
                Name = "After pull",
                Command = "git",
                Arguments = $"tag {AfterPullTag}",
                OnEvent = ScriptEvent.AfterPull,
            },
        ]);

    private MainWindow OpenWindow()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        return window;
    }

    // An error opens over the active window, which can be the process window, so every window is searched.
    private static IEnumerable<ErrorWindow> ErrorsOver(Window window)
        => window.OwnedWindows.SelectMany(owned => owned is ErrorWindow error ? [error] : ErrorsOver(owned));

    // What follows a failed run waits until the window with its output is closed, over whichever window ran it.
    private static T WaitForPrompt<T>(Window owner) where T : Window
    {
        WaitUntil(() =>
        {
            Window browse = owner as MainWindow ?? (Window)owner.Owner!;
            ProcessWindowsOver(browse).FirstOrDefault(process => process.ViewModel.StateImage == "StatusBadgeError")?.Close();
            return owner.OwnedWindows.OfType<T>().Any();
        });
        return owner.OwnedWindows.OfType<T>().Single();
    }

    private static IEnumerable<ProcessWindow> ProcessWindowsOver(Window window)
        => [.. window.OwnedWindows.SelectMany(owned => owned is ProcessWindow process ? [process] : ProcessWindowsOver(owned))];

    private static T WaitForOwned<T>(Window owner) where T : Window
    {
        WaitUntil(() => owner.OwnedWindows.OfType<T>().Any());
        return owner.OwnedWindows.OfType<T>().Single();
    }

    private static void Click(Window window, string name) => UiClicks.Click(Find<Control>(window, name));

    private static void PressQuickPush(MainWindow window) => UiClicks.Press(window, BrowseCommand.QuickPush);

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
