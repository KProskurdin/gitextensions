using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Xplat.Core.CommitHistory;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  Upstream's <c>FormLog</c>: the grid, the selected commits' files in upstream's diff groups, and a file's diff; the
///  browse window opens it for a double-click on its grid with nothing selected.
/// </summary>
internal sealed class LogWindowTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;

    private bool _showArtificial;
    private bool _showStashes;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        _showArtificial = TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits;
        _showStashes = TestAppBuilder.Preferences.ShowStashes;
    }

    [TearDown]
    public void TearDown()
    {
        TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = _showArtificial;
        TestAppBuilder.Preferences.ShowStashes = _showStashes;
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void The_selected_commits_files_are_listed_and_a_files_diff_shows()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "b.txt"), "bee");
        _repo.Run("add", "b.txt");
        _repo.Run("commit", "-q", "-m", "third");
        Window owner = new();
        owner.Show();
        LogWindow log = new(_repo.Path, TestAppBuilder.Preferences);
        _ = log.ShowDialog(owner);
        ListBox grid = Find<ListBox>(log, "RevisionGrid");
        WaitUntil(() => grid.ItemCount >= 3);

        // The latest commit alone: its own files. Then with the first commit: the files between the two, in upstream's
        // groups.
        grid.SelectedItem = grid.Items.OfType<CommitListItem>().First(item => item.Row.Subject == "third");
        WaitUntil(() => log.Files.Count > 0);
        log.Files.Select(file => file.Path).Should().Equal("b.txt");
        grid.SelectedItems!.Add(grid.Items.OfType<CommitListItem>().First(item => item.Row.Subject == "first"));
        WaitUntil(() => log.Files.Any(file => file.Path == "a.txt"));
        log.Files.Select(file => file.Path).Should().Contain(["a.txt", "b.txt"]);

        ListBox files = Find<ListBox>(log, "DiffFiles");
        files.SelectedItem = files.Items.OfType<CommitFile>().First(file => file.Path == "b.txt");
        DiffView diff = Find<DiffView>(log, "diffViewer");
        // The commit selected last is upstream's A, so the later file shows as removed.
        WaitUntil(() => diff.ViewModel.Lines.Any(line => line.Text == "-bee"));
        log.Title.Should().Be("Diff");
        log.Close();
        owner.Close();
    }

    [AvaloniaTest]
    public void The_grid_lists_the_stashes_and_has_no_ahead_and_behind_arrows()
    {
        TestAppBuilder.Preferences.ShowStashes = true;
        string branch = _repo.Run("rev-parse", "--abbrev-ref", "HEAD").Trim();
        _repo.Run("branch", "base", "HEAD~1");
        _repo.Run("branch", "-q", "--set-upstream-to", "base", branch);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "stashed");
        _repo.Run("stash", "push", "-q", "-m", "kept");
        LogWindow log = new(_repo.Path, TestAppBuilder.Preferences);
        log.Show();
        ListBox grid = Find<ListBox>(log, "RevisionGrid");
        WaitUntil(() => grid.ItemCount >= 3);

        IReadOnlyList<CommitRow> rows = [.. grid.Items.OfType<CommitListItem>().Select(item => item.Row)];
        rows.Should().Contain(row => row.IsStash);
        rows.SelectMany(row => row.Labels ?? []).Should().OnlyContain(label => label.AheadBehind == null);
        log.Close();
    }

    [AvaloniaTest]
    public void The_settings_menu_shows_the_untracked_files_only_while_it_is_checked()
    {
        TestAppBuilder.Preferences.RevisionGraphShowArtificialCommits = true;
        File.WriteAllText(Path.Combine(_repo.Path, "new.txt"), "new");
        LogWindow log = new(_repo.Path, TestAppBuilder.Preferences);
        log.Show();
        ListBox grid = Find<ListBox>(log, "RevisionGrid");
        WaitUntil(() => grid.Items.OfType<CommitListItem>().Any(item => item.Row.Hash == ArtificialCommits.WorkTreeHash));
        grid.SelectedItem = grid.Items.OfType<CommitListItem>()
            .First(item => item.Row.Hash == ArtificialCommits.WorkTreeHash);
        WaitUntil(() => log.Files.Any(file => file.Path == "new.txt"));

        ToolDropDownButton settings = Find<ToolDropDownButton>(log, "DiffFilesSettingsButton");
        MenuFlyout menu = (MenuFlyout)settings.Flyout!;
        menu.ShowAt(settings);
        MenuItem untracked = menu.Items.OfType<MenuItem>().Single(item => item.Name == "ShowUntrackedMenuItem");
        untracked.IsEnabled.Should().BeTrue("the working directory is selected");
        untracked.IsChecked = false;

        WaitUntil(() => log.Files.All(file => file.Path != "new.txt"));
        menu.Items.OfType<MenuItem>().Should().Contain(item => item.Name == "ShowDiffForAllParentsMenuItem");
        log.Close();
    }

    [AvaloniaTest]
    public void A_double_click_on_the_browse_grid_with_nothing_selected_opens_the_window()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        ListBox grid = Find<ListBox>(window, "CommitList");
        WaitUntil(() => grid.ItemCount > 0);

        grid.SelectedItems!.Clear();
        Dispatcher.UIThread.RunJobs();
        grid.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));

        WaitUntil(() => window.OwnedWindows.OfType<LogWindow>().Any());
        window.OwnedWindows.OfType<LogWindow>().Single().Close();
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
            Thread.Sleep(10);
        }
    }
}
