using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class GeneralSettingsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        Reset();
    }

    [TearDown]
    public void TearDown()
    {
        Reset();
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void The_view_menu_switches_the_grid_between_relative_and_full_dates_of_the_author_or_the_committer()
    {
        _repo.Run("-c", "user.name=Test", "commit", "-q", "--allow-empty", "-m", "third",
            "--date=2001-02-03T04:05:06");
        DateTime authored = UnixDate(_repo.Run("log", "-1", "--format=%at"));
        DateTime committed = UnixDate(_repo.Run("log", "-1", "--format=%ct"));
        MainWindow window = OpenWindow();
        ListBox grid = Find<ListBox>(window, "CommitList");
        WaitUntil(() => grid.ItemCount == 3);
        string relative = FirstRowDate(window);

        Click(window, "ShowRelativeDateMenuItem");
        WaitUntil(() => FirstRowDate(window) == authored.ToString("G"));
        Click(window, "ShowAuthorDateMenuItem");
        WaitUntil(() => FirstRowDate(window) == committed.ToString("G"));

        relative.Should().NotBe(authored.ToString("G"));
        TestAppBuilder.Preferences.RelativeDate.Should().BeFalse();
        TestAppBuilder.Preferences.ShowAuthorDate.Should().BeFalse();
    }

    [AvaloniaTest]
    public void The_app_opens_the_repository_used_last_when_the_setting_asks_for_it()
    {
        MainWindow first = OpenWindow();
        TestAppBuilder.Preferences.RecentWorkingDir.Should().Be(first.OpenRepositoryPath);
        first.Close();

        TestAppBuilder.Preferences.StartWithRecentWorkingDir = true;
        MainWindow second = NewWindow();
        second.Show();

        WaitUntil(() => Find<ListBox>(second, "CommitList").ItemCount == 2);
        second.OpenRepositoryPath.Should().Be(TestAppBuilder.Preferences.RecentWorkingDir);
    }

    [AvaloniaTest]
    public void The_commit_button_shows_the_number_of_changes_only_when_the_setting_asks_for_it()
    {
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "changed");
        MainWindow window = OpenWindow();
        ToolButton commit = Find<ToolButton>(window, "CommitDialogButton");
        WaitUntil(() => commit.Text == "Commit (1)");
        commit.Image.Should().Be("RepoStateDirty");

        TestAppBuilder.Preferences.ShowGitStatusInBrowseToolbar = false;
        Click(window, "RefreshMenuItem");

        // Upstream's RepoStateVisualiser is not asked then: the button shows the clean image.
        WaitUntil(() => commit.Text == "Commit");
        commit.Image.Should().Be("RepoStateClean");
    }

    [AvaloniaTest]
    public void The_settings_window_saves_the_general_and_appearance_choices()
    {
        MainWindow window = NewWindow();
        window.Show();
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);

        Find<CheckBox>(settings, "RelativeDateCheck").IsChecked.Should().BeTrue();
        Find<CheckBox>(settings, "StartWithRecentWorkingDirCheck").IsChecked = true;
        Find<CheckBox>(settings, "ShowCommitCountCheck").IsChecked = false;
        Find<CheckBox>(settings, "RelativeDateCheck").IsChecked = false;

        // English and upstream's translations next to the app, as upstream's appearance page lists them.
        ComboBox languages = Find<ComboBox>(settings, "LanguageBox");
        languages.SelectedItem.Should().Be("English");
        languages.Items.Should().Contain(["English", "German", "Japanese"]);
        languages.SelectedItem = "German";
        Find<ComboBox>(settings, "DefaultCloneDestinationBox").Text = " /src ";
        CheckBox console = Find<CheckBox>(settings, "chkShowGitCommandLine");
        console.IsVisible.Should().Be(OperatingSystem.IsWindows(), "only Windows gives git a console window");
        console.IsChecked = true;
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        TestAppBuilder.Preferences.ShowGitCommandLine.Should().BeTrue();
        TestAppBuilder.Preferences.StartWithRecentWorkingDir.Should().BeTrue();
        TestAppBuilder.Preferences.ShowGitStatusInBrowseToolbar.Should().BeFalse();
        TestAppBuilder.Preferences.RelativeDate.Should().BeFalse();
        TestAppBuilder.Preferences.DefaultCloneDestinationPath.Should().Be("/src");
        TestAppBuilder.Preferences.Translation.Should().Be("German");
        WaitUntil(() => Find<MenuItem>(window, "ShowRelativeDateMenuItem").IsChecked == false);
    }

    [AvaloniaTest]
    public void Submodule_status_is_offered_only_while_a_git_status_count_is_shown_as_upstreams()
    {
        MainWindow window = NewWindow();
        window.Show();
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        try
        {
            CheckBox status = Find<CheckBox>(settings, "ShowSubmoduleStatusCheck");
            (status.IsEnabled, status.IsChecked).Should().Be((true, false), "upstream's default is off");
            status.IsChecked = true;
            Find<CheckBox>(settings, "ShowCommitCountCheck").IsChecked = false;
            Find<CheckBox>(settings, "ShowArtificialCountCheck").IsChecked = false;
            (status.IsEnabled, status.IsChecked).Should().Be((false, false));
            Find<CheckBox>(settings, "ShowArtificialCountCheck").IsChecked = true;
            status.IsEnabled.Should().BeTrue();
            status.IsChecked = true;
            Click(settings, "SaveButton");
            WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

            TestAppBuilder.Preferences.ShowSubmoduleStatus.Should().BeTrue();
            TestAppBuilder.Preferences.ShowGitStatusInBrowseToolbar.Should().BeFalse();
        }
        finally
        {
            TestAppBuilder.Preferences.ShowSubmoduleStatus = false;
            TestAppBuilder.Preferences.ShowGitStatusInBrowseToolbar = true;
            TestAppBuilder.Preferences.ShowGitStatusForArtificialCommits = true;
        }
    }

    [AvaloniaTest]
    public void The_general_page_saves_upstreams_behaviour_and_performance_settings()
    {
        MainWindow window = NewWindow();
        window.Show();
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        try
        {
            Find<CheckBox>(settings, "UpdateSubmodulesCheck").IsChecked.Should().BeNull("upstream asks by default");
            Find<CheckBox>(settings, "CommitsLimitCheck").IsChecked.Should().BeTrue();
            ComboBox pullActions = Find<ComboBox>(settings, "DefaultPullActionBox");
            pullActions.SelectedItem!.ToString().Should().Be("Pull - merge");

            Find<CheckBox>(settings, "UseHistogramDiffCheck").IsChecked = true;
            Find<CheckBox>(settings, "UpdateSubmodulesCheck").IsChecked = false;
            Find<CheckBox>(settings, "FollowRenamesExactCheck").IsChecked = true;
            Find<CheckBox>(settings, "ShowStashCountCheck").IsChecked = true;
            Find<CheckBox>(settings, "CommitsLimitCheck").IsChecked = false;
            pullActions.SelectedItem = pullActions.Items.OfType<PullActionOption>()
                .Single(option => option.Action == GitExtensions.Extensibility.Git.GitPullAction.Rebase);
            Click(settings, "SaveButton");
            WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

            TestAppBuilder.Preferences.UseHistogramDiffAlgorithm.Should().BeTrue();
            TestAppBuilder.Preferences.UpdateSubmodulesOnCheckout.Should().BeFalse();
            TestAppBuilder.Preferences.FileHistory.ExactRenamesOnly.Should().BeTrue();
            TestAppBuilder.Preferences.ShowStashCount.Should().BeTrue();
            TestAppBuilder.Preferences.MaxRevisionGraphCommits.Should().Be(0, "an unchecked limit is stored as none");
            TestAppBuilder.Preferences.DefaultPullAction.Should()
                .Be(GitExtensions.Extensibility.Git.GitPullAction.Rebase);
            // As upstream, the pull button shows the default action once the window has applied the settings.
            WaitUntil(() => Find<ToolSplitButton>(window, "PullButton").Image == "PullRebase");
        }
        finally
        {
            TestAppBuilder.Preferences.UseHistogramDiffAlgorithm = false;
            TestAppBuilder.Preferences.UpdateSubmodulesOnCheckout = null;
            TestAppBuilder.Preferences.FileHistory = new FileHistoryOptions();
            TestAppBuilder.Preferences.ShowStashCount = false;
            TestAppBuilder.Preferences.MaxRevisionGraphCommits = 100000;
            TestAppBuilder.Preferences.DefaultPullAction = GitExtensions.Extensibility.Git.GitPullAction.Merge;
        }
    }

    [AvaloniaTest]
    public void Typing_into_the_grid_selects_the_next_matching_commit_as_upstreams_quick_search()
    {
        MainWindow window = OpenWindow();
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedIndex = 0;
        commits.Focus();

        commits.RaiseEvent(new Avalonia.Input.TextInputEventArgs
        {
            RoutedEvent = Avalonia.Input.InputElement.TextInputEvent, Text = "fir", Source = commits,
        });

        ((CommitListItem)commits.SelectedItem!).Row.Subject.Should().Be("first");
        Find<TextBlock>(window, "QuickSearchText").Text.Should().Be("Searching for: fir");
        Find<Border>(window, "QuickSearchPanel").IsVisible.Should().BeTrue();

        PressEscape().Handled.Should().BeTrue("Escape closes the search and does nothing else");
        Find<Border>(window, "QuickSearchPanel").IsVisible.Should().BeFalse();
        PressEscape().Handled.Should().BeFalse("without a search Escape is left to the hotkeys");
        return;

        Avalonia.Input.KeyEventArgs PressEscape()
        {
            Avalonia.Input.KeyEventArgs key = new()
            {
                RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Escape, Source = commits,
            };
            commits.RaiseEvent(key);
            return key;
        }
    }

    [AvaloniaTest]
    public void The_browse_repository_window_page_shows_the_git_grep_box_and_hides_the_GPG_tab_when_saved()
    {
        MainWindow window = OpenWindow();
        ListBox commits = Find<ListBox>(window, "CommitList");
        commits.SelectedIndex = commits.Items.OfType<CommitListItem>().ToList().FindIndex(item => item.Row.Subject == "second");
        WaitUntil(() => Find<TabItem>(window, "GpgInfoTab").IsVisible);
        Find<TabControl>(window, "DetailTabs").SelectedItem = Find<TabItem>(window, "DiffTab");

        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        Find<CheckBox>(settings, "chkShowFindInCommitFilesGitGrep").IsChecked.Should().BeFalse();
        Find<CheckBox>(settings, "chkShowGpgInformation").IsChecked.Should().BeTrue();
        Find<CheckBox>(settings, "chkShowFindInCommitFilesGitGrep").IsChecked = true;
        Find<CheckBox>(settings, "chkShowGpgInformation").IsChecked = false;
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        TestAppBuilder.Preferences.ShowFindInCommitFilesGitGrep.Should().BeTrue();
        TestAppBuilder.Preferences.ShowGpgInformation.Should().BeFalse();
        WaitUntil(() => !Find<TabItem>(window, "GpgInfoTab").IsVisible);
        WaitUntil(() => window.DiffGitGrep!.BoxVisible);
    }

    private static void Reset()
    {
        TestAppBuilder.Preferences.RelativeDate = true;
        TestAppBuilder.Preferences.ShowAuthorDate = true;
        TestAppBuilder.Preferences.StartWithRecentWorkingDir = false;
        TestAppBuilder.Preferences.RecentWorkingDir = null;
        TestAppBuilder.Preferences.DefaultCloneDestinationPath = "";
        TestAppBuilder.Preferences.ShowGitStatusInBrowseToolbar = true;
        TestAppBuilder.Preferences.Translation = ChooseTranslationWindow.English;
        TestAppBuilder.Preferences.ShowGpgInformation = true;
        TestAppBuilder.Preferences.ShowFindInCommitFilesGitGrep = false;
        TestAppBuilder.Preferences.ShowGitCommandLine = false;
    }

    private static DateTime UnixDate(string seconds)
        => DateTimeOffset.FromUnixTimeSeconds(long.Parse(seconds.Trim(), CultureInfo.InvariantCulture)).LocalDateTime;

    private static string FirstRowDate(MainWindow window)
        => (Find<ListBox>(window, "CommitList").Items[0] as CommitListItem)?.Row.Date ?? "";

    private static MainWindow NewWindow() =>
        new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));

    private MainWindow OpenWindow()
    {
        MainWindow window = NewWindow();
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy &&
                        Find<ListBox>(window, "CommitList").ItemCount > 0);
        return window;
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
