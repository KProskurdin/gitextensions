using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  Behavior of upstream found missing in a side-by-side comparison of the two apps, with real git.
/// </summary>
internal sealed class UpstreamBehaviorTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private TestRepository _repo = null!;
    private bool? _updateSubmodules;

    [SetUp]
    public void SetUp()
    {
        _repo = new TestRepository();
        _updateSubmodules = TestAppBuilder.Preferences.UpdateSubmodulesOnCheckout;
        TestAppBuilder.Preferences.ResetConfirmations();
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Preferences.UpdateSubmodulesOnCheckout = _updateSubmodules;
        TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = false;
        TestAppBuilder.Preferences.ShowOnlyFirstParent = false;
        TestAppBuilder.Preferences.ResetConfirmations();
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void A_commit_with_nothing_staged_offers_to_stage_all_files()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        MainWindow window = OpenWindow();
        CommitWindow commit = OpenCommitWindow(window);
        Click(commit, "CommitButton");
        MessageBoxWindow question = WaitForOwned<MessageBoxWindow>(commit);
        question.Title.Should().Be(CommitViewModel.NothingStagedCaption);

        Press(question, CommitViewModel.StageAllAndCommitText);

        WaitUntil(() => _repo.Run("log", "-1", "--format=%s").Trim() == "message");
        _repo.Run("show", "--name-only", "--format=", "HEAD").Trim().Should().Be("new.txt");
        WaitUntil(() => !window.IsBusy);
        window.Close();
    }

    [AvaloniaTest]
    public void A_commit_without_any_change_can_be_made_empty()
    {
        MainWindow window = OpenWindow();
        CommitWindow commit = OpenCommitWindow(window);
        Click(commit, "CommitButton");
        MessageBoxWindow question = WaitForOwned<MessageBoxWindow>(commit);
        LinkOf(question, CommitViewModel.StageAllAndCommitText).IsEnabled.Should().BeFalse();

        Press(question, CommitViewModel.MakeEmptyCommitText);

        WaitUntil(() => _repo.Run("log", "-1", "--format=%s").Trim() == "message");
        WaitUntil(() => !window.IsBusy);
        window.Close();
    }

    [AvaloniaTest]
    public void A_merge_updates_the_submodules()
    {
        using TestRepository library = new();
        string second = AddSubmoduleWithANewerCommitOnBranch(library, "feature");
        TestAppBuilder.Preferences.UpdateSubmodulesOnCheckout = true;
        MainWindow window = OpenWindow();
        UiClicks.Press(window, BrowseCommand.Merge);
        MergeBranchWindow merge = WaitForOwned<MergeBranchWindow>(window);
        WaitUntil(() => merge.MergeLoaded.IsCompleted);
        Find<ComboBox>(merge, "BranchesBox").Text = "feature";

        Click(merge, "MergeButton");

        WaitUntil(() => !merge.IsVisible);
        GitProcess.Run(Path.Combine(_repo.Path, "lib"), "rev-parse", "HEAD").Trim().Should().Be(second);
        WaitUntil(() => !window.IsBusy);
        window.Close();
    }

    [AvaloniaTest]
    public void The_first_parent_filter_keeps_the_working_directory_and_index_rows()
    {
        TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = true;
        TestAppBuilder.Preferences.ShowOnlyFirstParent = true;
        MainWindow window = OpenWindow();

        WaitUntil(() => window.FindControl<ListBox>("CommitList")!.ItemCount > 0);
        window.FindControl<ListBox>("CommitList")!.Items.OfType<CommitListItem>().Take(2)
            .Select(item => item.Row.Hash).Should()
            .Equal(ArtificialCommits.WorkTreeHash, ArtificialCommits.IndexHash);
        window.Close();
    }

    [AvaloniaTest]
    public void F12_opens_the_git_command_log_and_control_Q_exits()
    {
        MainWindow window = OpenWindow();
        bool closed = false;
        window.Closed += (_, _) => closed = true;

        window.KeyPressQwerty(PhysicalKey.F12, RawInputModifiers.None);
        WaitForOwned<CommandLogWindow>(window).Close();

        window.KeyPressQwerty(PhysicalKey.Q,
            OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control);
        WaitUntil(() => closed);
    }

    [AvaloniaTest]
    public void A_detached_head_shows_one_pair_of_brackets_in_the_title()
    {
        _repo.Run("checkout", "-q", "--detach");
        MainWindow window = OpenWindow();

        window.Title.Should().Contain(" (no branch) ");
        window.Close();
    }

    [AvaloniaTest]
    public void A_wide_window_shows_every_filter_button()
    {
        MainWindow window = OpenWindow(width: 2500);

        window.FindControl<FilterToolBar>("FilterToolStrip")!.FindControl<OverflowToolStrip>("LayoutRoot")!.HasOverflow
            .Should().BeFalse();
        window.Close();
    }

    [AvaloniaTest]
    public void The_start_page_fills_the_window_without_the_toolstrips()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null)) { Width = 1200 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        // Upstream's MainSplitContainer, which holds the start page, has a margin on both sides.
        const double Margins = 2 * 6;
        Find<Grid>(window, "DashboardPanel").Bounds.Width.Should().Be(window.ClientSize.Width - Margins);
        Find<Border>(window, "ToolStripPanel").IsVisible.Should().BeFalse();
        window.Close();
    }

    [AvaloniaTest]
    public void The_commit_windows_message_buttons_overflow_but_Options_stays_in_a_narrow_window()
    {
        MainWindow window = OpenWindow();
        CommitWindow commit = OpenCommitWindow(window);
        commit.Width = 700;
        commit.UpdateLayout();

        OverflowToolStrip strip = Find<OverflowToolStrip>(commit, "MessageToolStrip");
        strip.HasOverflow.Should().BeTrue();
        Control options = Find<Control>(commit, "OptionsButton");
        strip.Children.Should().Contain(options, "a right-aligned item does not overflow");
        options.Bounds.Right.Should().BeLessThan(strip.Bounds.Width, "the overflow button is at its right, as upstream's");
        options.Bounds.Left.Should().BeGreaterThan(0);
        commit.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void A_file_lists_menu_sorts_and_groups_it()
    {
        DiffListSortType sorting = TestAppBuilder.Preferences.DiffListSorting;
        MainWindow window = OpenWindow();
        FileStatusListMenu menu = Find<FileStatusListMenu>(window, "CommitFilesContextMenu");
        MenuItem sort = menu.Items.OfType<MenuItem>().Single(item => item.Name == "sortByMenuItem");
        Dispatcher.UIThread.RunJobs();
        sort.IsVisible.Should().BeTrue();

        UiClicks.Click(sort.Items.OfType<MenuItem>().Last());

        TestAppBuilder.Preferences.DiffListSorting.Should().Be(DiffListSortType.FileStatusFlat);
        sort.Items.OfType<MenuItem>().Where(item => item.IsChecked).Should().Equal(sort.Items.OfType<MenuItem>().Last());
        TestAppBuilder.Preferences.DiffListSorting = sorting;
        window.Close();
    }

    [AvaloniaTest]
    public void Enter_on_a_check_box_presses_the_default_button()
    {
        CheckBox box = new() { Content = "Option" };
        int clicks = 0;
        Button button = new() { Content = "OK", IsDefault = true };
        button.Click += (_, _) => clicks++;
        Window window = new() { Content = new StackPanel { Children = { box, button } } };
        window.Show();
        box.Focus();

        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);

        (box.IsChecked, clicks).Should().Be((false, 1));
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        (box.IsChecked, clicks).Should().Be((true, 1));
        window.Close();
    }

    // The submodule "lib" at the library's first commit, and on the branch at its second, whose hash is returned.
    private string AddSubmoduleWithANewerCommitOnBranch(TestRepository library, string branch)
    {
        string start = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("-c", "protocol.file.allow=always", "submodule", "add", "-q", library.Path, "lib");
        _repo.Run("commit", "-q", "-m", "add submodule");
        string folder = Path.Combine(_repo.Path, "lib");
        string first = GitProcess.Run(folder, "rev-parse", "HEAD").Trim();
        _repo.Run("checkout", "-q", "-b", branch);
        GitProcess.Run(folder, "-c", "user.name=Other", "-c", "user.email=other@example.com", "commit", "-q",
            "--allow-empty", "-m", "second");
        string second = GitProcess.Run(folder, "rev-parse", "HEAD").Trim();
        _repo.Run("add", "lib");
        _repo.Run("commit", "-q", "-m", "newer submodule");
        _repo.Run("checkout", "-q", start);
        GitProcess.Run(folder, "checkout", "-q", first);
        return second;
    }

    private static CommitWindow OpenCommitWindow(MainWindow window)
    {
        Click(window, "CommitDialogButton");
        CommitWindow commit = WaitForOwned<CommitWindow>(window);
        WaitUntil(() => Find<Button>(commit, "CommitButton").IsEnabled);
        Find<TextBox>(commit, "CommitMessageBox").Text = "message";
        return commit;
    }

    private static Button LinkOf(MessageBoxWindow box, string text)
        => Find<StackPanel>(box, "CommandLinksPanel").Children.OfType<Button>()
            .ElementAt(box.ViewModel.Choices.Where(choice => choice.IsCommandLink).ToList()
                .FindIndex(choice => choice.Text == text));

    private static void Press(MessageBoxWindow box, string text) => UiClicks.Raise(LinkOf(box, text), Button.ClickEvent);

    private MainWindow OpenWindow(double width = 1200)
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null)) { Width = width };
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        return window;
    }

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
