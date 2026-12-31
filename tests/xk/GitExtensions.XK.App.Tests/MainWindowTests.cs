using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitCommands;
using GitCommands.Git;
using GitExtensions.XK.App;
using GitExtensions.XK.Core.CommitHistory;
using GitExtensions.XK.Core.Operations;
using GitExtensions.XK.Core.Repository;
using GitExtensions.XK.Core.Scripts;
using GitExtensions.XK.Core.Settings;
using GitExtUtils.GitUI.Theming;
using GitUI.ScriptsEngine;
using NUnit.Framework;

namespace GitExtensions.XK.App.Tests;

internal sealed class MainWindowTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        TestAppBuilder.Preferences.CloseCommitDialogAfterCommit = true;
        TestAppBuilder.Preferences.CloseCommitDialogAfterLastCommit = true;
        TestAppBuilder.Preferences.Theme = ThemeId.DefaultLight;
        TestAppBuilder.Preferences.ThemeVariations = [];
        TestAppBuilder.Preferences.ShowCurrentBranchOnly = false;
        TestAppBuilder.Preferences.SerializedHotkeys = null;
        TestAppBuilder.Preferences.CommitInfoPosition = CommitInfoPosition.BelowList;
        TestAppBuilder.Preferences.ShowSplitViewLayout = true;
        TestAppBuilder.Preferences.ResetConfirmations();
        TestAppBuilder.Preferences.ResetDiffOptions();
        Hotkeys.Load(null);
        TestAppBuilder.GitConfig.Clear();
        TestAppBuilder.Scripts.Save([]);
    }

    [TearDown]
    public void TearDown()
    {
        // The grid's filter options are stored as upstream's settings.
        TestAppBuilder.Preferences.HideMergeCommits = false;
        TestAppBuilder.Preferences.ShowOnlyFirstParent = false;
        TestAppBuilder.Preferences.ShowSimplifyByDecoration = false;
        _repo.Dispose();
    }

    // A part bound to another view model never takes the window's: a compiled binding cast to another type throws on it.
    [AvaloniaTest]
    public void The_parts_with_their_own_view_model_never_take_the_windows()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();

        window.Toolbar.Refresh(null);
        Dispatcher.UIThread.RunJobs();

        Find<MenuItem>(window, "ViewMenu").DataContext.Should().BeOfType<GridViewMenuViewModel>();
        Find<DockPanel>(window, "DashboardRepositories").DataContext.Should().BeOfType<DashboardViewModel>();
        window.Close();
    }

    [AvaloniaTest]
    public void Shows_install_message_and_disables_open_when_git_is_missing()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.NotFound, Command: null, Version: null));

        Find<TextBlock>(window, "GitProblemText").Text.Should().Contain("git was not found");
        Find<TextBlock>(window, "GitProblemText").IsVisible.Should().BeTrue();
        Find<ToolDropDownButton>(window, "WorkingDirButton").IsEnabled.Should().BeFalse();
        Find<MenuItem>(window, "OpenMenuItem").IsEnabled.Should().BeFalse();
    }

    [AvaloniaTest]
    public void Shows_version_message_when_git_is_too_old()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.TooOld, "/usr/bin/git",
            new GitVersion("git version 2.20.1")));

        Find<TextBlock>(window, "GitProblemText").Text.Should().Contain("2.20.1");
        Find<ToolDropDownButton>(window, "WorkingDirButton").IsEnabled.Should().BeTrue();
    }

    [AvaloniaTest]
    public void Open_lists_commits_and_titles_the_window_after_the_repository()
    {
        MainWindow window = NewWindow();

        Open(window, _repo.Path);

        window.Toolbar.GridStatusText.Should().Be("2 commits");
        Find<ListBox>(window, "CommitList").ItemCount.Should().Be(2);
        string branch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        WaitUntil(() => window.Title == $"{Path.GetFileName(_repo.Path)} ({branch}) - Git Extensions XK");
        Find<Grid>(window, "BrowsePanel").IsVisible.Should().BeTrue();
        Find<Grid>(window, "DashboardPanel").IsVisible.Should().BeFalse();
    }

    [AvaloniaTest]
    public void The_first_row_carries_the_head_and_branch_labels()
    {
        MainWindow window = NewWindow();

        Open(window, _repo.Path);

        string branch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        CommitListItem first = ((IReadOnlyList<CommitListItem>)Find<ListBox>(window, "CommitList").ItemsSource!)[0];
        first.Labels.Should().Equal(new RefLabel("HEAD", RefKind.Head),
            new RefLabel(branch, RefKind.Branch) { IsCurrent = true });

        // As upstream draws it: no HEAD label, the checked-out branch bold with its arrow, and the subject bold.
        first.GridLabels.Should()
            .Equal(new GridLabel(branch, RefKind.Branch, IsCurrent: true) { Ref = first.Labels[1] });
        first.IsCheckedOut.Should().BeTrue();
    }

    // Each binding error Avalonia logs is a line in the Output tab (and the trace), repeated for every row or refresh: a path
    // through a null value or an item given another view model's data context.
    [AvaloniaTest]
    public void Opening_a_repository_with_changes_logs_no_binding_errors()
    {
        bool showArtificial = TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits;
        TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = true;
        try
        {
            using BindingErrorLog log = new();
            File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);
            Click(window, "RefreshButton");
            WaitUntil(() => !window.IsBusy);
            window.Close();

            string.Join(Environment.NewLine, log.Errors.Select(error => $"{error.Control}: {error.Message}")).Should().BeEmpty();
        }
        finally
        {
            TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = showArtificial;
        }
    }

    [AvaloniaTest]
    public void Opening_a_repository_adds_it_to_the_recent_list_and_closing_shows_the_dashboard()
    {
        // Shown, as the dashboard's tiles are made by templates.
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);

        Click(window, "CloseRepositoryMenuItem");

        Find<Grid>(window, "DashboardPanel").IsVisible.Should().BeTrue();
        Find<Grid>(window, "BrowsePanel").IsVisible.Should().BeFalse();
        window.Title.Should().Be("Git Extensions XK");
        Find<Button>(window, "CommitDialogButton").IsEnabled.Should().BeFalse();
        Find<MenuItem>(window, "RecentMenu").ItemCount.Should().BeGreaterThan(0);
        WaitUntil(() => DashboardTiles(window).Any(tile =>
            RecentRepositoryPaths.Same(((DashboardRepository)tile.Tag!).Path, _repo.Path)));
    }

    [AvaloniaTest]
    public void Enter_in_the_dashboard_search_opens_the_first_repository_shown()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Click(window, "CloseRepositoryMenuItem");
        TextBox search = Find<TextBox>(window, "DashboardSearchBox");

        search.Text = Path.GetFileName(_repo.Path);
        WaitUntil(() => DashboardTiles(window).Count() == 1);
        search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

        WaitUntil(() => Find<ListBox>(window, "CommitList").ItemCount == 2);
        Find<Grid>(window, "BrowsePanel").IsVisible.Should().BeTrue();
    }

    // The repository tiles of the dashboard: templates, made once the window is laid out.
    private static IEnumerable<Button> DashboardTiles(Window window)
    {
        window.UpdateLayout();
        return Find<ItemsControl>(window, "DashboardGroups").GetLogicalDescendants().OfType<Button>()
            .Where(button => button.Classes.Contains("dashboardTile"));
    }

    [AvaloniaTest]
    public void A_closed_window_reopens_with_its_size_and_maximized_state()
    {
        MainWindow first = NewWindow();
        first.Show();
        first.Width = 900;
        first.Height = 640;
        Dispatcher.UIThread.RunJobs();
        first.Close();
        TestAppBuilder.WindowPlacements.Load("XK.MainWindow").Should().NotBeNull();

        TestAppBuilder.WindowPlacements.Save("XK.MainWindow",
            TestAppBuilder.WindowPlacements.Load("XK.MainWindow")! with { Maximized = true });
        MainWindow second = NewWindow();

        second.Width.Should().BeApproximately(900, 1);
        second.Height.Should().BeApproximately(640, 1);
        second.WindowState.Should().Be(WindowState.Maximized);
    }

    [AvaloniaTest]
    public void The_filter_windows_limit_hides_older_commits_and_its_options_follow_upstreams_rules()
    {
        int maxCommits = TestAppBuilder.Preferences.MaxRevisionGraphCommits;
        try
        {
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);
            ListBox commits = Find<ListBox>(window, "CommitList");
            WaitUntil(() => commits.ItemCount == 2);

            Click(window, "AdvancedFilterButton");
            WaitUntil(() => window.OwnedWindows.OfType<FilterWindow>().Any());
            FilterWindow filter = window.OwnedWindows.OfType<FilterWindow>().Single();
            Find<CheckBox>(filter, "IgnoreCaseCheck").IsEnabled.Should().BeFalse("no text filter is on");
            Find<CheckBox>(filter, "ReflogCheck").IsChecked = true;
            Find<CheckBox>(filter, "CurrentBranchOnlyCheck").IsEnabled.Should().BeFalse("upstream: not with the reflog");
            Find<CheckBox>(filter, "BranchFilterCheck").IsEnabled.Should().BeFalse();
            Find<CheckBox>(filter, "ReflogCheck").IsChecked = false;
            Find<CheckBox>(filter, "CommitsLimitCheck").IsChecked = true;
            Find<NumericUpDown>(filter, "CommitsLimitBox").Value = 1;
            Find<CheckBox>(filter, "NoMergesCheck").IsChecked = true;
            Click(filter, "ApplyButton");

            WaitUntil(() => commits.ItemCount == 1);
            TestAppBuilder.Preferences.HideMergeCommits.Should().BeTrue("upstream keeps it as a setting");

            // With a filter on the toolbar button offers the resets; the View menu opens the window.
            Click(window, "AdvancedFilterViewMenuItem");
            WaitUntil(() => window.OwnedWindows.OfType<FilterWindow>().Any());
            filter = window.OwnedWindows.OfType<FilterWindow>().Single();
            (Find<CheckBox>(filter, "CommitsLimitCheck").IsChecked, Find<NumericUpDown>(filter, "CommitsLimitBox").Value)
                .Should().Be((true, 1m));
            Find<CheckBox>(filter, "CommitsLimitCheck").IsChecked = false;
            Find<NumericUpDown>(filter, "CommitsLimitBox").Value.Should().Be(maxCommits,
                "an unchecked limit shows upstream's default again");
            Click(filter, "ApplyButton");
            WaitUntil(() => commits.ItemCount == 2);
        }
        finally
        {
            TestAppBuilder.Preferences.MaxRevisionGraphCommits = maxCommits;
        }
    }

    [AvaloniaTest]
    public void The_grid_shows_every_branch_until_current_branch_is_chosen_and_the_filter_narrows_it()
    {
        TestAppBuilder.Preferences.ShowCurrentBranchOnly = false;
        string baseBranch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("checkout", "-q", "-b", "side");
        File.WriteAllText(Path.Combine(_repo.Path, "s.txt"), "x");
        _repo.Run("add", "s.txt");
        _repo.Run("commit", "-q", "-m", "side work");
        _repo.Run("checkout", "-q", baseBranch);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.ItemCount.Should().Be(3);

        Click(window, "ShowBranchesCurrentMenuItem");
        WaitUntil(() => commits.ItemCount == 2);
        TestAppBuilder.Preferences.ShowCurrentBranchOnly.Should().BeTrue();

        Click(window, "AdvancedFilterButton");
        WaitUntil(() => window.OwnedWindows.OfType<FilterWindow>().Any());
        FilterWindow filter = window.OwnedWindows.OfType<FilterWindow>().Single();
        Find<TextBox>(filter, "MessageBox").IsEnabled.Should().BeFalse("upstream's check box turns a filter on");
        Find<CheckBox>(filter, "MessageCheck").IsChecked = true;
        Find<TextBox>(filter, "MessageBox").Text = "FIRST";
        Find<CheckBox>(filter, "CurrentBranchOnlyCheck").IsChecked.Should().BeTrue();
        Click(filter, "ApplyButton");

        WaitUntil(() => commits.ItemCount == 1);
        window.Toolbar.GridStatusText.Should().Be("1 commit (filtered)");
        TestAppBuilder.Preferences.ShowCurrentBranchOnly = false;
    }

    [AvaloniaTest]
    public void The_working_directory_and_index_are_rows_above_head_with_their_changes()
    {
        TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = true;
        try
        {
            File.WriteAllText(Path.Combine(_repo.Path, "staged.txt"), "staged");
            _repo.Run("add", "staged.txt");
            File.WriteAllText(Path.Combine(_repo.Path, "untracked.txt"), "new");
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);
            ListBox commits = Find<ListBox>(window, "CommitList");

            List<CommitListItem> items = [.. commits.Items.OfType<CommitListItem>()];
            items.Select(item => item.Row.Subject).Should()
                .Equal("Working directory", "Commit index", "second", "first");
            window.Toolbar.GridStatusText.Should().Be("2 commits");

            // Upstream's tooltip of an artificial row: the summary of its changes.
            WaitUntil(() => commits.Items.OfType<CommitListItem>().First().Changes?.IsKnown == true);
            commits.Items.OfType<CommitListItem>().Take(2).Select(item => item.MessageTooltip?.ReplaceLineEndings("\n"))
                .Should().Equal("1 new file\n- untracked.txt\n", "1 new file\n- staged.txt\n");

            commits.SelectedIndex = 0;
            ListBox files = Find<ListBox>(window, "CommitFilesList");

            // Under the node of upstream's group; HEAD's file shows until the working directory's are read.
            WaitUntil(() => files.Items.OfType<CommitFile>().Any(file => file.Path != "a.txt"));
            files.Items.OfType<CommitFile>().Select(file => file.Path).Should().Equal("untracked.txt");
            Find<MenuItem>(window, "CherryPickMenuItem").IsEnabled.Should().BeFalse();

            commits.SelectedIndex = 1;
            WaitUntil(() => files.Items.OfType<CommitFile>().Any(file => file.Path == "staged.txt"));
            files.SelectedItem = files.Items.OfType<CommitFile>().Single();
            DiffView diff = Find<DiffView>(window, "CommitDiff");
            WaitUntil(() => diff.Lines.Any(line => line.Text == "staged"));
        }
        finally
        {
            TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = false;
        }
    }

    [AvaloniaTest]
    public void Upstreams_diff_tab_hotkeys_blame_a_file_and_go_to_the_parent()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedIndex = 0;
        ListBox files = Find<ListBox>(window, "CommitFilesList");
        Find<TabControl>(window, "DetailTabs").SelectedItem = Find<TabItem>(window, "DiffTab");
        WaitUntil(() => files.Items.OfType<CommitFile>().Any());
        files.SelectedItem = files.Items.OfType<CommitFile>().First();

        // Upstream's BlameFile: the file's blame in the File tree tab.
        string file = files.Items.OfType<CommitFile>().First().Path;
        PressIn(files, Key.B, KeyModifiers.None);
        BlameView blame = Find<BlameView>(window, "FileTreeBlame");
        WaitUntil(() => blame.IsVisible && blame.Lines.Count > 0);
        Find<TabControl>(window, "DetailTabs").SelectedItem.Should().Be(Find<TabItem>(window, "FileTreeTab"));
        Find<TreeView>(window, "FileTreeView").SelectedItem.Should().BeOfType<FileTreeNode>().Which.Path.Should().Be(file);
        Find<TabControl>(window, "DetailTabs").SelectedItem = Find<TabItem>(window, "DiffTab");

        PressIn(files, Key.Left, Hotkeys.CommandModifier);
        ((CommitListItem)commits.SelectedItem!).Row.Subject.Should().Be("first");
    }

    [AvaloniaTest]
    public void The_working_directory_menu_searches_the_repositories_and_configures_the_menu()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Button button = Find<Button>(window, "WorkingDirButton");
        (ToolTip.GetTip(button) as string).Should().StartWith("Change working directory")
            .And.Contain($"Then hold {Hotkeys.CommandModifierName} in order");
        MenuFlyout flyout = (MenuFlyout)button.Flyout!;
        flyout.ShowAt(button);
        WaitUntil(() => flyout.Items.Count > 0);
        List<MenuItem> items = [.. flyout.Items.OfType<MenuItem>()];
        TextBox filter = (TextBox)items[0].Header!;
        filter.PlaceholderText.Should().Be("Search repositories...");
        items.Select(item => item.Header).OfType<string>().Should()
            .EndWith(["_Open...", "_Close (go to Dashboard)", "Co_nfigure this menu..."]);
        string name = Path.GetFileName(_repo.Path.TrimEnd('/', '\\'));
        List<MenuItem> repositories = [.. items.Where(item => item.Tag is string)];
        repositories.Should().Contain(item => ((string)item.Tag!).StartsWith("1: ", StringComparison.Ordinal)
                                              && ((string)item.Tag!).Contains(name, StringComparison.Ordinal));

        // Upstream's filter, as typing in the search box changes its text.
        filter.Text = "zz-no-such-repository";
        Dispatcher.UIThread.RunJobs();

        repositories.Should().OnlyContain(item => !item.IsVisible);
        filter.Text = name.ToUpperInvariant();
        Dispatcher.UIThread.RunJobs();
        repositories.Should().Contain(item => item.IsVisible, "the search ignores case");
        flyout.Hide();

        items.Single(item => item.Name == "ConfigureWorkingDirMenuItem")
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        WaitUntil(() => window.OwnedWindows.OfType<RecentRepositoriesSettingsWindow>().Any());
        RecentRepositoriesSettingsWindow settings =
            window.OwnedWindows.OfType<RecentRepositoriesSettingsWindow>().Single();
        WaitUntil(() => settings.SettingsLoaded.IsCompleted);
        settings.Close();
    }

    [AvaloniaTest]
    public void Go_to_commit_and_go_to_common_ancestor_select_the_commit_git_names()
    {
        _repo.Run("branch", "side", "HEAD~1");
        _repo.Run("checkout", "-q", "side");
        File.WriteAllText(Path.Combine(_repo.Path, "b.txt"), "side");
        _repo.Run("add", "b.txt");
        _repo.Run("commit", "-q", "-m", "side commit");
        _repo.Run("checkout", "-q", "-");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        string Selected() => ((CommitListItem)commits.SelectedItem!).Row.Subject;
        Find<MenuItem>(window, "GoToCommitMenuItem").InputGesture.Should()
            .Be(Hotkeys.Grid.GestureFor(GridCommand.GoToCommit));
        commits.SelectedItem = commits.Items.Cast<CommitListItem>().Single(item => item.Row.Subject == "side commit");

        Click(window, "GoToMergeBaseMenuItem");

        WaitUntil(() => Selected() == "first");

        Click(window, "GoToCommitMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<GoToCommitWindow>().Any());
        GoToCommitWindow goTo = window.OwnedWindows.OfType<GoToCommitWindow>().Single();
        WaitUntil(() => goTo.RefsLoaded.IsCompleted);
        Find<TextBox>(goTo, "textboxCommitExpression").Text = "side";
        Click(goTo, "goButton");

        WaitUntil(() => Selected() == "side commit");
    }

    [AvaloniaTest]
    public void Undo_last_commit_asks_and_keeps_the_changes_staged()
    {
        string first = _repo.Run("rev-parse", "HEAD~1").Trim();
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);

        Click(window, "UndoLastCommitMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<ConfirmWindow>().Any());
        ConfirmWindow question = window.OwnedWindows.OfType<ConfirmWindow>().Single();
        question.Title.Should().Be("Undo last commit");
        Click(question, "ConfirmButton");

        WaitUntil(() => _repo.Run("rev-parse", "HEAD").Trim() == first);
        _repo.Run("diff", "--cached", "--name-only").Trim().Should().Be("a.txt");
        TestAppBuilder.Preferences.Asks(Confirmation.UndoLastCommit).Should().BeTrue();
    }

    [AvaloniaTest]
    public void The_Navigate_menu_goes_to_the_parent_and_back_and_forward()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedIndex = 0;
        string Selected() => ((CommitListItem)commits.SelectedItem!).Row.Subject;
        Find<MenuItem>(window, "GoToFirstParentMenuItem").InputGesture.Should()
            .Be(Hotkeys.Grid.GestureFor(GridCommand.GoToFirstParent));

        Click(window, "GoToParentMenuItem");
        Selected().Should().Be("first");
        Click(window, "NavigateBackwardMenuItem");
        Selected().Should().Be("second");
        Click(window, "NavigateForwardMenuItem");
        Selected().Should().Be("first");
        Click(window, "ToggleArtificialAndHeadMenuItem");

        Selected().Should().Be("second", "without artificial rows the circle ends on HEAD");
    }

    [AvaloniaTest]
    public void The_mouses_back_and_forward_buttons_navigate_over_the_grid()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedIndex = 0;
        string Selected() => ((CommitListItem)commits.SelectedItem!).Row.Subject;
        Click(window, "GoToParentMenuItem");
        Selected().Should().Be("first");
        Point overGrid = commits.TranslatePoint(new Point(40, 10), window)!.Value;

        window.MouseDown(overGrid, MouseButton.XButton1);
        window.MouseUp(overGrid, MouseButton.XButton1);
        WaitUntil(() => Selected() == "second");

        window.MouseDown(overGrid, MouseButton.XButton2);
        window.MouseUp(overGrid, MouseButton.XButton2);
        WaitUntil(() => Selected() == "first");
    }

    [AvaloniaTest]
    public void Double_click_on_a_commit_opens_upstreams_commit_diff_window()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedIndex = 0;

        commits.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));

        WaitUntil(() => window.OwnedWindows.OfType<CommitDiffWindow>().Any());
        CommitDiffWindow diff = window.OwnedWindows.OfType<CommitDiffWindow>().Single();
        WaitUntil(() => diff.RevisionLoaded.IsCompleted);
        diff.Title.Should().StartWith("Diff - ").And.Contain(" - Test - ");
        CommitDiffView view = diff.FindControl<CommitDiffView>("CommitDiff")!;
        view.Info.Details!.Message.Should().StartWith("second");
        ListBox files = view.FindControl<ListBox>("DiffFiles")!;
        files.ItemsSource!.OfType<CommitFile>().Select(file => file.Path).Should().Equal("a.txt");
        files.SelectedItem.Should().NotBeNull("the first file's diff shows");
        diff.Close();
    }

    [AvaloniaTest]
    public void Double_click_on_a_diff_tab_file_opens_its_history()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Find<ListBox>(window, "CommitList").SelectedIndex = 0;
        ListBox files = Find<ListBox>(window, "CommitFilesList");
        Find<TabControl>(window, "DetailTabs").SelectedItem = Find<TabItem>(window, "DiffTab");
        WaitUntil(() => files.Items.OfType<CommitFile>().Any());
        files.SelectedItem = files.Items.OfType<CommitFile>().First();

        files.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));

        WaitUntil(() => window.OwnedWindows.OfType<FileHistoryWindow>().Any());
        window.OwnedWindows.OfType<FileHistoryWindow>().Single().Close();
    }

    [AvaloniaTest]
    public void The_dashboard_shows_upstreams_Dashboard_menu_in_place_of_the_repository_menus()
    {
        MainWindow window = NewWindow();
        window.Show();

        Find<MenuItem>(window, "DashboardMenu").IsVisible.Should().BeTrue();
        Find<MenuItem>(window, "RepositoryMainMenu").IsVisible.Should().BeFalse();
        Find<MenuItem>(window, "CommandsMenu").IsVisible.Should().BeFalse();
        Find<MenuItem>(window, "ViewMenu").IsVisible.Should().BeFalse();
        Find<MenuItem>(window, "NavigateMenu").IsVisible.Should().BeFalse();

        Open(window, _repo.Path);

        Find<MenuItem>(window, "DashboardMenu").IsVisible.Should().BeFalse();
        Find<MenuItem>(window, "RepositoryMainMenu").IsVisible.Should().BeTrue();
        Find<MenuItem>(window, "CommandsMenu").IsVisible.Should().BeTrue();
        Find<MenuItem>(window, "ViewMenu").IsVisible.Should().BeTrue();
    }

    [AvaloniaTest]
    public void The_recent_repositories_are_numbered_as_upstreams_and_Clear_list_empties_them()
    {
        MainWindow window = NewWindow();
        Open(window, _repo.Path);
        MenuItem recent = Find<MenuItem>(window, "RecentMenu");

        WaitUntil(() => recent.Items.OfType<MenuItem>().Any(item => item.Header is DockPanel));
        MenuItem first = recent.Items.OfType<MenuItem>().First();
        ((DockPanel)first.Header!).Children.OfType<AccessText>().Single().Text.Should().StartWith("_1: ");
        MenuItem clear = recent.Items.OfType<MenuItem>().Last();
        clear.Header.Should().Be("Clear list");

        UiClicks.Raise(clear, MenuItem.ClickEvent);

        WaitUntil(() => !recent.IsEnabled);
    }

    [AvaloniaTest]
    public void Commands_Reset_changes_asks_and_resets_the_work_tree()
    {
        MainWindow window = NewWindow();
        window.Show();
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        Open(window, _repo.Path);

        Click(window, "ResetChangesMenuItem");

        WaitUntil(() => window.OwnedWindows.OfType<ResetChangesWindow>().Any());
        Click(window.OwnedWindows.OfType<ResetChangesWindow>().Single(), "ResetButton");
        WaitUntil(() => _repo.ReadFile("a.txt") == "two");
    }

    [AvaloniaTest]
    public void Filter_box_filters_by_the_checked_kinds_on_Enter_and_remembers_the_text()
    {
        TestAppBuilder.Preferences.RevisionFilterDropdowns = [];
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        ComboBox box = Find<ComboBox>(window, "RevisionFilterBox");

        box.Text = "FIR";
        PressIn(box, Key.Enter, KeyModifiers.None);

        WaitUntil(() => commits.ItemCount == 1);
        ((CommitListItem)commits.Items[0]!).Row.Subject.Should().Be("first");
        TestAppBuilder.Preferences.RevisionFilterDropdowns.Should().Equal("FIR");
        Find<ToolSplitButton>(window, "AdvancedFilterButton").Image.Should().Be("FunnelExclamation");
        ToolTip.GetTip(Find<ToolSplitButton>(window, "AdvancedFilterButton")).Should().Be("Message: FIR");

        // Upstream's revisionFilterBox_CheckedChanged: another kind applies the text again, here by author only.
        Click(window, "AuthorFilterMenuItem");
        Click(window, "CommitFilterMenuItem");

        WaitUntil(() => commits.ItemCount == 0);
        Find<MenuItem>(window, "AuthorFilterMenuItem").IsChecked.Should().BeTrue();
        Find<MenuItem>(window, "CommitFilterMenuItem").IsChecked.Should().BeFalse();

        Click(window, "ResetRevisionFiltersMenuItem");

        WaitUntil(() => commits.ItemCount == 2);
        box.Text.Should().BeEmpty();
        Find<ToolSplitButton>(window, "AdvancedFilterButton").Image.Should().Be("FunnelPencil");
    }

    [AvaloniaTest]
    public void Branches_box_shows_the_filtered_branches_and_leaves_out_words_that_are_no_revision()
    {
        string baseBranch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("checkout", "-q", "-b", "side");
        File.WriteAllText(Path.Combine(_repo.Path, "s.txt"), "x");
        _repo.Run("add", "s.txt");
        _repo.Run("commit", "-q", "-m", "side work");
        _repo.Run("checkout", "-q", baseBranch);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        Click(window, "ShowBranchesCurrentMenuItem");
        WaitUntil(() => commits.ItemCount == 2);
        AutoCompleteBox branches = Find<AutoCompleteBox>(window, "BranchFilterBox");

        branches.Text = "side no-such-ref";
        branches.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Enter });

        WaitUntil(() => window.OwnedWindows.OfType<MessageBoxWindow>().Any());
        MessageBoxWindow warning = window.OwnedWindows.OfType<MessageBoxWindow>().Single();
        warning.Title.Should().Be("Git revision does not exist");
        warning.Close();
        WaitUntil(() => commits.ItemCount == 3);
        commits.Items.Cast<CommitListItem>().Select(item => item.Row.Subject).Should()
            .Equal("side work", "second", "first");
        Find<ToolSplitButton>(window, "ShowBranchesButton").Text.Should().Be("Filtered branches");
        TestAppBuilder.Preferences.ShowCurrentBranchOnly.Should().BeFalse();
        branches.Text.Should().Be("side");
    }

    [AvaloniaTest]
    public void The_filter_boxes_drop_downs_fit_their_longest_item_within_upstreams_bounds()
    {
        string longName = "feature/" + new string('x', 16);
        _repo.Run("branch", longName);
        // Wider than 600 pixels in few characters, of a wide letter: the ref's file has to fit in Windows' 260-character path
        // limit with the temporary folder in front of it.
        string wideName = "feature/" + new string('W', 100);
        _repo.Run("branch", wideName);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        AutoCompleteBox branches = Find<AutoCompleteBox>(window, "BranchFilterBox");
        ComboBox revisions = Find<ComboBox>(window, "RevisionFilterBox");

        // The box reads the refs when it gets the focus, as upstream's.
        branches.Focus();
        WaitUntil(() => branches.ItemsSource?.Cast<object>().Count() > 2);
        branches.Text = "xxxx";
        branches.IsDropDownOpen = true;

        Control list = PopupContent(branches);
        double fitted = DropDownWidth.For(branches, new[] { longName });
        fitted.Should().BeInRange(DropDownWidth.MinWidth + 1, DropDownWidth.MaxWidth - 1);
        WaitUntil(() => list.Width == fitted);
        branches.IsDropDownOpen = false;

        DropDownWidth.For(branches, new[] { wideName }).Should().Be(DropDownWidth.MaxWidth);
        branches.Text = "feature";
        branches.IsDropDownOpen = true;
        WaitUntil(() => list.Width == DropDownWidth.MaxWidth);
        branches.IsDropDownOpen = false;

        revisions.IsDropDownOpen = true;
        WaitUntil(() => PopupContent(revisions).Width >= DropDownWidth.MinWidth);
        PopupContent(revisions).Width.Should().BeGreaterThan(revisions.Bounds.Width);
        revisions.IsDropDownOpen = false;
    }

    private static Control PopupContent(TemplatedControl box)
        => (Control)box.GetVisualDescendants().OfType<Popup>().Single(popup => popup.Name == "PART_Popup").Child!;

    [AvaloniaTest]
    public void First_parent_and_reflog_buttons_toggle_their_filters()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);

        Click(window, "ShowFirstParentButton");

        // The toolbar is off while the grid reads the commits again, as for a user.
        WaitUntil(() => Find<ToolToggleButton>(window, "ShowReflogButton").IsEffectivelyEnabled);
        Click(window, "ShowReflogButton");

        WaitUntil(() => Find<ToolToggleButton>(window, "ShowFirstParentButton").IsChecked == true);
        WaitUntil(() => Find<ToolToggleButton>(window, "ShowReflogButton").IsChecked == true);
        ToolTip.GetTip(Find<ToolSplitButton>(window, "AdvancedFilterButton")).Should()
            .Be(string.Join(Environment.NewLine, "Show only first parent", "Show reflog"));
    }

    [AvaloniaTest]
    public void Opening_a_folder_that_is_not_a_repository_shows_an_error_dialog()
    {
        string folder = Path.Combine(Path.GetTempPath(), "xk-not-a-repo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            MainWindow window = NewWindow();
            window.Show();

            Open(window, folder);
            WaitUntil(() => window.OwnedWindows.Count == 1);

            ErrorWindow dialog = (ErrorWindow)window.OwnedWindows[0];
            Find<TextBlock>(dialog, "MessageText").Text.Should().Contain("Not a git repository");
            dialog.Close();
            window.Close();
        }
        finally
        {
            Directory.Delete(folder);
        }
    }

    // Upstream FormBrowse reads no status and no stashes of a bare repository and turns off what needs a working tree.
    [AvaloniaTest]
    public void Opening_a_bare_repository_shows_its_branch_without_an_error_and_turns_off_the_working_tree_commands()
    {
        string current = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        string bare = Path.Combine(Path.GetTempPath(), "xk-bare-" + Guid.NewGuid().ToString("N"));
        GitProcess.Run(Path.GetTempPath(), "clone", "--bare", "--recurse-submodules", "-q", _repo.Path, bare);
        try
        {
            MainWindow window = NewWindow();
            window.Show();

            Open(window, bare);
            WaitUntil(() => !Find<ToolSplitButton>(window, "SubmodulesButton").IsEnabled);
            Dispatcher.UIThread.RunJobs();

            window.OwnedWindows.Should().BeEmpty();
            window.Title.Should().Be($"{Path.GetFileName(bare)} ({current}) - Git Extensions XK");
            Find<ToolButton>(window, "CommitDialogButton").IsEnabled.Should().BeFalse();
            Find<ToolSplitButton>(window, "StashToolButton").IsEnabled.Should().BeFalse();
            Find<MenuItem>(window, "CommitMenuItem").IsEnabled.Should().BeFalse();
            Find<MenuItem>(window, "CheckoutBranchMenuItem").IsEnabled.Should().BeFalse();
            Find<MenuItem>(window, "PullMergeMenuItem").IsEnabled.Should().BeFalse();
            Find<MenuItem>(window, "GitIgnoreMenuItem").IsEnabled.Should().BeFalse();
            Find<MenuItem>(window, "CreateTagMenuItem").IsEnabled.Should().BeTrue();
            Find<ToolButton>(window, "PushButton").IsEnabled.Should().BeTrue();
            Find<MenuItem>(window, "GitGuiMenuItem").IsEnabled.Should().BeFalse();

            // Upstream's StartCommitDialog and StartCreateBranchDialog refuse a bare repository, from their hotkeys too.
            foreach (BrowseCommand command in new[] { BrowseCommand.Commit, BrowseCommand.CreateBranch })
            {
                KeyGesture gesture = Hotkeys.GestureFor(command)!;
                window.RaiseEvent(new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent, Key = gesture.Key, KeyModifiers = gesture.KeyModifiers,
                });
            }

            Dispatcher.UIThread.RunJobs();
            window.OwnedWindows.Should().BeEmpty();
            window.Close();
        }
        finally
        {
            GitProcess.DeleteFolder(bare);
        }
    }

    [AvaloniaTest]
    public void Open_shows_the_current_branch_and_the_number_of_changes_on_the_commit_button()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        MainWindow window = NewWindow();

        Open(window, _repo.Path);
        WaitUntil(() => Find<ToolButton>(window, "CommitDialogButton").Text == "Commit (1)");

        string current = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        window.Toolbar.StatusBranchText.Should().Be($"Branch: {current}");
    }

    [AvaloniaTest]
    public void Open_folder_and_terminal_need_an_open_repository()
    {
        MainWindow window = NewWindow();
        Find<Button>(window, "OpenFolderButton").IsEnabled.Should().BeFalse();
        Find<SplitButton>(window, "TerminalButton").IsEnabled.Should().BeFalse();

        Open(window, _repo.Path);

        Find<Button>(window, "OpenFolderButton").IsEnabled.Should().BeTrue();
        Find<SplitButton>(window, "TerminalButton").IsEnabled.Should().BeTrue();
    }

    [AvaloniaTest]
    public void CommitInfoPosition_should_move_the_commit_info_beside_the_grid_and_back_into_the_first_tab()
    {
        MainWindow window = NewWindow();
        CommitInfoView revisionInfo = Find<CommitInfoView>(window, "RevisionInfo");
        Border host = Find<Border>(window, "RevisionInfoHost");

        Click(window, "CommitInfoRightwardMenuItem");

        TestAppBuilder.Preferences.CommitInfoPosition.Should().Be(CommitInfoPosition.RightwardFromList);
        host.Child.Should().BeSameAs(revisionInfo);
        host.IsVisible.Should().BeTrue();
        Grid.GetColumn(host).Should().Be(2);
        Grid.GetColumn(Find<Border>(window, "RevisionGridContainer")).Should().Be(0);
        Find<TabItem>(window, "CommitInfoTab").IsVisible.Should().BeFalse();
        ToolTip.GetTip(Find<ToolSplitButton>(window, "CommitInfoPositionButton")).Should()
            .Be("Commit info right of graph");

        Click(window, "CommitInfoLeftwardMenuItem");

        Grid.GetColumn(host).Should().Be(0);
        Grid.GetColumn(Find<Border>(window, "RevisionGridContainer")).Should().Be(2);

        // The button itself moves on to the next position, as upstream's: left, then right, then below.
        Click(window, "CommitInfoPositionButton");
        Click(window, "CommitInfoPositionButton");

        TestAppBuilder.Preferences.CommitInfoPosition.Should().Be(CommitInfoPosition.BelowList);
        Find<TabItem>(window, "CommitInfoTab").Content.Should().BeSameAs(revisionInfo);
        Find<TabItem>(window, "CommitInfoTab").IsVisible.Should().BeTrue();
        host.IsVisible.Should().BeFalse();
    }

    [AvaloniaTest]
    public void ToggleSplitViewButton_should_hide_the_tabs_below_the_grid_and_remember_it()
    {
        // The layout buttons act on an open repository's panels.
        MainWindow window = NewWindow();
        Open(window, _repo.Path);
        Find<ToolToggleButton>(window, "ToggleSplitViewButton").IsChecked.Should().BeTrue();

        Click(window, "ToggleSplitViewButton");

        Find<TabControl>(window, "DetailTabs").IsVisible.Should().BeFalse();
        Find<ToolToggleButton>(window, "ToggleSplitViewButton").IsChecked.Should().BeFalse();
        TestAppBuilder.Preferences.ShowSplitViewLayout.Should().BeFalse();

        Click(window, "ToggleSplitViewButton");

        Find<TabControl>(window, "DetailTabs").IsVisible.Should().BeTrue();
        TestAppBuilder.Preferences.ShowSplitViewLayout.Should().BeTrue();
    }

    // Upstream's "Copy to clipboard" submenu is filled when the grid menu opens; the item whose text starts so is clicked.
    private static void ClickCopyItem(Window window, string caption)
    {
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.RaiseEvent(new ContextRequestedEventArgs());
        Dispatcher.UIThread.RunJobs();
        commits.ContextMenu!.Close();
        Find<MenuItem>(window, "CopyToClipboardMenuItem").Items.OfType<MenuItem>()
            .First(item => (item.Header as string)?.StartsWith(caption, StringComparison.Ordinal) == true)
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    [AvaloniaTest]
    public async Task Copy_message_puts_the_full_commit_message_on_the_clipboard()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Find<ListBox>(window, "CommitList").SelectedIndex = 0;
        WaitUntil(() => Find<InfoTextBlock>(window, "DetailMessage").PlainText.Length > 0);

        ClickCopyItem(window, "_Message");
        Task<string?> text = TopLevel.GetTopLevel(window)!.Clipboard!.TryGetTextAsync();
        WaitUntil(() => text.IsCompleted);

        (await text).Should().Contain("second").And.Contain("body line");
    }

    [AvaloniaTest]
    public async Task Copy_hash_from_the_context_menu_puts_the_selected_commit_hash_on_the_clipboard()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Find<ListBox>(window, "CommitList").SelectedIndex = 0;
        WaitUntil(() => Find<InfoTextBlock>(window, "DetailMessage").PlainText.Length > 0);

        ClickCopyItem(window, "_Commit hash");
        Task<string?> text = TopLevel.GetTopLevel(window)!.Clipboard!.TryGetTextAsync();
        WaitUntil(() => text.IsCompleted);

        (await text).Should().Be(_repo.Run("rev-parse", "HEAD").Trim());
        window.Close();
    }

    [AvaloniaTest]
    public void Selecting_a_file_of_a_commit_shows_its_diff_in_the_diff_tab()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Find<ListBox>(window, "CommitList").SelectedIndex = 0;
        ListBox files = Find<ListBox>(window, "CommitFilesList");
        WaitUntil(() => files.Items.OfType<CommitFile>().Count() == 1);

        files.SelectedItem = files.Items.OfType<CommitFile>().Single();

        DiffView diff = Find<DiffView>(window, "CommitDiff");
        WaitUntil(() => diff.Lines.Count > 0);
        diff.Lines.Should().Contain(line => line.Text == "+two");
        window.Close();
    }

    [AvaloniaTest]
    public void File_tree_tab_shows_the_folders_of_the_selected_commit_and_the_content_of_a_file()
    {
        Directory.CreateDirectory(Path.Combine(_repo.Path, "docs"));
        File.WriteAllText(Path.Combine(_repo.Path, "docs", "guide.md"), "line one\nline two\n");
        _repo.Run("add", "docs/guide.md");
        _repo.Run("commit", "-q", "-m", "docs");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);

        Find<TabControl>(window, "DetailTabs").SelectedItem = Find<TabItem>(window, "FileTreeTab");
        TreeView tree = Find<TreeView>(window, "FileTreeView");
        WaitUntil(() => tree.ItemsSource is IReadOnlyList<FileTreeNode> { Count: 2 });
        IReadOnlyList<FileTreeNode> nodes = (IReadOnlyList<FileTreeNode>)tree.ItemsSource!;
        nodes.Select(node => node.Name).Should().Equal("docs", "a.txt");

        tree.SelectedItem = nodes[0].Children[0];

        DiffView content = Find<DiffView>(window, "FileContentView");
        WaitUntil(() => content.Lines is [{ Text: "line one" }, ..]);
        content.Lines.Select(line => (line.NewNumber, line.Text)).Should()
            .Equal(("1", "line one"), ("2", "line two"), ("3", ""));
        window.Close();
    }

    [AvaloniaTest]
    public void Show_diff_of_a_commit_file_opens_the_diff_window_with_its_lines()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Find<ListBox>(window, "CommitList").SelectedIndex = 0;
        ListBox files = Find<ListBox>(window, "CommitFilesList");
        WaitUntil(() => files.Items.OfType<CommitFile>().Count() == 1);

        files.SelectedItem = files.Items.OfType<CommitFile>().Single();
        window.Toolbar.ShowCommitDiffCommand.Execute(null);
        WaitUntil(() => window.OwnedWindows.OfType<DiffWindow>().Any());

        DiffWindow diff = window.OwnedWindows.OfType<DiffWindow>().Single();
        DiffView view = Find<DiffView>(diff, "Diff");
        WaitUntil(() => view.Lines.Count > 0);
        view.Lines.Should().Contain(line => line.Text == "+two");
        diff.Title.Should().EndWith("a.txt");
        diff.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void Files_window_lists_the_files_at_head_and_the_history_of_the_selected_file()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);

        Click(window, "FilesMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<FileBrowserWindow>().Any());

        FileBrowserWindow files = window.OwnedWindows.OfType<FileBrowserWindow>().Single();
        ListBox fileList = files.FindControl<ListBox>("FileList")!;
        WaitUntil(() => fileList.ItemCount == 1);
        fileList.SelectedIndex = 0;

        ListBox history = files.FindControl<ListBox>("HistoryList")!;
        WaitUntil(() => history.ItemCount == 2);
        files.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void Blame_from_the_file_browser_opens_a_line_per_file_line()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Click(window, "FilesMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<FileBrowserWindow>().Any());
        FileBrowserWindow files = window.OwnedWindows.OfType<FileBrowserWindow>().Single();
        ListBox fileList = files.FindControl<ListBox>("FileList")!;
        WaitUntil(() => fileList.ItemCount == 1);
        fileList.SelectedIndex = 0;
        WaitUntil(() => files.FindControl<Button>("BlameButton")!.IsEffectivelyEnabled);

        Click(files, "BlameButton");
        WaitUntil(() => files.OwnedWindows.OfType<BlameWindow>().Any());
        BlameWindow blame = files.OwnedWindows.OfType<BlameWindow>().Single();
        ListBox lines = blame.FindControl<BlameView>("Blame")!.FindControl<ListBox>("BlameList")!;
        WaitUntil(() => lines.ItemCount == 1);

        // As upstream's gutter: the author's avatar (initials here, as no provider is set) beside the commit's first line.
        WaitUntil(() => lines.GetVisualDescendants().OfType<AvatarView>().Any(avatar => avatar.IsEffectivelyVisible));
        lines.GetVisualDescendants().OfType<AvatarView>().Single().InitialsText.Should().Be("Te");

        blame.Close();
        files.Close();
        window.Close();
    }

    [AvaloniaTest]
    public void Merge_button_merges_the_selected_branch_into_the_current_one()
    {
        string baseBranch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("checkout", "-q", "-b", "feature");
        File.WriteAllText(Path.Combine(_repo.Path, "f.txt"), "x");
        _repo.Run("add", "f.txt");
        _repo.Run("commit", "-q", "-m", "feature work");
        _repo.Run("checkout", "-q", baseBranch);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        TreeView branches = Find<TreeView>(window, "BranchTreeView");
        WaitUntil(() => BranchNode(branches, "feature") is not null);

        branches.SelectedItem = BranchNode(branches, "feature");
        Find<MenuItem>(window, "MergeMenuItem").IsEnabled.Should().BeTrue();
        Click(window, "TreeMergeMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<MergeBranchWindow>().SingleOrDefault()?.MergeLoaded.IsCompleted == true);
        MergeBranchWindow merge = window.OwnedWindows.OfType<MergeBranchWindow>().Single();
        merge.Dialog.Branch.Should().Be("feature");
        Click(merge, "MergeButton");
        WaitUntil(() => window.Toolbar.OperationStatusText == "Merged feature");

        _repo.Run("log", "-1", "--format=%s").Trim().Should().Be("feature work");
        WaitUntil(() => !window.IsBusy);
        window.Close();
    }

    [AvaloniaTest]
    public void Checkout_with_local_changes_asks_and_can_stash_them_across_the_checkout()
    {
        TestAppBuilder.Preferences.AutoPopStashAfterCheckoutBranch = true;
        string baseBranch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("branch", "other");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "local edit");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        TreeView branches = Find<TreeView>(window, "BranchTreeView");
        WaitUntil(() =>
            BranchNode(branches, "other") is not null &&
            Find<ToolButton>(window, "CommitDialogButton").Text == "Commit (1)");
        branches.SelectedItem = BranchNode(branches, "other");

        Click(window, "TreeCheckoutMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<CheckoutBranchWindow>().Any());
        CheckoutBranchWindow dialog = window.OwnedWindows.OfType<CheckoutBranchWindow>().Single();
        Find<RadioButton>(dialog, "StashRadio").IsChecked = true;
        Find<CheckBox>(dialog, "SetAsDefaultCheck").IsChecked = true;
        Click(dialog, "CheckoutButton");

        WaitUntil(() => _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim() == "other"
                        && _repo.ReadFile("a.txt") == "local edit" && !window.IsBusy);
        _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim().Should().Be("other").And.NotBe(baseBranch);
        File.ReadAllText(Path.Combine(_repo.Path, "a.txt")).Should().Be("local edit");
        _repo.Run("stash", "list").Trim().Should().BeEmpty();
        TestAppBuilder.Preferences.CheckoutBranchAction.Should().Be(GitCommands.LocalChangesAction.Stash);
        TestAppBuilder.Preferences.AutoPopStashAfterCheckoutBranch = null;
        TestAppBuilder.Preferences.CheckoutBranchAction = GitCommands.LocalChangesAction.DontChange;
    }

    [AvaloniaTest]
    public void Checkout_this_commit_detaches_head_at_the_selected_commit()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedIndex = 1;
        WaitUntil(() => Find<MenuItem>(window, "CheckoutCommitMenuItem").IsEnabled);

        Click(window, "CheckoutCommitMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<CheckoutRevisionWindow>().SingleOrDefault()?.RevisionLoaded.IsCompleted == true);
        Click(window.OwnedWindows.OfType<CheckoutRevisionWindow>().Single(), "CheckoutButton");

        WaitUntil(() =>
            window.Toolbar.OperationStatusText.StartsWith("Checked out",
                StringComparison.Ordinal));
        _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim().Should().Be("HEAD");
        _repo.Run("log", "-1", "--format=%s").Trim().Should().Be("first");
        WaitUntil(() => window.Toolbar.StatusBranchText == "");
    }

    [AvaloniaTest]
    public void Stash_and_pop_from_the_window_restore_the_change()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        Click(window, "RefreshButton");
        ToolButton commit = Find<ToolButton>(window, "CommitDialogButton");
        WaitUntil(() => commit.Text == "Commit (1)");

        TreeView tree = Find<TreeView>(window, "BranchTreeView");
        tree.SelectedItem = Root(tree, RepoObjectKind.StashesRoot);
        Click(window, "TreeStashAllMenuItem");
        WaitUntil(() => window.Toolbar.OperationStatusText == "Stashed");
        WaitUntil(() => commit.Text == "Commit (0)");
        _repo.Run("stash", "list").Should().Contain("stash@{0}");

        WaitUntil(() => Root(tree, RepoObjectKind.StashesRoot)?.Children.Count == 1);
        tree.SelectedItem = Root(tree, RepoObjectKind.StashesRoot)!.Children[0];
        Click(window, "TreePopStashMenuItem");
        WaitUntil(() => window.Toolbar.OperationStatusText == "Stash popped");
        WaitUntil(() => commit.Text == "Commit (1)");
        File.ReadAllText(Path.Combine(_repo.Path, "a.txt")).Should().Be("changed");
    }

    [AvaloniaTest]
    public void Refresh_shows_a_branch_created_outside_the_app()
    {
        MainWindow window = NewWindow();
        Open(window, _repo.Path);
        TreeView branches = Find<TreeView>(window, "BranchTreeView");
        WaitUntil(() => BranchNode(branches, _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim()) is not null);

        _repo.Run("branch", "team/external");
        Click(window, "RefreshButton");

        WaitUntil(() => BranchNode(branches, "team/external") is not null);
        ((IReadOnlyList<RepoObjectNode>)branches.ItemsSource!)[0].Children.Should()
            .Contain(node => node.Kind == RepoObjectKind.Folder && node.Text == "team");
    }

    [AvaloniaTest]
    public void Reset_hard_from_the_context_menu_asks_first_and_moves_the_branch_back()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        WaitUntil(() => commits.ItemCount == 2);
        commits.SelectedIndex = 1;

        Click(window, "ResetCurrentBranchMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<ResetCurrentBranchWindow>().Any());
        ResetCurrentBranchWindow reset = window.OwnedWindows.OfType<ResetCurrentBranchWindow>().Single();
        WaitUntil(() => reset.ResetLoaded.IsCompleted);
        Find<RadioButton>(reset, "SoftRadio").IsChecked.Should().BeTrue();
        Find<RadioButton>(reset, "HardRadio").IsChecked = true;
        Click(reset, "OkButton");
        WaitUntil(() => reset.OwnedWindows.OfType<MessageBoxWindow>().Any());
        MessageBoxWindow question = reset.OwnedWindows.OfType<MessageBoxWindow>().Single();
        question.Title.Should().Be("Reset branch");
        Click(question, "YesButton");

        WaitUntil(() =>
            window.Toolbar.OperationStatusText.StartsWith("Reset to",
                StringComparison.Ordinal));
        _repo.Run("log", "-1", "--format=%s").Trim().Should().Be("first");
    }

    [AvaloniaTest]
    public void Reflog_window_lists_the_head_history()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        WaitUntil(() => Find<MenuItem>(window, "ReflogMenuItem").IsEnabled);

        Click(window, "ReflogMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<ReflogWindow>().Any());
        ReflogWindow reflog = window.OwnedWindows.OfType<ReflogWindow>().Single();
        ListBox entries = Find<ListBox>(reflog, "EntryList");
        WaitUntil(() => entries.ItemCount > 0);

        entries.ItemCount.Should().BeGreaterThan(1);
        reflog.Close();
    }

    [AvaloniaTest]
    public void Create_and_delete_a_tag_from_the_window()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        TreeView tree = Find<TreeView>(window, "BranchTreeView");

        Click(window, "CreateTagMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<CreateTagWindow>().SingleOrDefault()?.TagLoaded.IsCompleted == true);
        CreateTagWindow create = window.OwnedWindows.OfType<CreateTagWindow>().Single();
        Find<TextBox>(create, "textBoxTagName").Text = "v1.0";
        Click(create, "Ok");
        WaitUntil(() => Root(tree, RepoObjectKind.TagsRoot)?.Children.Count == 1);
        _repo.Run("tag", "--list").Trim().Should().Be("v1.0");

        tree.SelectedItem = Root(tree, RepoObjectKind.TagsRoot)!.Children[0];
        Click(window, "TreeDeleteMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<DeleteTagWindow>().Any());
        DeleteTagWindow delete = window.OwnedWindows.OfType<DeleteTagWindow>().Single();
        Find<ComboBox>(delete, "Tags").Text.Should().Be("v1.0", "upstream's window opens with the tag");
        Click(delete, "Ok");
        WaitUntil(() => Root(tree, RepoObjectKind.TagsRoot)?.Children.Count == 0);
        _repo.Run("tag", "--list").Trim().Should().BeEmpty();
    }

    [AvaloniaTest]
    public void Create_branch_here_asks_for_a_name_and_checks_out_the_new_branch_at_the_selected_commit()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedIndex = 1;
        WaitUntil(() => Find<MenuItem>(window, "CreateBranchHereMenuItem").IsEnabled);

        Click(window, "CreateBranchHereMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<CreateBranchWindow>().SingleOrDefault()?.BranchLoaded.IsCompleted == true);
        CreateBranchWindow create = window.OwnedWindows.OfType<CreateBranchWindow>().Single();
        Find<TextBox>(create, "BranchNameBox").Text = "from-first";
        Click(create, "CreateButton");

        WaitUntil(() => window.Toolbar.OperationStatusText == "Created from-first");
        _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim().Should().Be("from-first");
        _repo.Run("log", "-1", "--format=%s").Trim().Should().Be("first");
    }

    [AvaloniaTest]
    public void Control_space_opens_the_commit_window()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);

        KeyGesture commit = Hotkeys.GestureFor(BrowseCommand.Commit)!;
        window.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = commit.Key, KeyModifiers = commit.KeyModifiers,
        });

        WaitUntil(() => window.OwnedWindows.OfType<CommitWindow>().Any());
        window.OwnedWindows.OfType<CommitWindow>().Single().Close();
    }

    [AvaloniaTest]
    public void Commit_window_lists_unstaged_and_staged_files_apart_and_shows_the_selected_diff()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        File.WriteAllText(Path.Combine(_repo.Path, "staged.txt"), "content");
        _repo.Run("add", "staged.txt");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        ListBox staged = Find<ListBox>(commit, "StagedList");

        WaitUntil(() => unstaged.ItemCount == 1 && staged.ItemCount == 1);
        unstaged.SelectedIndex = 0;

        DiffView diff = Find<DiffView>(commit, "Diff");
        WaitUntil(() => diff.Lines.Any(line => line.Text == "+changed"));
        commit.Close();
    }

    [AvaloniaTest]
    public void Stage_selected_lines_stages_only_the_chosen_edit_of_a_file()
    {
        string file = Path.Combine(_repo.Path, "lines.txt");
        File.WriteAllLines(file, Enumerable.Range(1, 20).Select(i => $"line {i}"));
        _repo.Run("add", "lines.txt");
        _repo.Run("commit", "-q", "-m", "lines");
        File.WriteAllLines(file, Enumerable.Range(1, 20).Select(i => i is 2 or 19 ? $"line {i} changed" : $"line {i}"));
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;
        DiffView diff = Find<DiffView>(commit, "Diff");
        WaitUntil(() => diff.Lines.Any(line => line.Text == "+line 2 changed"));

        DiffTextView diffList = diff.FindControl<DiffTextView>("DiffList")!;
        List<DiffLineItem> lines = [.. diff.Lines];
        diffList.SelectLines(lines.FindIndex(line => line.Text == "-line 2"),
            lines.FindIndex(line => line.Text == "+line 2 changed"));
        ClickDiffMenuItem(diff, "StageLinesMenuItem");

        WaitUntil(() => window.Toolbar.OperationStatusText == "Staged selected lines");
        string staged = _repo.Run("diff", "--cached", "lines.txt");
        staged.Should().Contain("+line 2 changed").And.NotContain("line 19 changed");
        _repo.Run("diff", "lines.txt").Should().Contain("+line 19 changed").And.NotContain("line 2 changed");
        commit.Close();
    }

    [AvaloniaTest]
    public void Stage_selected_lines_of_an_untracked_file_adds_the_file_with_only_those_lines()
    {
        File.WriteAllLines(Path.Combine(_repo.Path, "new.txt"), Enumerable.Range(1, 5).Select(i => $"line {i}"));
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;
        DiffView diff = Find<DiffView>(commit, "Diff");
        WaitUntil(() => diff.Lines.Any(line => line.Text == "line 5"));

        SelectDiffLines(diff, "line 2", "line 3");
        ClickDiffMenuItem(diff, "StageLinesMenuItem");

        WaitUntil(() => window.Toolbar.OperationStatusText == "Staged selected lines");
        _repo.Run("show", ":new.txt").ReplaceLineEndings("\n").Should().Be("line 2\nline 3\n");
        File.ReadAllLines(Path.Combine(_repo.Path, "new.txt")).Should().HaveCount(5);
        commit.Close();
    }

    [AvaloniaTest]
    public void Unstage_selected_lines_of_an_added_file_keeps_the_file_and_the_other_lines_staged()
    {
        File.WriteAllLines(Path.Combine(_repo.Path, "new.txt"), Enumerable.Range(1, 5).Select(i => $"line {i}"));
        _repo.Run("add", "new.txt");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox staged = Find<ListBox>(commit, "StagedList");
        WaitUntil(() => staged.ItemCount == 1);
        staged.SelectedIndex = 0;
        DiffView diff = Find<DiffView>(commit, "Diff");
        WaitUntil(() => diff.Lines.Any(line => line.Text == "line 5"));

        SelectDiffLines(diff, "line 3");
        ClickDiffMenuItem(diff, "UnstageLinesMenuItem");

        WaitUntil(() => window.Toolbar.OperationStatusText == "Unstaged selected lines");
        _repo.Run("show", ":new.txt").ReplaceLineEndings("\n").Should().Be("line 1\nline 2\nline 4\nline 5\n");
        commit.Close();
    }

    [AvaloniaTest]
    public void Reset_file_to_the_index_asks_first_and_restores_the_file_when_confirmed()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;

        UiClicks.Raise(unstaged.ContextMenu!.FindControl<MenuItem>("tsmiResetFileToParent")!, MenuItem.ClickEvent);
        WaitUntil(() => commit.OwnedWindows.OfType<ResetChangesWindow>().Any());
        Click(commit.OwnedWindows.OfType<ResetChangesWindow>().Single(), "ResetButton");

        WaitUntil(() => unstaged.ItemCount == 0);
        File.ReadAllText(Path.Combine(_repo.Path, "a.txt")).Should().Be("two");
    }

    [AvaloniaTest]
    public void Control_enter_in_the_message_box_commits_the_staged_changes_and_closes_the_window()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        _repo.Run("add", "new.txt");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        TextBox message = Find<TextBox>(commit, "CommitMessageBox");
        message.Text = "via shortcut";

        message.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, KeyModifiers = Hotkeys.CommandModifier,
        });

        WaitUntil(() => window.Toolbar.OperationStatusText == "Committed");
        _repo.Run("log", "-1", "--format=%s").Trim().Should().Be("via shortcut");
        WaitUntil(() => !window.OwnedWindows.OfType<CommitWindow>().Any());
    }

    [AvaloniaTest]
    public void Stage_all_stages_every_change_in_the_list()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        WaitUntil(() => Find<ListBox>(commit, "UnstagedList").ItemCount == 2);

        Click(commit, "StageAllButton");

        WaitUntil(() => window.Toolbar.OperationStatusText == "Staged");
        WaitUntil(() => Find<ListBox>(commit, "StagedList").ItemCount == 2);
        _repo.Run("diff", "--cached", "--name-only").Trim().Split('\n').Should().BeEquivalentTo(["a.txt", "new.txt"]);
        commit.Close();
    }

    [AvaloniaTest]
    public void Commit_and_push_publishes_the_commit_to_origin()
    {
        string remote = Path.Combine(Path.GetTempPath(), "xk-remote-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(remote);
        try
        {
            GitProcess.Run(remote, "init", "--bare", "-q");
            string branch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
            _repo.Run("remote", "add", "origin", remote);
            _repo.Run("push", "-q", "-u", "origin", branch);
            File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
            _repo.Run("add", "new.txt");
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);
            CommitWindow commit = OpenCommitWindow(window);
            WaitUntil(() => Find<Button>(commit, "CommitAndPushButton").IsEnabled);
            Find<TextBox>(commit, "CommitMessageBox").Text = "pushed change";

            Click(commit, "CommitAndPushButton");

            WaitUntil(() => window.Toolbar.OperationStatusText == "Pushed");
            GitProcess.Run(remote, "log", "-1", "--format=%s", branch).Trim().Should().Be("pushed change");
        }
        finally
        {
            GitProcess.DeleteFolder(remote);
        }
    }

    [AvaloniaTest]
    public void Push_shows_git_output_in_the_process_window_and_reports_done()
    {
        string remote = Path.Combine(Path.GetTempPath(), "xk-remote-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(remote);

        // Else the window closes itself after the push, which a fast git ends before the test looks for the window.
        bool closeProcessDialog = TestAppBuilder.Preferences.CloseProcessDialog;
        TestAppBuilder.Preferences.CloseProcessDialog = false;
        try
        {
            GitProcess.Run(remote, "init", "--bare", "-q");
            _repo.Run("remote", "add", "origin", remote);
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);

            PressQuickPush(window);

            // The remote has no branch yet, so upstream's "new branch for the remote" question comes first.
            WaitUntil(() => window.OwnedWindows.OfType<ConfirmWindow>().Any());
            Click(window.OwnedWindows.OfType<ConfirmWindow>().Single(), "ConfirmButton");

            // Then whether the branch, which tracks none, should track the new one.
            WaitUntil(() => window.OwnedWindows.OfType<MessageBoxWindow>().Any());
            Click(window.OwnedWindows.OfType<MessageBoxWindow>().Single(), "YesButton");
            WaitUntil(() => window.OwnedWindows.OfType<ProcessWindow>().Any());
            ProcessWindow process = window.OwnedWindows.OfType<ProcessWindow>().Single();
            WaitUntil(() => process.ViewModel.StateImage == "StatusBadgeSuccess");

            Find<ListBox>(process, "OutputList").ItemCount.Should().BeGreaterThan(0);
            Find<Button>(process, "OkButton").IsEffectivelyEnabled.Should().BeTrue();
            Find<Button>(process, "AbortButton").IsEffectivelyEnabled.Should().BeFalse();
            process.Title.Should().Be("Done", "upstream's title tells the result once the command has ended");
            process.Close();
        }
        finally
        {
            TestAppBuilder.Preferences.CloseProcessDialog = closeProcessDialog;
            GitProcess.DeleteFolder(remote);
        }
    }

    [AvaloniaTest]
    public void A_rejected_push_offers_upstreams_choices_and_pushes_again_after_the_pull()
    {
        string remote = Path.Combine(Path.GetTempPath(), "xk-remote-" + Guid.NewGuid().ToString("N"));
        string other = Path.Combine(Path.GetTempPath(), "xk-other-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(remote);
        try
        {
            GitProcess.Run(remote, "init", "--bare", "-q");
            string branch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
            _repo.Run("remote", "add", "origin", remote);
            _repo.Run("push", "-q", "-u", "origin", branch);
            GitProcess.Run(Path.GetTempPath(), "clone", "-q", remote, other);
            File.WriteAllText(Path.Combine(other, "theirs.txt"), "theirs");
            GitProcess.Run(other, "add", "theirs.txt");
            GitProcess.Run(other, "-c", "user.name=Other", "-c", "user.email=other@example.com", "commit", "-q", "-m",
                "theirs");
            GitProcess.Run(other, "push", "-q", "origin", branch);
            File.WriteAllText(Path.Combine(_repo.Path, "ours.txt"), "ours");
            _repo.Run("add", "ours.txt");
            _repo.Run("commit", "-q", "-m", "ours");
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);

            PressQuickPush(window);

            WaitUntil(() => window.OwnedWindows.OfType<ProcessWindow>().Any());
            ProcessWindow process = window.OwnedWindows.OfType<ProcessWindow>().Single();
            WaitUntil(() => process.OwnedWindows.OfType<MessageBoxWindow>().Any());
            MessageBoxWindow question = process.OwnedWindows.OfType<MessageBoxWindow>().Single();
            question.Title.Should().Be("Push was rejected from \"origin\"");
            Find<TextBlock>(question, "HeadingText").Text.Should().Be(PushRejection.MergeHeading);
            List<Button> links = [.. Find<StackPanel>(question, "CommandLinksPanel").Children.OfType<Button>()];
            links.Select(button => button.GetLogicalDescendants().OfType<AccessText>().Single().Text).Should().Equal(
                "_Pull with the default pull action (merge)", "Pull with _rebase", "Pull with _merge",
                "_Force push with lease");
            UiClicks.Raise(links[1], Button.ClickEvent);

            WaitUntil(() => window.Toolbar.OperationStatusText == "Pushed");
            GitProcess.Run(remote, "log", "--format=%s", branch).Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Take(2).Should().Equal("ours", "theirs");
            TestAppBuilder.Preferences.AutoPullOnPushRejectedAction.Should().BeNull();
            process.Close();
        }
        finally
        {
            GitProcess.DeleteFolder(remote);
            GitProcess.DeleteFolder(other);
        }
    }

    [AvaloniaTest]
    public void Push_dialog_pushes_the_chosen_branch_with_lease()
    {
        string remote = Path.Combine(Path.GetTempPath(), "xk-remote-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(remote);
        try
        {
            GitProcess.Run(remote, "init", "--bare", "-q");
            string branch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
            _repo.Run("remote", "add", "origin", remote);
            _repo.Run("push", "-q", "-u", "origin", branch);
            _repo.Run("commit", "-q", "--amend", "-m", "rewritten");
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);
            WaitUntil(() => Find<MenuItem>(window, "PushDialogMenuItem").IsEnabled);

            Click(window, "PushDialogMenuItem");
            WaitUntil(() => window.OwnedWindows.OfType<PushWindow>().Any());
            PushWindow dialog = window.OwnedWindows.OfType<PushWindow>().Single();
            Find<ComboBox>(dialog, "RemotesBox").SelectedItem.Should().Be("origin");
            Find<ComboBox>(dialog, "BranchBox").SelectedItem.Should().Be(branch);
            Click(dialog, "ShowOptionsLink");
            Find<CheckBox>(dialog, "ForceWithLeaseCheck").IsChecked = true;
            Click(dialog, "PushButton");

            WaitUntil(() => window.Toolbar.OperationStatusText == "Pushed");
            GitProcess.Run(remote, "log", "-1", "--format=%s", branch).Trim().Should().Be("rewritten");
        }
        finally
        {
            GitProcess.DeleteFolder(remote);
        }
    }

    [AvaloniaTest]
    public void Staging_and_committing_from_the_commit_window_adds_a_commit()
    {
        // Both: the commit leaves nothing unstaged, which closes the window too unless CloseCommitDialogAfterLastCommit is off.
        TestAppBuilder.Preferences.CloseCommitDialogAfterCommit = false;
        TestAppBuilder.Preferences.CloseCommitDialogAfterLastCommit = false;
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);

        unstaged.SelectedIndex = 0;
        Click(commit, "StageButton");
        WaitUntil(() => window.Toolbar.OperationStatusText == "Staged");
        WaitUntil(() => Find<ListBox>(commit, "StagedList").ItemCount == 1);

        Find<TextBox>(commit, "CommitMessageBox").Text = "add new";
        WaitUntil(() => Find<Button>(commit, "CommitButton").IsEnabled);
        Click(commit, "CommitButton");
        WaitUntil(() => window.Toolbar.OperationStatusText == "Committed");

        _repo.Run("log", "-1", "--format=%s").Trim().Should().Be("add new");
        Find<TextBox>(commit, "CommitMessageBox").Text.Should().BeEmpty();
        window.OwnedWindows.OfType<CommitWindow>().Should().ContainSingle("the preference keeps the window open");
        commit.Close();
    }

    // Staging reads only the changed files, as upstream's commit window; the grid's selected index row still shows them.
    [AvaloniaTest]
    public void Staging_in_the_commit_window_shows_the_file_in_the_selected_index_row()
    {
        TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = true;
        try
        {
            File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);
            ListBox commits = Find<ListBox>(window, "CommitList");
            WaitUntil(() => commits.Items.Cast<CommitListItem>().Any(item => item.Row.Hash == ArtificialCommits.IndexHash));
            commits.SelectedItem = commits.Items.Cast<CommitListItem>().First(item => item.Row.Hash == ArtificialCommits.IndexHash);
            ListBox files = Find<ListBox>(window, "CommitFilesList");
            CommitWindow commit = OpenCommitWindow(window);
            ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
            WaitUntil(() => unstaged.ItemCount == 1);

            unstaged.SelectedIndex = 0;
            Click(commit, "StageButton");

            WaitUntil(() => Find<ListBox>(commit, "StagedList").ItemCount == 1);
            WaitUntil(() => files.Items.OfType<CommitFile>().Any(file => file.Path == "new.txt"));
            commit.Close();
        }
        finally
        {
            TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = false;
        }
    }

    [AvaloniaTest]
    public void A_message_typed_in_a_closed_commit_window_is_offered_again()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow first = OpenCommitWindow(window);
        Find<TextBox>(first, "CommitMessageBox").Text = "half written";
        first.Close();

        CommitWindow second = OpenCommitWindow(window);

        WaitUntil(() => Find<TextBox>(second, "CommitMessageBox").Text == "half written");
        second.Close();
    }

    [AvaloniaTest]
    public void The_draft_is_kept_where_upstream_keeps_it_and_a_stopped_merge_starts_from_git_s_message()
    {
        string baseBranch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("checkout", "-q", "-b", "other");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "theirs");
        _repo.Run("commit", "-q", "-am", "theirs");
        _repo.Run("checkout", "-q", baseBranch);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "ours");
        _repo.Run("commit", "-q", "-am", "ours");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow first = OpenCommitWindow(window);
        Find<TextBox>(first, "CommitMessageBox").Text = "draft text";
        first.Close();
        WaitUntil(() => first.SavedDraft is null or { IsCompleted: true });
        File.ReadAllText(Path.Combine(_repo.Path, ".git", "COMMITMESSAGE")).Should().Be("draft text");

        GitProcess.RunAllowingFailure(_repo.Path, "merge", "other");
        Click(window, "RefreshButton");
        WaitUntil(() => Find<Border>(window, "StateBanner").IsVisible);
        CommitWindow second = OpenCommitWindow(window);

        WaitUntil(() =>
            (Find<TextBox>(second, "CommitMessageBox").Text ?? "").StartsWith("Merge branch 'other'",
                StringComparison.Ordinal));
        second.Close();
    }

    [AvaloniaTest]
    public void Conflicts_window_resolves_a_conflict_with_their_version()
    {
        string baseBranch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("checkout", "-q", "-b", "other");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "theirs");
        _repo.Run("commit", "-q", "-am", "theirs");
        _repo.Run("checkout", "-q", baseBranch);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "ours");
        _repo.Run("commit", "-q", "-am", "ours");
        GitProcess.RunAllowingFailure(_repo.Path, "merge", "other");
        _repo.Run("config", "merge.tool", "fake");
        _repo.Run("config", "merge.guitool", "fake");
        _repo.Run("config", "mergetool.fake.path", ConflictsWindowTests.GitPath());
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        WaitUntil(() => Find<Border>(window, "StateBanner").IsVisible);

        Click(window, "ResolveConflictsButton");
        WaitUntil(() => window.OwnedWindows.OfType<ConflictsWindow>().Any());
        ConflictsWindow conflicts = window.OwnedWindows.OfType<ConflictsWindow>().Single();
        WaitUntil(() => conflicts.ConflictsLoaded.IsCompleted);
        conflicts.Conflicts.Select(conflict => conflict.Filename).Should().Equal("a.txt");
        Click(conflicts, "ChooseRemoteMenuItem");

        WaitUntil(() => conflicts.OwnedWindows.OfType<ConfirmWindow>().Any());
        Click(conflicts.OwnedWindows.OfType<ConfirmWindow>().Single(), "CancelButton");
        WaitUntil(() => !conflicts.IsVisible);
        File.ReadAllText(Path.Combine(_repo.Path, "a.txt")).Should().Be("theirs");
    }

    [AvaloniaTest]
    public void Add_file_to_gitignore_in_the_commit_window_adds_the_untracked_file()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "notes.txt"), "scratch");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;

        UiClicks.Raise(unstaged.ContextMenu!.FindControl<MenuItem>("tsmiAddFileToGitIgnore")!, MenuItem.ClickEvent);
        WaitUntil(() => commit.OwnedWindows.OfType<AddToGitIgnoreWindow>().Any());
        AddToGitIgnoreWindow ignore = commit.OwnedWindows.OfType<AddToGitIgnoreWindow>().Single();
        Find<TextBox>(ignore, "FilePattern").Text.Should().Be("/notes.txt");
        Click(ignore, "AddToIgnore");

        WaitUntil(() =>
            unstaged.ItemCount == 1 && unstaged.Items.OfType<FileChange>().Single().Path == ".gitignore");
        File.ReadAllText(Path.Combine(_repo.Path, ".gitignore")).Should().Be("/notes.txt" + Environment.NewLine);
        commit.Close();
    }

    [AvaloniaTest]
    public void Manage_on_a_remote_opens_the_remotes_window_on_it()
    {
        _repo.Run("remote", "add", "first", Path.GetTempPath());
        _repo.Run("remote", "add", "second", Path.GetTempPath());
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        TreeView tree = Find<TreeView>(window, "BranchTreeView");
        WaitUntil(() => Root(tree, RepoObjectKind.RemotesRoot)?.Children.Count == 2);
        tree.SelectedItem = Root(tree, RepoObjectKind.RemotesRoot)!.Children.Single(node => node.Name == "second");

        Click(window, "TreeManageRemoteMenuItem");

        WaitUntil(() => window.OwnedWindows.OfType<RemotesWindow>().SingleOrDefault()?.RemotesLoaded.IsCompleted == true);
        RemotesWindow remotes = window.OwnedWindows.OfType<RemotesWindow>().Single();
        remotes.Dialog.Selected!.Name.Should().Be("second");
        remotes.Close();
    }

    [AvaloniaTest]
    public void Activating_the_window_picks_up_a_file_changed_outside_the_app()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ToolButton commit = Find<ToolButton>(window, "CommitDialogButton");
        commit.Text.Should().Be("Commit (0)", "as upstream, the count shows once the changes are read");
        Thread.Sleep(TimeSpan.FromSeconds(2.1));

        Window other = new();
        other.Show();
        other.Activate();
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "edited elsewhere");
        window.Activate();
        other.Close();

        WaitUntil(() => commit.Text == "Commit (1)");
    }

    [AvaloniaTest]
    public void Worktrees_menu_opens_upstreams_worktree_window()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);

        Click(window, "WorktreesMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<WorktreesWindow>().Any());
        WorktreesWindow worktrees = window.OwnedWindows.OfType<WorktreesWindow>().Single();
        WaitUntil(() => worktrees.WorktreesLoaded.IsCompleted);

        worktrees.Title.Should().Be("Existing worktrees");
        worktrees.Worktrees.Should().ContainSingle();
        worktrees.Close();

        // Upstream's drop-down: the worktrees by folder name, the open one checked and disabled, then its three items.
        Button button = Find<Button>(window, "WorktreesButton");
        MenuFlyout flyout = (MenuFlyout)button.Flyout!;
        flyout.ShowAt(button);
        WaitUntil(() => flyout.Items.Count == 5);
        List<MenuItem> items = [.. flyout.Items.OfType<MenuItem>()];
        items.Select(item => item.Header as string ?? (item.Header as TextBlock)?.Text).Should().Equal(
            $"{Path.GetFileName(_repo.Path)} ({_repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim()})",
            "Create worktree...", "Prune worktrees", "Manage worktrees...");
        items[0].IsChecked.Should().BeTrue();
        items[0].IsEnabled.Should().BeFalse();
        flyout.Hide();
    }

    [AvaloniaTest]
    public void Settings_window_saves_the_theme_and_changed_git_config_values()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        TestAppBuilder.GitConfig.Set(ConfigScope.Global, "user.email", "kept@example.com");

        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        SettingsSourceHeader configLevels = settings.SourceHeaderOf(Find<TabItem>(settings, "GitConfigTab"));
        configLevels.Levels.Should().Equal(GitExtensions.Extensibility.Settings.SettingLevel.Effective,
            GitExtensions.Extensibility.Settings.SettingLevel.Local,
            GitExtensions.Extensibility.Settings.SettingLevel.Global,
            GitExtensions.Extensibility.Settings.SettingLevel.SystemWide);
        Find<TextBox>(settings, "UserEmailBox").Text.Should().Be("kept@example.com", "the effective value shows first");
        ComboBox themes = Find<ComboBox>(settings, "ThemeBox");
        themes.SelectedItem = themes.Items.OfType<ThemeOption>().Single(option => option.Id == ThemeId.DefaultDark);
        Find<CheckBox>(settings, "ColorblindCheck").IsChecked = true;
        configLevels.Level = GitExtensions.Extensibility.Settings.SettingLevel.Local;
        WaitUntil(() => Find<TextBox>(settings, "UserEmailBox").Text == "");
        Find<TextBox>(settings, "UserNameBox").Text = "Repo Author";
        Click(settings, "SaveButton");

        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());
        TestAppBuilder.Preferences.Theme.Should().Be(ThemeId.DefaultDark);
        TestAppBuilder.Preferences.ThemeVariations.Should().Equal(ThemeVariations.Colorblind);
        TestAppBuilder.GitConfig.Get(ConfigScope.Local, "user.name").Should().Be("Repo Author");
        TestAppBuilder.GitConfig.Get(ConfigScope.Global, "user.email").Should().Be("kept@example.com");
        WaitUntil(() => Avalonia.Application.Current!.RequestedThemeVariant == Avalonia.Styling.ThemeVariant.Dark);

        // Upstream's dark.css panel and editor backgrounds.
        Avalonia.Application.Current!.Resources["PanelBackgroundBrush"].Should()
            .BeAssignableTo<Avalonia.Media.ISolidColorBrush>().Which.Color.Should()
            .Be(Avalonia.Media.Color.Parse("#323232"));
        Avalonia.Application.Current!.Resources["EditorBackgroundBrush"].Should()
            .BeAssignableTo<Avalonia.Media.ISolidColorBrush>().Which.Color.Should()
            .Be(Avalonia.Media.Color.Parse("#323232"));

        // The colors come from upstream's dark.css with its colorblind variation (.RemoteBranch.colorblind).
        object? remoteLabel = RefLabelBrushConverter.Instance.Convert(RefKind.RemoteBranch, typeof(object), null,
            System.Globalization.CultureInfo.InvariantCulture);
        remoteLabel.Should().BeAssignableTo<Avalonia.Media.ISolidColorBrush>()
            .Which.Color.Should().Be(Avalonia.Media.Color.Parse("#0080ff"));

        // Back to the default theme, so the colors of the next tests do not depend on this one.
        TestAppBuilder.Preferences.Theme = ThemeId.DefaultLight;
        TestAppBuilder.Preferences.ThemeVariations = [];
        Click(OpenSettings(window), "SaveButton");
        WaitUntil(() => Avalonia.Application.Current!.RequestedThemeVariant == Avalonia.Styling.ThemeVariant.Light);
    }

    [AvaloniaTest]
    public void Settings_git_config_saves_the_credential_helper_editor_and_line_endings()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        TestAppBuilder.GitConfig.Set(ConfigScope.Global, "core.autocrlf", "input");
        TestAppBuilder.GitConfig.SetMultiple(ConfigScope.Local, "credential.helper", "", "store");

        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        SettingsSourceHeader levels = settings.SourceHeaderOf(Find<TabItem>(settings, "GitConfigTab"));
        ComboBox helpers = Find<ComboBox>(settings, "CredentialHelperBox");
        helpers.IsVisible.Should()
            .BeFalse("upstream hides the effective credential helper, which has only its last value");

        levels.Level = GitExtensions.Extensibility.Settings.SettingLevel.Local;
        WaitUntil(() => helpers.IsVisible);
        helpers.IsEnabled.Should().BeFalse("several values are shown, not edited");
        helpers.Text.Should().Be(", store");
        Find<RadioButton>(settings, "AutoCrlfTrueRadio").IsChecked = true;

        levels.Level = GitExtensions.Extensibility.Settings.SettingLevel.Global;
        WaitUntil(() => helpers.IsEnabled);
        Find<RadioButton>(settings, "AutoCrlfInputRadio").IsChecked.Should().BeTrue();
        WaitUntil(() => helpers.ItemCount > 0);
        helpers.Items.Should().Contain("store");
        helpers.Text = "store";
        Find<ComboBox>(settings, "EditorBox").Text = "vi";
        Find<RadioButton>(settings, "AutoCrlfNotSetRadio").IsChecked = true;
        Click(settings, "SaveButton");

        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());
        TestAppBuilder.GitConfig.Get(ConfigScope.Global, "credential.helper").Should().Be("store");
        TestAppBuilder.GitConfig.Get(ConfigScope.Global, "core.editor").Should().Be("vi");
        TestAppBuilder.GitConfig.Get(ConfigScope.Global, "core.autocrlf").Should().BeEmpty();
        TestAppBuilder.GitConfig.Get(ConfigScope.Local, "core.autocrlf").Should().Be("true");
        TestAppBuilder.GitConfig.Get(ConfigScope.Local, "credential.helper").Should().Be("store");
        TestAppBuilder.GitConfig.Clear();
    }

    [AvaloniaTest]
    public void Settings_lists_upstreams_theme_files_and_follows_the_system_first()
    {
        MainWindow window = NewWindow();
        window.Show();
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();

        List<ThemeId> ids =
            [.. Find<ComboBox>(settings, "ThemeBox").Items.OfType<ThemeOption>().Select(option => option.Id)];

        ids[0].Should().Be(ThemeId.WindowsAppColorModeId);
        ids.Should().Contain([
            ThemeId.DefaultLight, ThemeId.DefaultDark, new ThemeId("dark+", isBuiltin: true),
            new ThemeId("light+", isBuiltin: true)
        ]);
        Find<ComboBox>(settings, "ThemeBox").SelectedItem.Should().Be(new ThemeOption(ThemeId.DefaultLight));
        settings.Close();
    }

    [AvaloniaTest]
    public void Settings_offers_the_tools_found_on_this_computer_and_stores_the_choice_as_upstream()
    {
        TestAppBuilder.GitConfig.Set(ConfigScope.Global, "merge.tool", "meld");
        MainWindow window = NewWindow();
        window.Show();
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        ComboBox mergeTools = Find<ComboBox>(settings, "MergeToolBox");
        ComboBox diffTools = Find<ComboBox>(settings, "DiffToolBox");
        WaitUntil(() => mergeTools.ItemCount == 2 && diffTools.ItemCount == 2);
        mergeTools.Text.Should().Be("meld", "upstream shows the plain merge tool when no GUI tool is set");

        mergeTools.SelectedItem = "kdiff3";
        diffTools.SelectedItem = "vscode";
        Click(settings, "SaveButton");

        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());
        TestAppBuilder.GitConfig.Get(ConfigScope.Global, "merge.guitool").Should().Be("kdiff3");
        TestAppBuilder.GitConfig.Get(ConfigScope.Global, "diff.guitool").Should().Be("vscode");
        TestAppBuilder.GitConfig.Get(ConfigScope.Global, "merge.tool").Should().Be("meld");
        TestAppBuilder.GitConfig.Clear();
    }

    [AvaloniaTest]
    public void Closing_settings_has_the_diff_and_merge_tools_read_again_as_upstream()
    {
        IDiffMergeToolCatalog catalog = AppServices.DiffMergeTools;
        int before = catalog.Generation;
        MainWindow window = NewWindow();
        window.Show();
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());

        window.OwnedWindows.OfType<SettingsWindow>().Single().Close();

        WaitUntil(() => catalog.Generation == before + 1);
    }

    [AvaloniaTest]
    public void A_hotkey_changed_in_settings_is_stored_in_the_upstream_setting_and_used_at_once()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        ShowHotkeysPage(settings);

        SetHotkey(settings, BrowseCommand.Commit, Key.K, Hotkeys.CommandModifier);
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        TestAppBuilder.Preferences.SerializedHotkeys.Should().Contain("Name=\"Commit\"").And
            .Contain("KeyData=\"K Control\"");

        // Saved settings load the repository again, and a busy window opens no commit window.
        WaitUntil(() => !window.IsBusy);
        window.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = Hotkeys.CommandModifier
        });
        WaitUntil(() => window.OwnedWindows.OfType<CommitWindow>().Any());
        window.OwnedWindows.OfType<CommitWindow>().Single().Close();
    }

    [AvaloniaTest]
    public void Reset_all_hotkeys_shows_the_defaults_and_save_drops_what_was_stored()
    {
        TestAppBuilder.Preferences.SerializedHotkeys = Hotkeys.Save(null,
            new Dictionary<BrowseCommand, KeyGesture?> { [BrowseCommand.Commit] = new KeyGesture(Key.K, Hotkeys.CommandModifier) });
        Hotkeys.Load(TestAppBuilder.Preferences.SerializedHotkeys);
        try
        {
            MainWindow window = NewWindow();
            window.Show();
            Open(window, _repo.Path);
            Click(window, "SettingsMenuItem");
            WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
            SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
            WaitUntil(() => settings.IsGitConfigLoaded);
            ShowHotkeysPage(settings);
            HotkeyRow commit = SelectHotkey(settings, BrowseCommand.Commit);
            commit.Text.Should().Contain("K");
            Find<TextBox>(settings, "txtHotkey").Text.Should().Be(commit.Text);

            Click(settings, "bResetToDefaults");

            commit.Text.Should().NotContain("K", "the default is not the stored key");
            TestAppBuilder.Preferences.SerializedHotkeys.Should().Contain("KeyData=\"K Control\"", "only Save stores it");
            Click(settings, "SaveButton");
            WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());
            (TestAppBuilder.Preferences.SerializedHotkeys ?? "").Should().NotContain("KeyData=\"K Control\"");
            window.Close();
        }
        finally
        {
            TestAppBuilder.Preferences.SerializedHotkeys = null;
            Hotkeys.Load(null);
        }
    }

    [AvaloniaTest]
    public void A_commit_window_hotkey_is_stored_in_upstreams_Commit_section_and_used_by_the_commit_window()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        ShowHotkeysPage(settings);

        SetHotkey(settings, CommitCommand.StageAll, Key.J, Hotkeys.CommandModifier);
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        UpstreamHotkeys.Read(TestAppBuilder.Preferences.SerializedHotkeys, "Commit")["StageAll"].KeyData.Should()
            .Be(System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.J);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox staged = Find<ListBox>(commit, "StagedList");
        WaitUntil(() => Find<ListBox>(commit, "UnstagedList").ItemCount == 1);
        commit.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = Key.J, KeyModifiers = Hotkeys.CommandModifier
        });
        WaitUntil(() => staged.ItemCount == 1);
        commit.Close();
    }

    [AvaloniaTest]
    public void Revision_grid_hotkeys_move_to_parent_and_child_and_toggle_the_merge_filter()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox grid = Find<ListBox>(window, "CommitList");
        WaitUntil(() => grid.ItemCount == 2);
        grid.SelectedIndex = 0;

        PressIn(grid, Key.P, Hotkeys.CommandModifier);
        grid.SelectedIndex.Should().Be(1, "Ctrl+P goes to the parent");
        PressIn(grid, Key.N, Hotkeys.CommandModifier);
        grid.SelectedIndex.Should().Be(0, "Ctrl+N goes to the child");
        PressIn(grid, Key.M, Hotkeys.CommandModifier | KeyModifiers.Shift);

        WaitUntil(() => Find<ToolSplitButton>(window, "AdvancedFilterButton").Image == "FunnelExclamation");
    }

    [AvaloniaTest]
    public void The_toolbars_menu_shows_and_hides_a_toolbars_items_under_upstreams_settings()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ToolButton fetch = Find<ToolButton>(window, "FetchShortcutButton");
        fetch.IsVisible.Should().BeFalse("upstream's buttons for one pull action are hidden until chosen");
        ToolTip.GetTip(Find<ToolButton>(window, "RefreshButton")).Should().Be("Refresh\u00A0(F5)");

        MenuItem standard = Find<MenuItem>(window, "StandardToolbarMenuItem");
        try
        {
            ClickItem("Fetch");
            fetch.IsVisible.Should().BeTrue();

            ClickItem("Settings");
            Find<ToolButton>(window, "EditSettingsButton").IsVisible.Should().BeFalse();
            TestAppBuilder.Preferences.IsBrowseToolbarItemVisible("EditSettings", byDefault: true).Should().BeFalse();

            // The toolbar row's own menu lists the toolbars with the same items; it opens on the row's free room.
            Find<Border>(window, "ToolStripPanel").Background.Should().NotBeNull("a row without one gets no clicks");
            ContextMenu menu = window.ShowToolbarsContextMenu();
            MenuItem[] toolbars = [.. menu.Items.OfType<MenuItem>()];
            toolbars.Select(item => item.Header).Should().Equal("Standard", "Filters", "Scripts");
            toolbars[0].Items.OfType<MenuItem>().Single(item => TextOf(item).Split('\u00A0')[0] == "Fetch").IsChecked.Should().BeTrue();
            toolbars[1].Items.OfType<MenuItem>().Select(TextOf).Should()
                .ContainInOrder("Branch filter", $"Text filter\u00A0({(OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl")}+E)").And.HaveCount(6);
            menu.Close();
        }
        finally
        {
            ClickItem("Fetch");
            ClickItem("Settings");
        }

        fetch.IsVisible.Should().BeFalse();
        window.Close();
        return;

        static string TextOf(MenuItem item) => ((TextBlock)item.Header!).Text!;

        void ClickItem(string tip)
            => UiClicks.Raise(standard.Items.OfType<MenuItem>().Single(item => TextOf(item).Split('\u00A0')[0] == tip),
                MenuItem.ClickEvent);
    }

    [AvaloniaTest]
    public void Pressing_S_in_the_commit_windows_diff_stages_the_selected_lines()
    {
        string file = Path.Combine(_repo.Path, "lines.txt");
        File.WriteAllLines(file, Enumerable.Range(1, 5).Select(i => $"line {i}"));
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;
        DiffView diff = Find<DiffView>(commit, "Diff");
        WaitUntil(() => diff.Lines.Any(line => line.Text == "line 5"));
        SelectDiffLines(diff, "line 1");
        Dispatcher.UIThread.RunJobs();

        PressIn(diff.FindControl<DiffTextView>("DiffList")!, Key.S, KeyModifiers.None);

        WaitUntil(() => window.Toolbar.OperationStatusText == "Staged selected lines");
        _repo.Run("show", ":lines.txt").ReplaceLineEndings("\n").Should().Be("line 1\n");
        commit.Close();
    }

    [AvaloniaTest]
    public void A_user_menu_bar_script_runs_git_with_the_selected_commit()
    {
        TestAppBuilder.Scripts.Save(
        [
            new ScriptDefinition
            {
                Name = "&Tag it",
                Command = "git",
                Arguments = "tag from-script {sHash}",
                OnEvent = ScriptEvent.ShowInUserMenuBar
            },
            new ScriptDefinition
            {
                Name = "Disabled", Command = "git", OnEvent = ScriptEvent.ShowInUserMenuBar, Enabled = false
            },
        ]);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox grid = Find<ListBox>(window, "CommitList");
        WaitUntil(() => grid.ItemCount == 2);
        grid.SelectedIndex = 1;
        Panel scripts = Find<Panel>(window, "UserScriptsPanel");
        scripts.Children.OfType<Button>().Select(button => button.Content).Should().Equal("Tag it");

        UiClicks.Raise(scripts.Children.OfType<Button>().Single(), Button.ClickEvent);

        WaitUntil(() => _repo.Run("tag", "--list").Contains("from-script", StringComparison.Ordinal));
        _repo.Run("rev-parse", "from-script").Trim().Should().Be(_repo.Run("rev-parse", "HEAD~1").Trim());
    }

    [AvaloniaTest]
    public void The_grid_menu_lists_the_grid_scripts_and_an_after_commit_script_runs_after_a_commit()
    {
        TestAppBuilder.Scripts.Save(
        [
            new ScriptDefinition
            {
                Name = "In grid",
                Command = "git",
                Arguments = "status",
                AddToRevisionGridContextMenu = true,
                Icon = "EditFile",
            },
            new ScriptDefinition
            {
                Name = "After commit",
                Command = "git",
                Arguments = "tag after-commit",
                OnEvent = ScriptEvent.AfterCommit
            },
        ]);
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        _repo.Run("add", "new.txt");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        // As upstream: a script marked for the grid is an item of the menu itself, after "Run script", with its icon; the
        // other enabled scripts are under "Run script".
        MenuItem runScript = Find<MenuItem>(window, "RunScriptMenuItem");
        ListBox list = Find<ListBox>(window, "CommitList");
        ContextMenu menu = list.ContextMenu!;
        list.SelectedIndex = list.ItemCount - 1;
        menu.Open(list);
        menu.IsOpen.Should().BeTrue();
        MenuItem gridScript = (MenuItem)menu.Items[menu.Items.IndexOf(runScript) + 1]!;
        menu.Close();
        ((TextBlock)gridScript.Header!).Text.Should().Be("In grid");
        gridScript.Icon.Should().BeOfType<Image>().Which.Source.Should().NotBeNull();
        runScript.IsEnabled.Should().BeTrue();
        runScript.Items.OfType<MenuItem>().Select(item => ((TextBlock)item.Header!).Text).Should()
            .Equal("After commit");

        CommitWindow commit = OpenCommitWindow(window);
        Find<TextBox>(commit, "CommitMessageBox").Text = "with a script";
        Click(commit, "CommitButton");

        WaitUntil(() => _repo.Run("tag", "--list").Contains("after-commit", StringComparison.Ordinal));
        _repo.Run("rev-parse", "after-commit").Trim().Should().Be(_repo.Run("rev-parse", "HEAD").Trim());
    }

    [AvaloniaTest]
    public void A_file_list_script_is_in_the_file_menu_and_runs_with_the_selected_files()
    {
        TestAppBuilder.Scripts.Save(
        [
            new ScriptDefinition
            {
                Name = "Tag file",
                Command = "git",
                Arguments = "tag file-{SelectedRelativePaths}",
                OnEvent = ScriptEvent.ShowInFileList,
            },
        ]);
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;

        ContextMenu menu = unstaged.ContextMenu!;
        unstaged.RaiseEvent(new ContextRequestedEventArgs());
        MenuItem item = menu.Items.OfType<MenuItem>().Single(entry => entry.Header is TextBlock { Text: "Tag file" });
        menu.FindControl<MenuItem>("tsmiRunScript")!.IsEnabled.Should().BeFalse();
        UiClicks.Raise(item, MenuItem.ClickEvent);
        menu.Close();

        WaitUntil(() => _repo.Run("tag", "--list").Contains("file-new.txt", StringComparison.Ordinal));
    }

    [AvaloniaTest]
    public void The_commit_templates_menu_has_the_users_templates_conventional_commits_and_the_message_settings()
    {
        TestAppBuilder.Preferences.CommitTemplates =
            CommitTemplates.Serialize([new CommitTemplate("Mine", "my text", false)]);
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "content");
        _repo.Run("add", "new.txt");
        string head = _repo.Run("rev-parse", "HEAD");
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        Button button = Find<Button>(commit, "CommitTemplatesButton");
        MenuFlyout flyout = (MenuFlyout)button.Flyout!;
        TextBox message = Find<TextBox>(commit, "CommitMessageBox");
        try
        {
            flyout.ShowAt(button);
            List<MenuItem> items = [.. flyout.Items.OfType<MenuItem>()];
            items.Select(HeaderText).Should().Equal("Mine", "Conven_tional Commits",
                "_Edit commit message templates and settings...");
            UiClicks.Raise(items[0], MenuItem.ClickEvent);
            message.Text.Should().Be("my text");

            List<MenuItem> conventional = [.. items[1].Items.OfType<MenuItem>()];
            UiClicks.Raise(conventional.Single(item => HeaderText(item) == "fix"), MenuItem.ClickEvent);
            message.Text.Should().Be("fix: my text");
            conventional.Select(HeaderText).Should().Contain(["BREAKING CHANGE", "[skip ci]", "Documentation..."]);

            // The settings window stores upstream's commit validation; a subject over the limit then asks before committing.
            UiClicks.Raise(items[2], MenuItem.ClickEvent);
            WaitUntil(() => commit.OwnedWindows.OfType<CommitTemplateSettingsWindow>().Any());
            CommitTemplateSettingsWindow settings = commit.OwnedWindows.OfType<CommitTemplateSettingsWindow>().Single();
            Find<NumericUpDown>(settings, "_NO_TRANSLATE_numericMaxFirstLineLength").Value = 5;
            Find<TextBox>(settings, "_NO_TRANSLATE_textBoxCommitTemplateName").Text = "Renamed";
            Click(settings, "buttonOk");
            WaitUntil(() => !commit.OwnedWindows.OfType<CommitTemplateSettingsWindow>().Any());
            TestAppBuilder.Preferences.CommitValidation.MaxFirstLineLength.Should().Be(5);
            CommitTemplates.FromSettings(TestAppBuilder.Preferences.CommitTemplates).Single().Name.Should()
                .Be("Renamed");

            Click(commit, "CommitButton");
            WaitUntil(() => commit.OwnedWindows.OfType<ConfirmWindow>().Any());
            ConfirmWindow question = commit.OwnedWindows.OfType<ConfirmWindow>().Single();
            Find<TextBlock>(question, "MessageText").Text.Should().Be(CommitMessageValidation.FirstLineTooLong);
            Click(question, "CancelButton");
            WaitUntil(() => !commit.OwnedWindows.OfType<ConfirmWindow>().Any());
            _repo.Run("rev-parse", "HEAD").Should().Be(head);
        }
        finally
        {
            flyout.Hide();
            TestAppBuilder.Preferences.CommitTemplates = "";
            TestAppBuilder.Preferences.CommitValidation = new CommitValidationOptions();
        }

        static string? HeaderText(MenuItem item) => item.Header as string ?? (item.Header as TextBlock)?.Text;
    }

    [AvaloniaTest]
    public void A_commit_message_is_formatted_as_typed_with_upstreams_settings()
    {
        TestAppBuilder.Preferences.CommitValidation = new CommitValidationOptions(SecondLineMustBeEmpty: true);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        CommitWindow commit = OpenCommitWindow(window);
        TextBox message = Find<TextBox>(commit, "CommitMessageBox");
        try
        {
            message.Text = "subject\nbody";

            message.Text.Should().Be("subject\n\n - body");
        }
        finally
        {
            message.Text = "";
            TestAppBuilder.Preferences.CommitValidation = new CommitValidationOptions();
        }
    }

    [AvaloniaTest]
    public void A_scripts_icon_is_chosen_from_upstreams_images_in_settings()
    {
        TestAppBuilder.Scripts.Save([
            new ScriptDefinition { Name = "Iconic", Command = "git", HotkeyCommandIdentifier = 9000 }
        ]);
        MainWindow window = NewWindow();
        window.Show();
        SettingsWindow settings = OpenSettings(window);
        ComboBox icons = Find<ComboBox>(settings, "ScriptIconBox");
        icons.Items.OfType<ScriptIconChoice>().Should()
            .Contain(choice => choice.Name == "EditFile" && choice.Picture != null);

        icons.SelectedValue = "EditFile";
        Click(settings, "SaveButton");

        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());
        TestAppBuilder.Scripts.Load().Single().Icon.Should().Be("EditFile");
        TestAppBuilder.Scripts.Save([]);
    }

    [AvaloniaTest]
    public void Scripts_edited_in_settings_are_stored_on_OK_and_shown_in_the_user_menu_bar()
    {
        TestAppBuilder.Scripts.Save([
            new ScriptDefinition { Name = "Kept", Command = "git", HotkeyCommandIdentifier = 9000 }
        ]);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        SettingsWindow settings = OpenSettings(window);
        ListBox list = Find<ListBox>(settings, "ScriptsList");
        list.SelectedIndex.Should().Be(0);
        Find<TextBox>(settings, "ScriptNameBox").Text.Should().Be("Kept");

        // A command-bound button is clicked only on the page shown.
        Find<TabControl>(settings, "Tabs").SelectedItem = Find<TabItem>(settings, "ScriptsTab");
        Dispatcher.UIThread.RunJobs();
        Click(settings, "AddScriptButton");
        Find<TextBox>(settings, "ScriptNameBox").Text = "&Status";
        Find<TextBox>(settings, "ScriptCommandBox").Text = "git";
        Find<TextBox>(settings, "ScriptArgumentsBox").Text = "status";
        Find<ComboBox>(settings, "ScriptEventBox").SelectedItem = ScriptEvent.ShowInUserMenuBar;
        Click(settings, "MoveScriptUpButton");
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        TestAppBuilder.Scripts.Load().Select(script => (script.Name, script.HotkeyCommandIdentifier)).Should()
            .Equal(("&Status", 9001), ("Kept", 9000));
        TestAppBuilder.Scripts.Load()[0].Should().BeEquivalentTo(new ScriptDefinition
        {
            Name = "&Status",
            Command = "git",
            Arguments = "status",
            OnEvent = ScriptEvent.ShowInUserMenuBar,
            Enabled = true,
            HotkeyCommandIdentifier = 9001
        });
        Panel userScripts = Find<Panel>(window, "UserScriptsPanel");
        WaitUntil(() => userScripts.Children.Count > 0);
        userScripts.Children.OfType<Button>().Select(button => button.Content).Should().Equal("Status");
    }

    [AvaloniaTest]
    public void Script_edits_are_dropped_when_settings_is_cancelled()
    {
        TestAppBuilder.Scripts.Save([new ScriptDefinition { Name = "Kept", Command = "git" }]);
        MainWindow window = NewWindow();
        window.Show();
        SettingsWindow settings = OpenSettings(window);

        // A command-bound button is clicked only on the page shown.
        Find<TabControl>(settings, "Tabs").SelectedItem = Find<TabItem>(settings, "ScriptsTab");
        Dispatcher.UIThread.RunJobs();
        Find<TextBox>(settings, "ScriptNameBox").Text = "Changed";
        Click(settings, "DeleteScriptButton");
        Click(settings, "CancelButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        TestAppBuilder.Scripts.Load().Should().ContainSingle().Which.Name.Should().Be("Kept");
    }

    [AvaloniaTest]
    public void A_script_hotkey_is_stored_in_upstreams_Scripts_section_and_runs_the_script()
    {
        TestAppBuilder.Scripts.Save(
        [
            new ScriptDefinition
            {
                Name = "Tag by key",
                Command = "git",
                Arguments = "tag from-hotkey",
                HotkeyCommandIdentifier = 9003,
                Enabled = false
            },
        ]);
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        SettingsWindow settings = OpenSettings(window);
        ShowHotkeysPage(settings);

        SetHotkey(settings, 9003, Key.F7, KeyModifiers.None);
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        UpstreamHotkeys.ReadByCode(TestAppBuilder.Preferences.SerializedHotkeys, "Scripts")[9003].Should()
            .Be(new UpstreamHotkey(9003, "Tag by key", System.Windows.Forms.Keys.F7));

        // From the filter box too: a function key is not text. As upstream, a disabled script still runs from its hotkey.
        Find<ComboBox>(window, "RevisionFilterBox")
            .RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F7 });

        WaitUntil(() => _repo.Run("tag", "--list").Contains("from-hotkey", StringComparison.Ordinal));
    }

    [AvaloniaTest]
    public void Command_log_lists_the_git_commands_the_window_ran()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);

        Click(window, "CommandLogMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<CommandLogWindow>().Any());
        CommandLogWindow log = window.OwnedWindows.OfType<CommandLogWindow>().Single();

        log.Entries.Should().Contain(entry => entry.Arguments.Contains("for-each-ref", StringComparison.Ordinal));
        Find<ListBox>(log, "LogItems").SelectedIndex = 0;
        Find<TextBox>(log, "LogOutput").Text.Should().Contain("Arguments:");
        log.Close();
    }

    [AvaloniaTest]
    public void Selecting_a_commit_shows_its_details()
    {
        MainWindow window = NewWindow();
        Open(window, _repo.Path);
        ListBox list = Find<ListBox>(window, "CommitList");

        list.SelectedIndex = 0;
        WaitUntil(() => Find<InfoTextBlock>(window, "DetailMessage").PlainText == "second\n\nbody line");

        IReadOnlyDictionary<string, InfoTextBlock> header = CommitInfoHeader(window);
        header.Keys.Should().Equal("Author:", "Date:", "Commit hash:", "Parent:");
        header["Author:"].PlainText.Should().Be("Test <test@example.com>");
        header["Author:"].Lines.Single().Single().Link.Should().Be("mailto:test@example.com");
        header["Commit hash:"].PlainText.Should().Be(_repo.Run("rev-parse", "HEAD").Trim());
        header["Parent:"].PlainText.Should().Be(_repo.Run("rev-parse", "--short=8", "HEAD~1").Trim());
        WaitUntil(() => Find<InfoTextBlock>(window, "DetailRevisionInfo").PlainText.Contains("Contained in branches:"));
    }

    [AvaloniaTest]
    public void Selecting_the_root_commit_shows_no_parents()
    {
        MainWindow window = NewWindow();
        Open(window, _repo.Path);
        ListBox list = Find<ListBox>(window, "CommitList");

        list.SelectedIndex = 1;
        WaitUntil(() => Find<InfoTextBlock>(window, "DetailMessage").PlainText == "first");

        CommitInfoHeader(window).Keys.Should().Equal("Author:", "Date:", "Commit hash:", "Child:");
    }

    [AvaloniaTest]
    public void A_parent_link_in_the_commit_info_selects_the_parent()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        ListBox list = Find<ListBox>(window, "CommitList");
        list.SelectedIndex = 0;
        WaitUntil(() => CommitInfoHeader(window).ContainsKey("Parent:"));
        InfoTextBlock parent = CommitInfoHeader(window)["Parent:"];

        Dispatcher.UIThread.RunJobs();
        Point point = parent.TranslatePoint(new Point(3, parent.Bounds.Height / 2), window)!.Value;

        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);

        WaitUntil(() => list.SelectedIndex == 1);
    }

    // The commit info header's values by their label.
    private static IReadOnlyDictionary<string, InfoTextBlock> CommitInfoHeader(Window window)
    {
        Grid header = Find<Grid>(window, "DetailHeader");
        return header.Children.OfType<InfoTextBlock>()
            .ToDictionary(value => header.Children.OfType<TextBlock>()
                .First(label => label is not InfoTextBlock && Grid.GetRow(label) == Grid.GetRow(value)).Text!);
    }

    // The tree node of a branch by its full name, e.g. "team/external" or "origin/main".
    private static RepoObjectNode? BranchNode(TreeView tree, string name)
        => (tree.ItemsSource as IReadOnlyList<RepoObjectNode>)?
            .SelectMany(root => root.Descendants())
            .FirstOrDefault(node => node.Branch?.Name == name);

    private static RepoObjectNode? Root(TreeView tree, RepoObjectKind kind)
        => (tree.ItemsSource as IReadOnlyList<RepoObjectNode>)?.FirstOrDefault(root => root.Kind == kind);

    private static MainWindow NewWindow() =>
        new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));

    private static void Open(MainWindow window, string path)
    {
        window.OpenRepository(path);
        WaitUntil(() => !window.IsBusy);
    }

    // Upstream FileViewer's menu: it updates itself for the selection when it opens; the item must be offered.
    private static void ClickDiffMenuItem(DiffView diff, string name)
    {
        DiffTextView list = diff.FindControl<DiffTextView>("DiffList")!;
        list.RaiseEvent(new ContextRequestedEventArgs());
        Dispatcher.UIThread.RunJobs();
        list.ContextMenu!.Close();
        MenuItem item = diff.FindControl<MenuItem>(name)!;
        (item.IsVisible, item.IsEnabled).Should().Be((true, true));
        UiClicks.Raise(item, MenuItem.ClickEvent);
    }

    // The queued work runs first: a reload it starts (after saved settings) disables the button until it ends.
    private static CommitWindow OpenCommitWindow(MainWindow window)
    {
        WaitUntil(() =>
        {
            Dispatcher.UIThread.RunJobs();
            return !window.IsBusy && Find<Button>(window, "CommitDialogButton").IsEnabled;
        });
        Click(window, "CommitDialogButton");
        WaitUntil(() => window.OwnedWindows.OfType<CommitWindow>().Any());
        return window.OwnedWindows.OfType<CommitWindow>().Single();
    }

    // A key pressed while the control has the focus: the event starts at the control, as a real key press does.
    private static void PressIn(Control control, Key key, KeyModifiers modifiers)
    {
        control.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers
        });
        Dispatcher.UIThread.RunJobs();
    }

    private static void SelectDiffLines(DiffView diff, params string[] texts)
    {
        DiffTextView diffList = diff.FindControl<DiffTextView>("DiffList")!;
        List<DiffLineItem> lines = [.. diff.Lines];
        List<int> indexes = [.. texts.Select(text => lines.FindIndex(line => line.Text == text))];
        diffList.SelectLines(indexes.Min(), indexes.Max());

        // A new file's text shows before the diff its lines are staged from is read.
        WaitUntil(() => diff.SelectedRange() is not null);
    }

    private static void PressQuickPush(MainWindow window) => UiClicks.Press(window, BrowseCommand.QuickPush);

    private static void Click(Window window, string name)
    {
        Control control = Find<Control>(window, name);
        if (control is Button { Command: not null })
        {
            UiClicks.Click(control);
            return;
        }

        RoutedEvent click = control switch
        {
            MenuItem => MenuItem.ClickEvent,
            SplitButton => SplitButton.ClickEvent,
            _ => Button.ClickEvent,
        };
        UiClicks.Raise(control, click);
    }

    [AvaloniaTest]
    public void Open_theme_folder_shows_the_application_or_the_user_folder_making_the_user_one_first()
    {
        string appFolder = Path.Combine(Path.GetTempPath(), "xk-themes-app-" + Guid.NewGuid().ToString("N"));
        string userFolder = Path.Combine(Path.GetTempPath(), "xk-themes-user-" + Guid.NewGuid().ToString("N"));
        GitUI.Theming.IThemePathProvider paths = AppServices.ThemePaths;
        Core.Platform.IFileManager fileManager = AppServices.FileManager;
        RecordingFileManager opened = new();
        try
        {
            AppServices.ThemePaths = new AppThemePaths(appFolder, userFolder);
            AppServices.FileManager = opened;
            MainWindow window = NewWindow();
            window.Show();
            SettingsWindow settings = OpenSettings(window);

            Click(settings, "tsmiApplicationFolder");
            Click(settings, "tsmiUserFolder");

            opened.Folders.Should().Equal(appFolder, userFolder);
            Directory.Exists(userFolder).Should().BeTrue("upstream makes the user's folder before it shows it");
            settings.Close();

            AppServices.ThemePaths = new AppThemePaths(appFolder, userThemesDirectory: null);
            settings = OpenSettings(window);
            Find<MenuItem>(settings, "tsmiUserFolder").IsEnabled.Should().BeFalse("a portable app has no user folder");
            settings.Close();
        }
        finally
        {
            AppServices.ThemePaths = paths;
            AppServices.FileManager = fileManager;
            if (Directory.Exists(userFolder))
            {
                Directory.Delete(userFolder);
            }
        }
    }

    [AvaloniaTest]
    public void The_spelling_dictionary_setting_lists_None_and_the_dictionaries_and_stores_upstreams_values()
    {
        string dictionary = TestAppBuilder.Preferences.Dictionary;
        try
        {
            TestAppBuilder.Preferences.Dictionary = "xx-XX";
            MainWindow window = NewWindow();
            window.Show();
            SettingsWindow settings = OpenSettings(window);
            ComboBox dictionaries = Find<ComboBox>(settings, "Dictionary");

            dictionaries.Items.Cast<string>().Should().StartWith("None").And.Contain(["de-DE", "en-US"]);
            dictionaries.SelectedItem.Should().Be("None", "upstream shows a dictionary whose file is missing as None");
            dictionaries.SelectedItem = "de-DE";
            Click(settings, "SaveButton");

            WaitUntil(() => TestAppBuilder.Preferences.Dictionary == "de-DE");
            settings = OpenSettings(window);
            dictionaries = Find<ComboBox>(settings, "Dictionary");
            dictionaries.SelectedItem.Should().Be("de-DE");
            dictionaries.SelectedIndex = 0;
            Click(settings, "SaveButton");

            WaitUntil(() => TestAppBuilder.Preferences.Dictionary == "none");
        }
        finally
        {
            TestAppBuilder.Preferences.Dictionary = dictionary;
        }
    }

    private sealed class RecordingFileManager : Core.Platform.IFileManager
    {
        public List<string> Folders { get; } = [];

        public void OpenFolder(string folder) => Folders.Add(folder);
    }

    private static SettingsWindow OpenSettings(MainWindow window)
    {
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        return settings;
    }

    // A command-bound button is clicked only on the page shown.
    private static void ShowHotkeysPage(SettingsWindow settings)
    {
        settings.GoToPage("HotkeysSettingsPage");
        Dispatcher.UIThread.RunJobs();
        settings.UpdateLayout();
    }

    // Selects the window, then the command, as the page's two lists do.
    private static HotkeyRow SelectHotkey(SettingsWindow settings, object command)
    {
        HotkeyGroup group = settings.ViewModel.Hotkeys.Groups.Single(group => group.Rows.Any(row => row.Command.Equals(command)));
        Find<ListBox>(settings, "cmbSettings").SelectedItem = group;
        Dispatcher.UIThread.RunJobs();
        HotkeyRow row = group.Rows.Single(row => row.Command.Equals(command));
        Find<ListBox>(settings, "listMappings").SelectedItem = row;
        settings.ViewModel.Hotkeys.SelectedRow.Should().Be(row);
        return row;
    }

    private static void SetHotkey(SettingsWindow settings, object command, Key key, KeyModifiers modifiers)
    {
        SelectHotkey(settings, command);
        Find<TextBox>(settings, "txtHotkey").RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers
        });
        Click(settings, "bApply");
    }

    private static T Find<T>(Window window, string name) where T : Control
        => window.FindControl<T>(name) ??
           window.FindControl<FilterToolBar>("FilterToolStrip")?.FindControl<T>(name) ??
           window.GetLogicalDescendants().OfType<T>().FirstOrDefault(control => control.Name == name) ??
           throw new InvalidOperationException($"Control {name} not found");

    // Background work posts its results back to the UI thread; run those jobs until the condition holds.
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
