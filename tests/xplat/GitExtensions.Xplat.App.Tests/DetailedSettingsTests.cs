using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using GitCommands;
using GitCommands.Settings;
using GitExtensions.Extensibility.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

// Upstream's DetailedSettingsPage: the push and merge window groups at the header's level, the revision graph group at
// the global level only.
internal sealed class DetailedSettingsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private TestRepository _repo = null!;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        TestAppBuilder.UseRevisionLinks();
    }

    [TearDown]
    public void TearDown() => _repo.Dispose();

    [AvaloniaTest]
    public void The_page_shows_the_level_last_chosen_on_it_when_the_settings_open_again()
    {
        MainWindow window = OpenWindow();
        SettingsWindow settings = OpenSettings(window);
        TabItem detailed = Find<TabItem>(settings, "DetailedTab");
        Find<TabControl>(settings, "Tabs").SelectedItem = detailed;
        Dispatcher.UIThread.RunJobs();
        settings.SourceHeaderOf(detailed).Level = SettingLevel.Local;
        Dispatcher.UIThread.RunJobs();
        settings.Close();
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        settings = OpenSettings(window);
        detailed = Find<TabItem>(settings, "DetailedTab");
        Find<TabControl>(settings, "Tabs").SelectedItem = detailed;
        Dispatcher.UIThread.RunJobs();

        settings.SourceHeaderOf(detailed).Level.Should().Be(SettingLevel.Local, "upstream 1cdac5aba");
        Find<CheckBox>(settings, "chkRemotesFromServer").IsEffectivelyEnabled.Should().BeTrue("the local level is edited");
        settings.SourceHeaderOf(Find<TabItem>(settings, "BuildServerTab")).Level.Should().Be(SettingLevel.Effective,
            "each page keeps its own");
        window.Close();
    }

    [AvaloniaTest]
    public void Show_untracked_files_follows_gits_setting_again_after_the_settings_close()
    {
        MainWindow window = OpenWindow();
        MenuItem showUntracked = Find<MenuItem>(window, "DiffFilesShowUntrackedMenuItem");
        WaitUntil(() => showUntracked.IsChecked);
        SettingsWindow settings = OpenSettings(window);
        _repo.Run("config", "status.showuntrackedfiles", "no");

        settings.Close();

        WaitUntil(() => !showUntracked.IsChecked);
        window.Close();
    }

    [AvaloniaTest]
    public void The_AI_prompt_shows_the_default_in_effect_and_is_stored_at_the_chosen_level()
    {
        MainWindow window = OpenWindow();
        SettingsWindow settings = OpenSettings(window);
        TabItem detailed = Find<TabItem>(settings, "DetailedTab");
        Find<TabControl>(settings, "Tabs").SelectedItem = detailed;
        Dispatcher.UIThread.RunJobs();
        TextBox prefix = Find<TextBox>(settings, "txtAiDiffPromptPrefix");
        TextBox suffix = Find<TextBox>(settings, "txtAiDiffPromptSuffix");
        prefix.Text.Should().Be(DetailedSettings.AiDiffPromptPrefix.DefaultValue, "the effective settings show the default");

        settings.SourceHeaderOf(detailed).Level = SettingLevel.Local;
        Dispatcher.UIThread.RunJobs();
        prefix.Text.Should().BeNullOrEmpty("nothing is stored at the local level");
        Click(settings, "btnAiDiffPromptDefault");
        suffix.Text.Should().Be(DetailedSettings.AiDiffPromptSuffix.DefaultValue);
        prefix.Text = "  Review this:  ";
        suffix.Text = "<empty string>";
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        DistributedSettings stored = AppServices.RevisionLinks.Open(_repo.Path, SettingLevel.Local);
        DetailedSettings.AiDiffPromptPrefix[stored].Should().Be("Review this:", "upstream trims the text");
        DetailedSettings.AiDiffPromptSuffix[stored].Should().BeEmpty("upstream's marker for an empty value");
        window.Close();
    }

    [AvaloniaTest]
    public void The_push_and_merge_window_settings_are_stored_at_the_chosen_level()
    {
        MainWindow window = OpenWindow();
        SettingsWindow settings = OpenSettings(window);
        TabItem detailed = Find<TabItem>(settings, "DetailedTab");
        Find<TabControl>(settings, "Tabs").SelectedItem = detailed;
        Dispatcher.UIThread.RunJobs();
        CheckBox fromServer = Find<CheckBox>(settings, "chkRemotesFromServer");
        fromServer.IsChecked.Should().BeFalse("nothing is configured, so the default is in effect");
        Find<TextBox>(settings, "nbMessages").Text.Should().Be("20");
        fromServer.IsEffectivelyEnabled.Should().BeFalse("upstream shows the effective settings read-only");

        settings.SourceHeaderOf(detailed).Level = SettingLevel.Local;
        Dispatcher.UIThread.RunJobs();
        fromServer.IsChecked.Should().BeNull("the level stores nothing");
        Find<TextBox>(settings, "nbMessages").Text.Should().BeEmpty();
        fromServer.IsEffectivelyEnabled.Should().BeTrue();
        Find<HeaderedContentControl>(settings, "RevisionGraphGroup").IsEffectivelyEnabled.Should()
            .BeFalse("the revision graph settings are the user's");
        fromServer.IsChecked = true;
        Find<CheckBox>(settings, "addLogMessages").IsChecked = true;
        Find<TextBox>(settings, "nbMessages").Text = "7";
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        DistributedSettings stored = AppServices.RevisionLinks.Open(_repo.Path, SettingLevel.Local);
        DetailedSettings.GetRemoteBranchesDirectlyFromRemote[stored].Should().BeTrue();
        DetailedSettings.AddMergeLogMessages[stored].Should().BeTrue();
        DetailedSettings.MergeLogMessagesCount[stored].Should().Be(7);
        window.Close();
    }

    private MainWindow OpenWindow()
    {
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => Find<ListBox>(window, "CommitList").ItemCount == 2 && !window.IsBusy);
        return window;
    }

    private static SettingsWindow OpenSettings(MainWindow window)
    {
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        return settings;
    }

    private static void Click(Window window, string name)
    {
        Control control = Find<Control>(window, name);
        UiClicks.Raise(control, control is MenuItem ? MenuItem.ClickEvent : Button.ClickEvent);
    }

    private static T Find<T>(Window window, string name)
        where T : Control
        => window.FindControl<T>(name)
           ?? window.GetLogicalDescendants().OfType<T>().FirstOrDefault(control => control.Name == name)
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
        }
    }
}
