using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Xplat.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class CommitFileListsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        TestAppBuilder.Preferences.DiffListSorting = DiffListSortType.FilePath;
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Preferences.DiffListSorting = DiffListSortType.FilePath;
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void Empty_lists_show_upstreams_placeholders()
    {
        CommitWindow commit = OpenCommitWindow();

        Find<TextBlock>(commit, "UnstagedNoFilesText").IsVisible.Should().BeTrue();
        Find<TextBlock>(commit, "UnstagedNoFilesText").Text.Should().Be("There are no unstaged changes");
        Find<TextBlock>(commit, "StagedNoFilesText").IsVisible.Should().BeTrue();
        Find<TextBlock>(commit, "StagedNoFilesText").Text.Should().Be("There are no staged changes");
        commit.Close();
    }

    [AvaloniaTest]
    public void The_filter_box_shows_the_files_the_regular_expression_matches()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        File.WriteAllText(Path.Combine(_repo.Path, "notes.md"), "new");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 2);

        Find<FileFilterBox>(commit, "UnstagedFilterBox").Text = @"\.MD$";

        WaitUntil(() => Paths(unstaged).SequenceEqual(["notes.md"]));
        Find<TextBlock>(commit, "UnstagedNoFilesText").IsVisible.Should().BeFalse();

        Find<FileFilterBox>(commit, "UnstagedFilterBox").Text = "(";

        WaitUntil(() => Paths(unstaged).Count == 2);
        Find<FileFilterBox>(commit, "UnstagedFilterBox").Error.Should().NotBeNull();
        commit.Close();
    }

    [AvaloniaTest]
    public void Stage_all_stages_only_the_filtered_files_and_clears_the_filter()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        File.WriteAllText(Path.Combine(_repo.Path, "notes.md"), "new");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 2);
        ToolButton stageAll = Find<ToolButton>(commit, "StageAllButton");
        ToolTip.GetTip(stageAll).Should().Be("Stage all");

        Find<FileFilterBox>(commit, "UnstagedFilterBox").Text = @"\.md$";

        WaitUntil(() => Paths(unstaged).SequenceEqual(["notes.md"]));
        ToolTip.GetTip(stageAll).Should().Be("Stage filtered");
        stageAll.Image.Should().Be("StageAllFiltered");

        Click(commit, "StageAllButton");

        WaitUntil(() => Paths(Find<ListBox>(commit, "StagedList")).SequenceEqual(["notes.md"]));
        WaitUntil(() => Paths(unstaged).SequenceEqual(["a.txt"]));
        Find<FileFilterBox>(commit, "UnstagedFilterBox").Text.Should().BeEmpty();
        ToolTip.GetTip(stageAll).Should().Be("Stage all");
        commit.Close();
    }

    [AvaloniaTest]
    public void Double_click_stages_an_unstaged_file_and_unstages_a_staged_one()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        ListBox staged = Find<ListBox>(commit, "StagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;

        unstaged.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));

        WaitUntil(() => Paths(staged).SequenceEqual(["a.txt"]) && unstaged.ItemCount == 0);
        staged.SelectedIndex = 0;

        staged.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));

        WaitUntil(() => Paths(unstaged).SequenceEqual(["a.txt"]) && staged.ItemCount == 0);
        commit.Close();
    }

    [AvaloniaTest]
    public void Staging_a_file_selects_the_next_unstaged_one_and_shows_its_diff_as_upstream()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "b.txt"), "b");
        _repo.Run("add", "b.txt");
        _repo.Run("commit", "-q", "-m", "b");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed a");
        File.WriteAllText(Path.Combine(_repo.Path, "b.txt"), "changed b");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        ListBox staged = Find<ListBox>(commit, "StagedList");
        DiffView diff = Find<DiffView>(commit, "Diff");
        WaitUntil(() => unstaged.ItemCount == 2);
        unstaged.SelectedIndex = 0;

        unstaged.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));

        WaitUntil(() => Paths(staged).SequenceEqual(["a.txt"]) && Paths(unstaged).SequenceEqual(["b.txt"]));
        WaitUntil(() => (unstaged.SelectedItem as FileChange)?.Path == "b.txt");
        WaitUntil(() => diff.Lines.Any(line => line.Text == "+changed b"));

        unstaged.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));

        WaitUntil(() => unstaged.ItemCount == 0 && Paths(staged).SequenceEqual(["a.txt", "b.txt"]));
        WaitUntil(() => (staged.SelectedItem as FileChange)?.Path == "b.txt");
        staged.SelectedItems!.Count.Should().Be(1, "the empty list hands over to the staged one, with the file that moved");
        commit.Close();
    }

    [AvaloniaTest]
    public void Group_by_status_orders_both_lists_and_keeps_the_choice()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        File.WriteAllText(Path.Combine(_repo.Path, "0-new.txt"), "new");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 2);
        Paths(unstaged).Should().Equal("0-new.txt", "a.txt");

        Click(commit, "StagedByStatusButton");

        Paths(unstaged).Should().Equal("a.txt", "0-new.txt");
        TestAppBuilder.Preferences.DiffListSorting.Should().Be(DiffListSortType.FileStatus);
        Find<ToolToggleButton>(commit, "UnstagedByStatusButton").IsChecked.Should().BeTrue();
        Find<ToolToggleButton>(commit, "UnstagedByPathButton").IsChecked.Should().BeFalse();
        commit.Close();
    }

    [AvaloniaTest]
    public void Show_untracked_files_off_hides_them()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        File.WriteAllText(Path.Combine(_repo.Path, "notes.md"), "new");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 2);
        MenuItem showUntracked = Find<MenuItem>(commit, "UnstagedShowUntrackedMenuItem");

        showUntracked.IsChecked = false;
        UiClicks.Raise(showUntracked, MenuItem.ClickEvent);

        Paths(unstaged).Should().Equal("a.txt");
        commit.Close();
    }

    [AvaloniaTest]
    public void The_menus_show_upstreams_items_for_each_list()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "notes.md"), "new");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        _repo.Run("add", "a.txt");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        ListBox staged = Find<ListBox>(commit, "StagedList");
        WaitUntil(() => unstaged.ItemCount == 1 && staged.ItemCount == 1);

        unstaged.SelectedIndex = 0;
        OpenMenu(unstaged);

        Item(unstaged, "tsmiStageFile").IsVisible.Should().BeTrue();
        Item(unstaged, "tsmiStageFile").FontWeight.Should().Be(FontWeight.Bold, "upstream's FormCommit binds its stage");
        Item(unstaged, "tsmiUnstageFile").IsVisible.Should().BeFalse();
        Item(unstaged, "tsmiResetFileTo").IsEnabled.Should().BeFalse("an untracked file has no version to reset to");
        Item(unstaged, "tsmiAddFileToGitIgnore").IsVisible.Should().BeTrue();
        Item(unstaged, "tsmiStopTracking").IsVisible.Should().BeFalse();
        Item(unstaged, "tsmiDeleteFile").Header.Should().Be("Delete file");
        Item(unstaged, "tsmiInteractiveAdd").IsVisible.Should().BeTrue(
            "upstream's FormCommit lists have the whole file list menu");
        Item(unstaged, "tsmiShowInFileTree").IsVisible.Should().BeFalse("FormCommit binds no file tree");
        Item(unstaged, "tsmiFilterFileInGrid").IsVisible.Should().BeFalse("FormCommit has no grid");

        staged.SelectedIndex = 0;
        OpenMenu(staged);

        Item(staged, "tsmiUnstageFile").IsVisible.Should().BeTrue();
        Item(staged, "tsmiStageFile").IsVisible.Should().BeFalse();
        Item(staged, "tsmiResetFileToParent").Header.Should()
            .Be("First: A " + _repo.Run("rev-parse", "--short=8", "HEAD").Trim(), "upstream names HEAD by its hash");
        Item(staged, "tsmiStopTracking").IsVisible.Should().BeTrue();
        Item(staged, "tsmiAddFileToGitIgnore").IsVisible.Should().BeFalse();
        commit.Close();
    }

    [AvaloniaTest]
    public void Reset_file_in_the_staged_list_restores_the_file_from_HEAD()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        _repo.Run("add", "a.txt");
        CommitWindow commit = OpenCommitWindow();
        ListBox staged = Find<ListBox>(commit, "StagedList");
        WaitUntil(() => staged.ItemCount == 1);
        staged.SelectedIndex = 0;

        ClickItem(staged, "tsmiResetFileToParent");
        WaitUntil(() => commit.OwnedWindows.OfType<ResetChangesWindow>().Any());
        Click(commit.OwnedWindows.OfType<ResetChangesWindow>().Single(), "ResetButton");

        WaitUntil(() => staged.ItemCount == 0 && Find<ListBox>(commit, "UnstagedList").ItemCount == 0);
        File.ReadAllText(Path.Combine(_repo.Path, "a.txt")).Should().Be("two");
        commit.Close();
    }

    [AvaloniaTest]
    public void Delete_file_asks_and_removes_the_file_from_disk()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "notes.md"), "new");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;

        ClickItem(unstaged, "tsmiDeleteFile");
        WaitUntil(() => commit.OwnedWindows.OfType<ConfirmWindow>().Any());
        Click(commit.OwnedWindows.OfType<ConfirmWindow>().Single(), "ConfirmButton");

        WaitUntil(() => unstaged.ItemCount == 0);
        File.Exists(Path.Combine(_repo.Path, "notes.md")).Should().BeFalse();
        commit.Close();
    }

    [AvaloniaTest]
    public void Stop_tracking_takes_the_file_out_of_the_index_and_keeps_it_on_disk()
    {
        CommitWindow commit = OpenCommitWindow();
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        Click(commit, "UnstagedRefreshButton");
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 1);
        unstaged.SelectedIndex = 0;

        ClickItem(unstaged, "tsmiStopTracking");

        WaitUntil(() => Paths(Find<ListBox>(commit, "StagedList")).SequenceEqual(["a.txt"]));
        _repo.Run("status", "--porcelain").Should().Contain("D  a.txt");
        File.Exists(Path.Combine(_repo.Path, "a.txt")).Should().BeTrue();
        commit.Close();
    }

    [AvaloniaTest]
    public void The_first_file_of_upstreams_tree_is_selected_and_shown_when_the_window_opens()
    {
        Directory.CreateDirectory(Path.Combine(_repo.Path, "src"));
        File.WriteAllText(Path.Combine(_repo.Path, "src", "a.cs"), "a");
        File.WriteAllText(Path.Combine(_repo.Path, "notes.txt"), "n");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => Paths(unstaged).Count == 2);

        WaitUntil(() => unstaged.SelectedItem is FileChange { Path: "src/a.cs" });
        DiffView diff = Find<DiffView>(commit, "Diff");
        WaitUntil(() => diff.Lines.Any(line => line.Text == "a"));
        commit.Close();
    }

    [AvaloniaTest]
    public void Both_lists_are_upstreams_folder_tree_and_one_tree_button_makes_both_flat()
    {
        Directory.CreateDirectory(Path.Combine(_repo.Path, "src"));
        File.WriteAllText(Path.Combine(_repo.Path, "src", "a.cs"), "a");
        File.WriteAllText(Path.Combine(_repo.Path, "src", "b.cs"), "b");
        _repo.Run("add", "src/b.cs");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        ListBox staged = Find<ListBox>(commit, "StagedList");
        WaitUntil(() => Paths(unstaged).Count == 1 && Paths(staged).Count == 1);

        unstaged.Items.OfType<FileTreeRow>().Select(row => row.Text).Should().Equal("src");
        staged.Items.OfType<FileTreeRow>().Select(row => row.Text).Should().Equal("src");
        UiClicks.Raise(Find<ToolSplitButton>(commit, "StagedAsTreeButton"), SplitButton.ClickEvent);
        Dispatcher.UIThread.RunJobs();

        TestAppBuilder.Preferences.DiffListSorting.Should().Be(DiffListSortType.FilePathFlat);
        unstaged.Items.OfType<FileTreeRow>().Should().BeEmpty("upstream's sorting is one setting for every list");
        staged.Items.OfType<FileTreeRow>().Should().BeEmpty();
        Find<ToolSplitButton>(commit, "UnstagedAsTreeButton").Image.Should().Be("DocumentTree");
        commit.Close();
    }

    [AvaloniaTest]
    public void The_working_directory_lists_settings_show_ignored_and_assumed_unchanged_files_when_checked()
    {
        File.WriteAllText(Path.Combine(_repo.Path, ".gitignore"), "*.log\n");
        _repo.Run("add", ".gitignore");
        _repo.Run("commit", "-q", "-m", "ignore logs");
        File.WriteAllText(Path.Combine(_repo.Path, "build.log"), "log");
        _repo.Run("update-index", "--assume-unchanged", "a.txt");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "hidden change");
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "new");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => Paths(unstaged).SequenceEqual(["new.txt"]));

        Click(commit, "UnstagedShowIgnoredMenuItem", check: true);
        WaitUntil(() => Paths(unstaged).Contains("build.log"));

        Click(commit, "UnstagedShowAssumeUnchangedMenuItem", check: true);
        WaitUntil(() => Paths(unstaged).Contains("a.txt"));

        Click(commit, "UnstagedShowIgnoredMenuItem", check: false);
        Click(commit, "UnstagedShowAssumeUnchangedMenuItem", check: false);
        WaitUntil(() => Paths(unstaged).SequenceEqual(["new.txt"]));
        Find<MenuItem>(commit, "StagedShowSkipWorktreeMenuItem").IsEnabled.Should().BeFalse("only the working directory's list");
        commit.Close();
    }

    [AvaloniaTest]
    public void Show_untracked_files_starts_as_gits_status_showuntrackedfiles_says()
    {
        _repo.Run("config", "status.showuntrackedfiles", "no");
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "new");
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");

        WaitUntil(() => Find<MenuItem>(commit, "UnstagedShowUntrackedMenuItem").IsChecked == false
                        && Paths(unstaged).SequenceEqual(["a.txt"]));
        commit.Close();
    }

    [AvaloniaTest]
    public async Task Copy_relative_paths_posix_puts_the_selected_paths_on_the_clipboard()
    {
        Directory.CreateDirectory(Path.Combine(_repo.Path, "docs"));
        File.WriteAllText(Path.Combine(_repo.Path, "docs", "notes.md"), "new");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => Paths(unstaged).Count == 1);
        unstaged.Items.OfType<FileTreeRow>().Single().Text.Should().Be("docs", "upstream's tree shows the file's folder");
        unstaged.SelectedItem = unstaged.Items.OfType<FileChange>().Single();

        OpenMenu(unstaged);
        ((MenuItem)Item(unstaged, "tsmiCopyPaths").ItemsSource!.Cast<object>().First())
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Task<string?> text = TopLevel.GetTopLevel(commit)!.Clipboard!.TryGetTextAsync();
        WaitUntil(() => text.IsCompleted);

        (await text).Should().Be("docs/notes.md");
        commit.Close();
    }

    private static IReadOnlyList<string> Paths(ListBox list)
        => [.. (list.ItemsSource?.OfType<FileChange>() ?? []).Select(change => change.Path)];

    // An item of the list's file list menu (upstream's names), which has its own name scope.
    private static MenuItem Item(ListBox list, string name)
        => list.ContextMenu!.FindControl<MenuItem>(name) ?? throw new InvalidOperationException($"No item {name}");

    private static void ClickItem(ListBox list, string name)
        => UiClicks.Raise(Item(list, name), MenuItem.ClickEvent);

    // The menu updates itself for the selection when it opens, as upstream's ItemContextMenu_Opening.
    [AvaloniaTest]
    public void Staging_shows_the_progress_bar_only_while_git_runs()
    {
        // A clean filter that takes its time, so that the bar can be seen.
        _repo.Run("config", "filter.slow.clean", "sleep 2; cat");
        File.WriteAllText(Path.Combine(_repo.Path, ".gitattributes"), "*.slow filter=slow\n");
        File.WriteAllText(Path.Combine(_repo.Path, "a.slow"), "content");
        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 2);
        ProgressBar progress = Find<ProgressBar>(commit, "StageProgress");
        progress.IsVisible.Should().BeFalse();

        Click(commit, "StageAllButton");

        WaitUntil(() => progress.IsVisible);
        progress.Maximum.Should().Be(2);
        WaitUntil(() => !progress.IsVisible);
        WaitUntil(() => Find<ListBox>(commit, "StagedList").ItemCount == 2);
        commit.Close();
    }

    [AvaloniaTest]
    public void Unstaging_a_rename_also_takes_its_old_name_out_of_the_index()
    {
        _repo.Run("mv", "a.txt", "renamed.txt");
        CommitWindow commit = OpenCommitWindow();
        ListBox staged = Find<ListBox>(commit, "StagedList");
        WaitUntil(() => Paths(staged).SequenceEqual(["renamed.txt"]));

        Click(commit, "UnstageAllButton");

        WaitUntil(() => staged.ItemCount == 0);
        _repo.Run("diff", "--cached", "--name-only").Trim().Should().BeEmpty("the removal of the old name must not stay staged");
        commit.Close();
    }

    [AvaloniaTest]
    public void Dragging_from_a_file_selects_upstreams_range_to_the_file_under_the_pointer()
    {
        for (int i = 0; i < 6; i++)
        {
            File.WriteAllText(Path.Combine(_repo.Path, $"f{i}.txt"), "new");
        }

        CommitWindow commit = OpenCommitWindow();
        ListBox unstaged = Find<ListBox>(commit, "UnstagedList");
        WaitUntil(() => unstaged.ItemCount == 6);
        RawInputModifiers toggle = Application.Current!.PlatformSettings!.HotkeyConfiguration.CommandModifiers == KeyModifiers.Meta
            ? RawInputModifiers.Meta
            : RawInputModifiers.Control;

        // The window selects the first file when it opens; a press on a selected file would leave the drag alone.
        Selected(unstaged).Should().NotContain(2);
        commit.MouseDown(Row(unstaged, 2), MouseButton.Left);

        // A refresh (on the window's activation, say) can fill the list again with equal rows while the button is down.
        unstaged.ItemsSource = unstaged.Items.Cast<object>().Select(item => item is FileChange change ? change with { } : item).ToList();
        unstaged.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();
        Move(commit, Row(unstaged, 4));
        Selected(unstaged).Should().Equal(2, 3, 4);
        Move(commit, Row(unstaged, 2));
        Selected(unstaged).Should().Equal([2], "on the pressed file the selection is the press's");
        Move(commit, Row(unstaged, 0));
        Selected(unstaged).Should().Equal([0, 1, 2], "upwards the range ends at the anchor as well");
        Point lastRowBottom = unstaged.ContainerFromIndex(5)!.TranslatePoint(
            new Point(4, unstaged.ContainerFromIndex(5)!.Bounds.Height + 4), commit)!.Value;
        Move(commit, lastRowBottom);
        Selected(unstaged).Should().Equal([2, 3, 4, 5], "below the last row the drag selects up to it");
        commit.MouseUp(lastRowBottom, MouseButton.Left);
        Move(commit, Row(unstaged, 0), RawInputModifiers.None);
        Selected(unstaged).Should().Equal([2, 3, 4, 5], "the drag ended with the release");

        commit.MouseDown(Row(unstaged, 0), MouseButton.Left);
        commit.MouseUp(Row(unstaged, 0), MouseButton.Left);
        commit.MouseDown(Row(unstaged, 3), MouseButton.Left, toggle);
        Move(commit, Row(unstaged, 5), toggle);
        Selected(unstaged).Should().Equal([0, 3, 4, 5], "with the toggle key the range adds to the files selected before");
        commit.MouseUp(Row(unstaged, 5), MouseButton.Left, toggle);

        commit.MouseDown(Row(unstaged, 4), MouseButton.Left);
        Move(commit, Row(unstaged, 1));
        Selected(unstaged).Should().NotContain(2, "upstream leaves a drag from a selected file to drag and drop");
        commit.MouseUp(Row(unstaged, 1), MouseButton.Left);
        commit.Close();
    }

    private static void Move(Window window, Point point, RawInputModifiers modifiers = RawInputModifiers.LeftMouseButton)
    {
        window.MouseMove(point, modifiers == RawInputModifiers.None ? modifiers : modifiers | RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
    }

    // The middle of the list's row, in the window.
    private static Point Row(ListBox list, int index)
    {
        Control row = list.ContainerFromIndex(index)!;
        return row.TranslatePoint(new Point(row.Bounds.Width / 2, row.Bounds.Height / 2), TopLevel.GetTopLevel(list)!)!.Value;
    }

    private static IEnumerable<int> Selected(ListBox list) => list.Selection.SelectedIndexes.Order();

    private static void OpenMenu(ListBox list)
    {
        list.RaiseEvent(new ContextRequestedEventArgs());
        Dispatcher.UIThread.RunJobs();
        list.ContextMenu!.Close();
    }

    private CommitWindow OpenCommitWindow()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        WaitUntil(() => Find<Button>(window, "CommitDialogButton").IsEnabled);
        Click(window, "CommitDialogButton");
        WaitUntil(() => window.OwnedWindows.OfType<CommitWindow>().Any());
        return window.OwnedWindows.OfType<CommitWindow>().Single();
    }

    // A check box item as a click leaves it: checked or not, then its click.
    private static void Click(Window window, string name, bool check)
    {
        MenuItem item = Find<MenuItem>(window, name);
        item.IsChecked = check;
        UiClicks.Raise(item, MenuItem.ClickEvent);
    }

    private static void Click(Window window, string name)
    {
        Control control = Find<Control>(window, name);
        UiClicks.Raise(control, control is MenuItem ? MenuItem.ClickEvent : Button.ClickEvent);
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
