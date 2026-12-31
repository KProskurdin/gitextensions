using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitCommands;
using GitExtensions.XK.Core.CommitHistory;
using GitExtensions.XK.Core.Operations;
using GitExtensions.XK.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.XK.App.Tests;

/// <summary>
///  Upstream's FileStatusList scrolls sideways over file names longer than the list ("Truncate long filenames" None).
/// </summary>
internal sealed class FileListScrollTests
{
    private const int FileCount = 80;

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    // The last row of the tree, so the list does not create it at first.
    private static readonly string _longName = "z" + string.Concat(Enumerable.Repeat("-long-name", 16)) + ".txt";

    private TestRepository _repo = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = new TestRepository();
        TestAppBuilder.Preferences.DiffListSorting = DiffListSortType.FilePath;
        SetTruncation(TruncatePathMethod.None);
    }

    [TearDown]
    public void TearDown()
    {
        SetTruncation(TruncatePathMethod.None);
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void A_list_scrolls_over_its_longest_name_from_the_start()
    {
        AddFiles();
        CommitWindow commit = OpenCommitWindow();
        ListBox list = FilledList(commit);
        ScrollViewer viewer = Viewer(list);

        list.ContainerFromIndex(FileCount).Should().BeNull("the test needs a longest row that is not created yet");
        double width = viewer.Extent.Width;
        width.Should().BeGreaterThan(viewer.Viewport.Width);

        list.ScrollIntoView(FileCount);
        Dispatcher.UIThread.RunJobs();
        ListBoxItem longest = (ListBoxItem)list.ContainerFromIndex(FileCount)!;
        viewer.Extent.Width.Should().Be(width, "the scroll bar does not change on the way down");
        FileRowText text = longest.GetVisualDescendants().OfType<FileRowText>().Single();
        double textEnd = text.TranslatePoint(new Point(text.Bounds.Width, 0), longest)!.Value.X;
        width.Should().BeInRange(textEnd, textEnd + 2, "the list scrolls to the end of the text and no further");

        double rowBottom = longest.TranslatePoint(new Point(0, longest.Bounds.Height), viewer)!.Value.Y;
        rowBottom.Should().BeLessThanOrEqualTo(viewer.Viewport.Height + 0.5);
        viewer.Viewport.Height.Should().BeLessThan(viewer.Bounds.Height, "the scroll bar lies below the last row, not over it");
        commit.Close();
    }

    [AvaloniaTest]
    public void The_wheel_with_Shift_scrolls_sideways_and_a_new_fill_scrolls_to_the_left()
    {
        Directory.CreateDirectory(Path.Combine(_repo.Path, "folder"));
        File.WriteAllText(Path.Combine(_repo.Path, "folder", "b.txt"), "b");
        AddFiles();
        CommitWindow commit = OpenCommitWindow();
        ListBox list = FilledList(commit);
        ScrollViewer viewer = Viewer(list);

        commit.MouseWheel(list.TranslatePoint(new Point(20, 20), commit)!.Value, new Vector(0, -2), RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
        double left = viewer.Offset.X;
        left.Should().BeGreaterThan(0);
        viewer.Offset.Y.Should().Be(0);

        list.SelectedIndex = 4;
        Dispatcher.UIThread.RunJobs();
        viewer.Offset.X.Should().Be(left, "selecting a row does not scroll sideways");

        // A double-click also stages the selected files, which fills the lists again.
        list.SelectedItems!.Clear();
        list.ContainerFromItem(list.Items.OfType<FileTreeRow>().Single())!
            .RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));
        Dispatcher.UIThread.RunJobs();
        list.Items.OfType<FileTreeRow>().Single().IsExpanded.Should().BeFalse();
        viewer.Offset.X.Should().Be(left, "collapsing a folder does not scroll sideways");

        FileFilterBox filter = Find<FileFilterBox>(commit, "UnstagedFilterBox");
        filter.Text = "txt";
        Dispatcher.UIThread.RunJobs();
        viewer.Offset.X.Should().Be(0, "upstream's ScrollLeftMost");

        filter.Text = "^f0";
        Dispatcher.UIThread.RunJobs();
        viewer.Extent.Width.Should().BeLessThanOrEqualTo(viewer.Viewport.Width, "the names shown fit");
        commit.Close();
    }

    [AvaloniaTest]
    public void A_list_that_shortens_its_names_does_not_scroll_sideways()
    {
        AddFiles();
        CommitWindow commit = OpenCommitWindow();
        ListBox list = FilledList(commit);
        ScrollViewer viewer = Viewer(list);
        viewer.Extent.Width.Should().BeGreaterThan(viewer.Viewport.Width);

        foreach (TruncatePathMethod method in new[]
                 {
                     TruncatePathMethod.Compact, TruncatePathMethod.TrimStart, TruncatePathMethod.FileNameOnly,
                 })
        {
            SetTruncation(method);
            Dispatcher.UIThread.RunJobs();
            viewer.Extent.Width.Should().BeLessThanOrEqualTo(viewer.Viewport.Width, $"{method} shortens the names");
        }

        SetTruncation(TruncatePathMethod.None);
        Dispatcher.UIThread.RunJobs();
        viewer.Extent.Width.Should().BeGreaterThan(viewer.Viewport.Width);
        commit.Close();
    }

    [AvaloniaTest]
    public void A_drag_below_the_rows_selects_and_scrolls_with_a_scroll_bar_there()
    {
        AddFiles();
        CommitWindow commit = OpenCommitWindow();
        ListBox list = FilledList(commit);
        ScrollViewer viewer = Viewer(list);
        int last = Enumerable.Range(0, FileCount).Last(index => list.ContainerFromIndex(index) is { } row
            && row.TranslatePoint(new Point(0, row.Bounds.Height), viewer)!.Value.Y <= viewer.Viewport.Height);
        Point start = list.ContainerFromIndex(last)!.TranslatePoint(new Point(30, 5), commit)!.Value;
        double top = viewer.Offset.Y;

        commit.MouseDown(start, MouseButton.Left);
        for (int step = 0; step < 3; step++)
        {
            commit.MouseMove(list.TranslatePoint(new Point(30 + step, list.Bounds.Height + 5), commit)!.Value,
                RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
        }

        list.Selection.SelectedIndexes.Should().Contain([last, last + 1, last + 2]);
        viewer.Offset.Y.Should().BeGreaterThan(top);
        commit.MouseUp(start, MouseButton.Left);
        commit.Close();
    }

    [AvaloniaTest]
    public void The_diff_tabs_list_scrolls_sideways_and_not_while_it_is_empty()
    {
        File.WriteAllText(Path.Combine(_repo.Path, _longName), "x");
        _repo.Run("add", "-A");
        _repo.Run("commit", "-q", "-m", "long name");
        MainWindow window = OpenMainWindow();
        Find<TabControl>(window, "DetailTabs").SelectedItem = Find<TabItem>(window, "DiffTab");
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedItem = commits.Items.Cast<CommitListItem>().Single(item => item.Row.Subject == "long name");
        ListBox list = Find<ListBox>(window, "CommitFilesList");
        WaitUntil(() => list.Items.OfType<CommitFile>().Any() && list.Scroll is not null);
        Dispatcher.UIThread.RunJobs();
        ScrollViewer viewer = Viewer(list);

        viewer.Extent.Width.Should().BeGreaterThan(viewer.Viewport.Width);

        list.ItemsSource = null;
        Dispatcher.UIThread.RunJobs();
        viewer.Extent.Width.Should().BeLessThanOrEqualTo(viewer.Viewport.Width);
        window.Close();
    }

    [AvaloniaTest]
    public void The_stash_windows_list_scrolls_sideways()
    {
        File.WriteAllText(Path.Combine(_repo.Path, _longName), "x");
        _repo.Run("add", "-A");
        _repo.Run("stash", "-q");
        StashWindow window = new(_repo.Path, new RepositoryOperationsViewModel(new GitOperations()),
            TestAppBuilder.Preferences);
        window.Show();
        WaitUntil(() => window.StashesLoaded.IsCompleted && !window.IsLoadingFiles);
        ListBox list = Find<ListBox>(window, "FilesList");
        WaitUntil(() => list.Items.OfType<StashFileRow>().Any(row => row.IsFile) && list.Scroll is not null);
        Dispatcher.UIThread.RunJobs();

        Viewer(list).Extent.Width.Should().BeGreaterThan(Viewer(list).Viewport.Width);
        window.Close();
    }

    private static void SetTruncation(TruncatePathMethod method)
    {
        TestAppBuilder.Preferences.TruncatePathMethod = method;
        FilePathTrimming.Apply(TestAppBuilder.Preferences);
    }

    private void AddFiles()
    {
        for (int i = 0; i < FileCount; i++)
        {
            File.WriteAllText(Path.Combine(_repo.Path, $"f{i:00}.txt"), "x");
        }

        File.WriteAllText(Path.Combine(_repo.Path, _longName), "x");
    }

    private static ListBox FilledList(CommitWindow commit)
    {
        ListBox list = Find<ListBox>(commit, "UnstagedList");

        // The window reads the files again as it opens, and that new fill scrolls the list to the left.
        WaitUntil(() => commit.ChangesLoaded is { IsCompleted: true } && list.Items.OfType<FileChange>().Count() > FileCount
            && list.Scroll is not null);
        Dispatcher.UIThread.RunJobs();
        return list;
    }

    private static ScrollViewer Viewer(ListBox list) => (ScrollViewer)list.Scroll!;

    private CommitWindow OpenCommitWindow()
    {
        MainWindow window = OpenMainWindow();
        WaitUntil(() => Find<Button>(window, "CommitDialogButton").IsEnabled);
        UiClicks.Click(Find<Button>(window, "CommitDialogButton"));
        WaitUntil(() => window.OwnedWindows.OfType<CommitWindow>().Any());
        return window.OwnedWindows.OfType<CommitWindow>().Single();
    }

    private MainWindow OpenMainWindow()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        return window;
    }

    private static T Find<T>(Window window, string name) where T : Control
        => window.FindControl<T>(name) ??
           window.GetLogicalDescendants().OfType<T>().FirstOrDefault(control => control.Name == name) ??
           throw new InvalidOperationException($"Control {name} not found");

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
