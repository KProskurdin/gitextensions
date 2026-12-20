using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class ConfirmationsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;
    private bool _showStashes;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        TestAppBuilder.Preferences.ResetConfirmations();
        _showStashes = TestAppBuilder.Preferences.ShowStashes;
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Preferences.ResetConfirmations();
        TestAppBuilder.Preferences.ShowStashes = _showStashes;
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void The_confirmations_tab_shows_upstreams_questions_and_saves_them()
    {
        MainWindow window = NewWindow();
        window.Show();
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);

        // Upstream's defaults: every question is asked except the left panel checkout; the three-state ones are in between.
        Confirmation[] threeState =
            [Confirmation.PopStashAfterCheckout, Confirmation.PopStashAfterPull, Confirmation.UpdateSubmodules];
        settings.ConfirmationChecks.Where(pair => pair.Value.Asks).Select(pair => pair.Key).Should()
            .BeEquivalentTo(Enum.GetValues<Confirmation>()
                .Where(c => c != Confirmation.BranchCheckout && !threeState.Contains(c)));
        threeState.Select(c => settings.ConfirmationChecks[c]).Should()
            .OnlyContain(choice => choice.IsThreeState && choice.CheckState == null);
        settings.ConfirmationChecks[Confirmation.StashDrop].Label.Should().Be("Drop stash");
        settings.ConfirmationChecks[Confirmation.StashDrop].Asks = false;
        settings.ConfirmationChecks[Confirmation.BranchCheckout].Asks = true;
        settings.ConfirmationChecks[Confirmation.PopStashAfterPull].CheckState = true;
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        TestAppBuilder.Preferences.Asks(Confirmation.StashDrop).Should().BeFalse();
        TestAppBuilder.Preferences.Asks(Confirmation.BranchCheckout).Should().BeTrue();
        TestAppBuilder.Preferences.Asks(Confirmation.Amend).Should().BeTrue();
        TestAppBuilder.Preferences.AutoPopStashAfterPull.Should().BeFalse("upstream's box is inverted");
        TestAppBuilder.Preferences.AutoPopStashAfterCheckoutBranch.Should().BeNull();
    }

    [AvaloniaTest]
    public void Dont_show_again_turns_the_stash_drop_question_off()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "first change");
        _repo.Run("stash", "push", "-q", "-m", "one");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "second change");
        _repo.Run("stash", "push", "-q", "-m", "two");

        // A stash selected in the tree is selected in the grid; without its row a message about that would take the focus
        // from the question at any moment, also in the middle of a click.
        TestAppBuilder.Preferences.ShowStashes = true;
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        TreeView tree = Find<TreeView>(window, "BranchTreeView");
        WaitUntil(() => Stashes(tree).Count == 2);

        tree.SelectedItem = Stashes(tree)[0];
        Click(window, "TreeDropStashMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<ConfirmWindow>().Any());
        ConfirmWindow question = window.OwnedWindows.OfType<ConfirmWindow>().Single();
        question.Title.Should().Be("Drop Stash Confirmation");
        CheckBox dontShowAgain = Find<CheckBox>(question, "DontShowAgainCheck");
        dontShowAgain.IsVisible.Should().BeTrue();
        dontShowAgain.IsChecked = true;
        Click(question, "ConfirmButton");
        WaitUntil(() => Stashes(tree).Count == 1);

        // Turned off: the next drop happens without a question.
        TestAppBuilder.Preferences.Asks(Confirmation.StashDrop).Should().BeFalse();
        tree.SelectedItem = Stashes(tree)[0];
        Click(window, "TreeDropStashMenuItem");
        WaitUntil(() => Stashes(tree).Count == 0);
        window.OwnedWindows.OfType<ConfirmWindow>().Should().BeEmpty();
    }

    [AvaloniaTest]
    public void Left_panel_checkout_asks_only_when_turned_on_and_cancel_keeps_the_branch()
    {
        string current = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("branch", "other");
        TestAppBuilder.Preferences.SetAsks(Confirmation.BranchCheckout, true);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        TreeView branches = Find<TreeView>(window, "BranchTreeView");
        WaitUntil(() => BranchNode(branches, "other") is not null);

        branches.SelectedItem = BranchNode(branches, "other");
        Click(window, "TreeCheckoutMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<ConfirmWindow>().Any());
        ConfirmWindow question = window.OwnedWindows.OfType<ConfirmWindow>().Single();

        // As upstream's ConfirmBranchCheckout: a plain question, without "don't show again".
        Find<CheckBox>(question, "DontShowAgainCheck").IsVisible.Should().BeFalse();
        Click(question, "CancelButton");
        Dispatcher.UIThread.RunJobs();

        _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim().Should().Be(current);
    }

    [AvaloniaTest]
    public void Amend_asks_first_and_cancel_leaves_the_last_commit_alone()
    {
        string head = _repo.Run("rev-parse", "HEAD").Trim();
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        _repo.Run("add", "a.txt");
        ToolButton commitButton = Find<ToolButton>(window, "CommitDialogButton");
        WaitUntil(() => commitButton.IsEnabled);
        Click(window, "CommitDialogButton");
        WaitUntil(() => window.OwnedWindows.OfType<CommitWindow>().Any());
        CommitWindow commit = window.OwnedWindows.OfType<CommitWindow>().Single();

        Find<CheckBox>(commit, "AmendCheck").IsChecked = true;
        WaitUntil(() => (Find<TextBox>(commit, "CommitMessageBox").Text ?? "").Length > 0);
        Click(commit, "CommitButton");
        WaitUntil(() => commit.OwnedWindows.OfType<ConfirmWindow>().Any());
        ConfirmWindow question = commit.OwnedWindows.OfType<ConfirmWindow>().Single();
        question.Title.Should().Be("Amend commit");
        Click(question, "CancelButton");
        Dispatcher.UIThread.RunJobs();

        _repo.Run("rev-parse", "HEAD").Trim().Should().Be(head);
        commit.Close();
    }

    private static RepoObjectNode? BranchNode(TreeView tree, string name)
        => (tree.ItemsSource as IReadOnlyList<RepoObjectNode>)?
            .SelectMany(root => root.Descendants())
            .FirstOrDefault(node => node.Branch?.Name == name);

    private static IReadOnlyList<RepoObjectNode> Stashes(TreeView tree)
        => (tree.ItemsSource as IReadOnlyList<RepoObjectNode>)?
            .FirstOrDefault(root => root.Kind == RepoObjectKind.StashesRoot)?.Children ?? [];

    private static MainWindow NewWindow() =>
        new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));

    private static void Open(MainWindow window, string path)
    {
        window.OpenRepository(path);
        WaitUntil(() => !window.IsBusy);
    }

    private static void Click(Window window, string name)
    {
        Control control = Find<Control>(window, name);
        RoutedEvent click = control is MenuItem ? MenuItem.ClickEvent : Button.ClickEvent;
        UiClicks.Raise(control, click);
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
