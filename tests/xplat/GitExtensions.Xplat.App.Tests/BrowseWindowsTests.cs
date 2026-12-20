using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using AwesomeAssertions;
using GitCommands;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Platform;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Settings;
using NSubstitute;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  Several browse windows in one process, as macOS runs the app (<see cref="BrowseWindows"/>).
/// </summary>
internal sealed class BrowseWindowsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;
    private readonly List<MainWindow> _opened = [];
    private IDisposable? _watch;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        _opened.Clear();
        _watch = Window.WindowOpenedEvent.AddClassHandler<MainWindow>((window, _) => _opened.Add(window));
    }

    [TearDown]
    public void TearDown()
    {
        _watch?.Dispose();
        BrowseWindows.InProcess = false;
        TestAppBuilder.Preferences.StartWithRecentWorkingDir = false;
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void New_Window_opens_another_browse_window_on_the_dashboard_not_the_last_repository()
    {
        MainWindow first = OpenWindow(_repo.Path);
        TestAppBuilder.Preferences.StartWithRecentWorkingDir = true;

        BrowseWindows.ViewModel.NewWindowCommand.Execute(null);

        MainWindow added = WaitForAnother(first);
        WaitUntil(() => !added.IsBusy);
        added.IsAdditional.Should().BeTrue();
        added.OpenRepositoryPath.Should().BeNull("a new window starts on the dashboard");
        BrowseWindows.Open.Should().Contain([first, added]);
    }

    [AvaloniaTest]
    public void A_folder_of_a_repository_already_shown_goes_to_its_window()
    {
        MainWindow first = OpenWindow(_repo.Path);
        string subfolder = Path.Combine(_repo.Path, "docs");
        Directory.CreateDirectory(subfolder);

        BrowseWindows.ViewModel.OpenRepositoryCommand.Execute(subfolder);
        Dispatcher.UIThread.RunJobs();

        _opened.Should().Equal([first], "no other window opens");
        BrowseWindows.Open[0].Should().BeSameAs(first);
    }

    [AvaloniaTest]
    public void A_folder_opens_in_a_window_on_the_dashboard()
    {
        MainWindow window = NewWindow();
        window.Show();
        WaitUntil(() => !window.IsBusy);

        BrowseWindows.ViewModel.OpenRepositoryCommand.Execute(_repo.Path);

        WaitUntil(() => window is { IsBusy: false, OpenRepositoryPath: not null });
        window.OpenRepositoryPath.Should().StartWith(_repo.Path);
        _opened.Should().Equal([window]);
    }

    // macOS sends the path the app was started with as an opened file too, while the window still reads the recent
    // repositories, before it opens its own.
    [AvaloniaTest]
    public void A_folder_of_the_repository_the_app_starts_on_does_not_open_it_a_second_time()
    {
        TestAppBuilder.Preferences.StartWithRecentWorkingDir = true;
        TestAppBuilder.Preferences.RecentWorkingDir = _repo.Path;
        IRecentRepositoryStore recent = AppServices.RecentRepositories;
        TaskCompletionSource<IReadOnlyList<string>> read = new();
        IRecentRepositoryStore slow = Substitute.For<IRecentRepositoryStore>();
        slow.LoadAsync().Returns(read.Task);
        slow.AddAsync(Arg.Any<string>()).Returns(call => recent.AddAsync(call.Arg<string>()));
        slow.LoadHistoryAsync().Returns(_ => recent.LoadHistoryAsync());
        AppServices.RecentRepositories = slow;
        try
        {
            MainWindow window = NewWindow();
            window.Show();
            window.IsBusy.Should().BeFalse("the opening waits for the recent repositories");

            BrowseWindows.ViewModel.OpenRepositoryCommand.Execute(_repo.Path);

            window.IsBusy.Should().BeFalse("the window opens the repository itself");
            read.SetResult([]);
            WaitUntil(() => window is { IsBusy: false, OpenRepositoryPath: not null });
            window.OpenRepositoryPath.Should().StartWith(_repo.Path);
            _opened.Should().Equal([window]);
        }
        finally
        {
            AppServices.RecentRepositories = recent;
        }
    }

    [AvaloniaTest]
    public void A_folder_of_another_repository_opens_a_new_window_and_leaves_the_shown_one()
    {
        MainWindow first = OpenWindow(_repo.Path);
        using TestRepository other = new();

        BrowseWindows.ViewModel.OpenRepositoryCommand.Execute(other.Path);

        MainWindow added = WaitForAnother(first);
        WaitUntil(() => added is { IsBusy: false, OpenRepositoryPath: not null });
        added.OpenRepositoryPath.Should().StartWith(other.Path);
        first.OpenRepositoryPath.Should().StartWith(_repo.Path);
    }

    [AvaloniaTest]
    public void New_instance_opens_a_window_of_the_process_when_the_app_keeps_its_windows_in_one()
    {
        MainWindow first = OpenWindow(_repo.Path);
        using TestRepository other = new();
        IProcessLauncher launcher = Substitute.For<IProcessLauncher>();
        BrowseWindows.InProcess = true;

        BrowseWindows.OpenInNewInstance(launcher, other.Path);

        MainWindow added = WaitForAnother(first);
        WaitUntil(() => added is { IsBusy: false, OpenRepositoryPath: not null });
        added.OpenRepositoryPath.Should().StartWith(other.Path);
        launcher.ReceivedCalls().Should().BeEmpty();
    }

    [AvaloniaTest]
    public void File_history_opens_a_browse_window_filtered_by_the_file_unless_the_setting_is_off()
    {
        MainWindow first = OpenWindow(_repo.Path);
        IProcessLauncher launcher = Substitute.For<IProcessLauncher>();
        InMemoryAppPreferences preferences = new() { UseBrowseForFileHistory = true };

        ShowHistory();

        launcher.Received(1).Start(Arg.Any<string>(), Arg.Is<IReadOnlyList<string>>(arguments =>
                arguments.SequenceEqual(new[] { "browse", _repo.Path, "--pathFilter=a.txt", "-commit=abc" })),
            _repo.Path);

        BrowseWindows.InProcess = true;
        ShowHistory();

        MainWindow added = WaitForAnother(first);
        added.StartFilters.Should().Be(new BrowseFilters("", "a.txt", "abc", FirstCommit: null, FileHistoryMode: true));

        preferences.UseBrowseForFileHistory = false;
        string? shown = null;
        BrowseWindows.ShowFileHistory(first, preferences, launcher, _repo.Path, "a.txt", ArtificialCommits.WorkTreeHash,
            commit =>
            {
                shown = commit ?? "the first commit";
                return new FileHistoryWindow(_repo.Path, preferences, "a.txt", commit, showBlame: false,
                    (_, _) => Task.CompletedTask, (_, _) => Task.CompletedTask);
            });
        shown.Should().Be("the first commit", "as upstream's window, which a working directory row would race");
        first.OwnedWindows.OfType<FileHistoryWindow>().Should().ContainSingle();

        void ShowHistory() => BrowseWindows.ShowFileHistory(first, preferences, launcher, _repo.Path, "a.txt", "abc",
            _ => throw new InvalidOperationException("the file history window is turned off"));
    }

    [AvaloniaTest]
    public void A_window_lists_a_repository_another_window_opened_once_it_is_active_again()
    {
        MainWindow first = OpenWindow(_repo.Path);
        using TestRepository other = new();
        OpenWindow(other.Path);

        first.Activate();

        MenuItem recent = first.FindControl<MenuItem>("RecentMenu")!;
        WaitUntil(() => recent.Items.OfType<MenuItem>()
            .Any(item => item.CommandParameter is string path && path.StartsWith(other.Path, StringComparison.Ordinal)));
    }

    [AvaloniaTest]
    public void A_closed_window_leaves_the_list()
    {
        MainWindow first = OpenWindow(_repo.Path);
        BrowseWindows.ViewModel.NewWindowCommand.Execute(null);
        MainWindow added = WaitForAnother(first);

        added.Close();

        BrowseWindows.Open.Should().Equal(first);
    }

    private static MainWindow NewWindow() =>
        new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));

    private static MainWindow OpenWindow(string path)
    {
        MainWindow window = NewWindow();
        window.Show();
        window.OpenRepository(path);
        WaitUntil(() => window is { IsBusy: false, OpenRepositoryPath: not null });
        return window;
    }

    private MainWindow WaitForAnother(MainWindow first)
    {
        WaitUntil(() => _opened.Any(window => window != first));
        return _opened.First(window => window != first);
    }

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
