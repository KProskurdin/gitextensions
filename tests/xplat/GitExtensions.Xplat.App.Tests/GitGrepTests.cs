using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitCommands;
using GitExtensions.Xplat.Core.CommitHistory;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  Upstream's "Find in commit files using git-grep" in the Diff tab (<see cref="GitGrepBox"/>): the box, the toolbar
///  button, the window and the "grep" group with the matches in the viewer.
/// </summary>
internal sealed class GitGrepTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private TestRepository _repo = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = new TestRepository();
        File.WriteAllText(Path.Combine(_repo.Path, "found.txt"), "first\nthe needle here\nlast\n");
        File.WriteAllText(Path.Combine(_repo.Path, "other.txt"), "nothing\n");
        _repo.Run("add", "-A");
        _repo.Run("commit", "-q", "-m", "add files");
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Preferences.ShowFindInCommitFilesGitGrep = false;
        TestAppBuilder.Preferences.FindInFilesGitGrepTypeIndex = 1;
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void The_box_lists_the_matching_files_in_upstreams_grep_group_and_the_viewer_shows_the_matches()
    {
        TestAppBuilder.Preferences.ShowFindInCommitFilesGitGrep = true;
        MainWindow window = OpenWindow();
        ListBox files = ShowCommitFiles(window);
        ComboBox box = Find<ComboBox>(window, "DiffFilesGitGrepBox");
        box.IsVisible.Should().BeTrue("upstream's setting shows the box");

        box.Text = "needle";

        WaitUntil(() => window.DiffGitGrep!.Searched.IsCompleted
                        && files.Items.OfType<CommitFile>().Any(file => file.Group?.IsGrep == true));
        files.Items.OfType<DiffGroupHeader>().Last().Group.IsGrep.Should().BeTrue("upstream lists the grep group last");
        files.Items.OfType<CommitFile>().Where(file => file.Group?.IsGrep == true).Select(file => file.Path)
            .Should().Equal("found.txt");
        Find<Button>(window, "DiffFilesGitGrepDeleteButton").IsVisible.Should().BeTrue();

        files.SelectedItem = files.Items.OfType<CommitFile>().Single(file => file.Group?.IsGrep == true);

        DiffView viewer = Find<DiffView>(window, "CommitDiff");
        // The first file, selected when the list was filled, may still show its diff of the same line.
        WaitUntil(() => viewer.Lines.Any(line => line.NewNumber == "2" && line.Runs?.Any(run => run.Bold) == true));
        DiffLineItem match = viewer.Lines.Single(line => line.NewNumber == "2");
        match.Text.Should().Be("the needle here");
        match.Runs!.Single(run => run.Bold).Text.Should().Be("needle");

        UiClicks.Raise(Find<Button>(window, "DiffFilesGitGrepDeleteButton"), Button.ClickEvent);
        WaitUntil(() => window.DiffGitGrep!.Searched.IsCompleted
                        && files.Items.OfType<CommitFile>().Any()
                        && !files.Items.OfType<DiffGroupHeader>().Any(header => header.Group.IsGrep));
        window.Close();
    }

    [AvaloniaTest]
    public void The_toolbar_button_shows_and_hides_the_box_as_upstreams_input_box_choice()
    {
        MainWindow window = OpenWindow();
        ComboBox box = Find<ComboBox>(window, "DiffFilesGitGrepBox");
        SplitButton button = Find<SplitButton>(window, "DiffFilesGitGrepButton");
        box.IsVisible.Should().BeFalse();

        UiClicks.Raise(button, SplitButton.ClickEvent);
        box.IsVisible.Should().BeTrue();
        TestAppBuilder.Preferences.ShowFindInCommitFilesGitGrep.Should().BeTrue();

        UiClicks.Raise(button, SplitButton.ClickEvent);
        box.IsVisible.Should().BeFalse();
        window.DiffGitGrep!.Window.Should().BeNull("upstream's default shows the box only");
        window.Close();
    }

    [AvaloniaTest]
    public void The_hotkey_opens_upstreams_window_whose_Find_searches_and_whose_closing_clears_the_search()
    {
        MainWindow window = OpenWindow();
        ListBox files = ShowCommitFiles(window);
        files.SelectedItem = files.Items.OfType<CommitFile>().First();
        WaitUntil(() => files.ContainerFromItem(files.SelectedItem!) is not null);
        files.ContainerFromItem(files.SelectedItem!)!.Focus();

        window.KeyPress(Key.F, TestKeys.Command | RawInputModifiers.Shift, PhysicalKey.F, keySymbol: null);

        WaitUntil(() => window.DiffGitGrep!.Window is not null);
        FindInCommitFilesGitGrepWindow grep = window.DiffGitGrep!.Window!;
        grep.GitGrepExpressionText = "needle";
        UiClicks.Raise(Find<Button>(grep, "btnSearch"), Button.ClickEvent);
        WaitUntil(() => window.DiffGitGrep.Searched.IsCompleted
                        && files.Items.OfType<CommitFile>().Any(file => file.Group?.IsGrep == true));

        grep.Close();

        WaitUntil(() => window.DiffGitGrep.Searched.IsCompleted
                        && !files.Items.OfType<DiffGroupHeader>().Any(header => header.Group.IsGrep)
                        && files.Items.OfType<CommitFile>().Any());
        window.DiffGitGrep.Text.Should().BeEmpty("upstream clears a search the hidden box cannot keep");
        window.Close();
    }

    [AvaloniaTest]
    public void The_hotkey_works_from_the_list_after_one_click_and_from_the_diff_and_the_filter_box()
    {
        MainWindow window = OpenWindow();
        ListBox files = ShowCommitFiles(window);
        CommitFile file = files.Items.OfType<CommitFile>().Last();
        WaitUntil(() => files.ContainerFromItem(file) is not null);
        Control container = files.ContainerFromItem(file)!;
        Point point = container.TranslatePoint(new Point(40, container.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        DiffView diff = Find<DiffView>(window, "CommitDiff");
        WaitUntil(() => Equals(files.SelectedItem, file) && diff.Lines.Any(line => line.Text.Contains("nothing")));

        OpensGitGrep("the file list");

        diff.FocusText();
        OpensGitGrep("the diff's text");

        Find<FileFilterBox>(window, "DiffFilesFilterBox").GetVisualDescendants().OfType<TextBox>().First().Focus();
        OpensGitGrep("the filter box");

        Find<FileFilterBox>(window, "DiffFilesFilterBox").GetVisualDescendants().OfType<TextBox>().First().Focus();
        window.KeyPress(Key.T, RawInputModifiers.None, PhysicalKey.T, "t");
        Dispatcher.UIThread.RunJobs();
        Find<TabControl>(window, "DetailTabs").SelectedItem.Should()
            .BeSameAs(Find<TabItem>(window, "DiffTab"), "a letter typed in the filter box is no hotkey");
        window.Close();
        return;

        void OpensGitGrep(string from)
        {
            Dispatcher.UIThread.RunJobs();
            window.KeyPress(Key.F, TestKeys.Command | RawInputModifiers.Shift, PhysicalKey.F, keySymbol: null);
            Dispatcher.UIThread.RunJobs();
            window.DiffGitGrep!.Window.Should().NotBeNull($"upstream's hotkey works from {from}");
            window.DiffGitGrep.Window!.Close();
            WaitUntil(() => window.DiffGitGrep.Window is null && window.DiffGitGrep.Searched.IsCompleted
                            && files.Items.OfType<CommitFile>().Count() == 2 && !window.IsBusy);
            files.SelectedItem = files.Items.OfType<CommitFile>().Last();
            window.Activate();
        }
    }

    [AvaloniaTest]
    public void The_file_tree_follows_the_shared_setting_and_lists_only_the_files_git_grep_matched()
    {
        MainWindow window = OpenWindow();
        TabControl tabs = Find<TabControl>(window, "DetailTabs");
        tabs.SelectedItem = Find<TabItem>(window, "DiffTab");
        UiClicks.Raise(Find<SplitButton>(window, "DiffFilesGitGrepButton"), SplitButton.ClickEvent);
        tabs.SelectedItem = Find<TabItem>(window, "FileTreeTab");
        ComboBox box = Find<ComboBox>(window, "FileTreeGitGrepBox");
        // The tab's content binds once it is shown.
        Dispatcher.UIThread.RunJobs();
        box.IsVisible.Should().BeTrue("both lists follow upstream's ShowFindInCommitFilesGitGrep");
        TreeView tree = Find<TreeView>(window, "FileTreeView");
        WaitUntil(() => Files(tree).Contains("other.txt"));

        box.Text = "needle";

        WaitUntil(() => window.FileTreeGitGrep!.Searched.IsCompleted && Files(tree).SequenceEqual(["found.txt"]));
        tree.SelectedItem = ((IReadOnlyList<FileTreeNode>)tree.ItemsSource!).Single();
        DiffView viewer = Find<DiffView>(window, "FileContentView");
        WaitUntil(() => viewer.Lines.Any(line => line.NewNumber == "2"));
        viewer.Lines.Single(line => line.NewNumber == "2").Runs!.Single(run => run.Bold).Text.Should().Be("needle");

        UiClicks.Raise(Find<Button>(window, "FileTreeGitGrepDeleteButton"), Button.ClickEvent);
        WaitUntil(() => Files(tree).Contains("other.txt"));
        window.Close();

        static IEnumerable<string> Files(TreeView tree)
            => (tree.ItemsSource as IReadOnlyList<FileTreeNode> ?? []).SelectMany(root => root.Files())
                .Select(file => file.Path);
    }

    private MainWindow OpenWindow()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        return window;
    }

    private static ListBox ShowCommitFiles(MainWindow window)
    {
        Find<TabControl>(window, "DetailTabs").SelectedItem = Find<TabItem>(window, "DiffTab");
        ListBox commits = Find<ListBox>(window, "CommitList");
        WaitUntil(() => commits.Items.Cast<CommitListItem>().Any(item => item.Row.Subject == "add files"));
        commits.SelectedItem = commits.Items.Cast<CommitListItem>().First(item => item.Row.Subject == "add files");
        ListBox files = Find<ListBox>(window, "CommitFilesList");
        WaitUntil(() => files.Items.OfType<CommitFile>().Count() == 2);
        return files;
    }

    private static T Find<T>(Control root, string name)
        where T : Control
        => root.FindControl<T>(name)
           ?? root.GetLogicalDescendants().OfType<T>().FirstOrDefault(control => control.Name == name)
           ?? throw new InvalidOperationException($"No control named {name}");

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
            Thread.Sleep(10);
        }
    }
}
