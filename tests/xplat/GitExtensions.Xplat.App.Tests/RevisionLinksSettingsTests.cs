using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitCommands;
using GitCommands.Settings;
using GitExtensions.Extensibility.Settings;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class RevisionLinksSettingsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;

    [SetUp]
    public void Setup()
    {
        _repo = new TestRepository();
        TestAppBuilder.UseRevisionLinks();
    }

    [TearDown]
    public void TearDown()
    {
        File.Delete(TestAppBuilder.RevisionLinksFile);
        TestAppBuilder.UseRevisionLinks();
        _repo.Dispose();
    }

    [AvaloniaTest]
    public void The_revision_links_tab_adds_and_stores_a_definition()
    {
        MainWindow window = NewWindow();
        window.Show();
        SettingsWindow settings = OpenSettings(window);
        Find<ListBox>(settings, "RevisionLinksList").ItemCount.Should().Be(0);
        Find<StackPanel>(settings, "RevisionLinkDetails").IsEnabled.Should().BeFalse();
        IEnumerable<MenuItem> templates =
            ((MenuFlyout)Find<SplitButton>(settings, "AddRevisionLinkButton").Flyout!).Items.OfType<MenuItem>();
        templates.Select(item => (item.Header as TextBlock)?.Text).Should().Equal("Add GitHub templates", "Add Azure DevOps templates");
        templates.Should().OnlyContain(item => item.Icon != null, "upstream's menu shows the service's icon");

        // A command-bound button is clicked only on the page shown.
        Find<TabControl>(settings, "Tabs").SelectedItem = Find<TabItem>(settings, "RevisionLinksTab");
        Dispatcher.UIThread.RunJobs();
        UiClicks.Raise(Find<SplitButton>(settings, "AddRevisionLinkButton"), SplitButton.ClickEvent);
        Find<TextBox>(settings, "RevisionLinkNameBox").Text.Should().Be("<new>");
        Find<TextBox>(settings, "RevisionLinkNameBox").Text = "Issues";
        Find<TextBox>(settings, "RevisionLinkSearchPatternBox").Text = "#\\d+";
        Find<TextBox>(settings, "RevisionLinkNestedPatternBox").Text = "\\d+";
        Find<CheckBox>(settings, "RevisionLinkLocalBranchCheck").IsChecked = true;
        RevisionLinkItem item = settings.RevisionLinkEditor.Items.Single();
        item.Rows[0].Caption = "#{0}";
        item.Rows[0].Format = "https://example.com/issues/{0}";
        item.Formats.Should().ContainSingle();
        item.Rows[1].Caption = "Other";
        Find<TabControl>(settings, "Tabs").SelectedItem = Find<TabItem>(settings, "RevisionLinksTab");
        Dispatcher.UIThread.RunJobs();
        Button? removeSecond = null;
        WaitUntil(() => (removeSecond = settings.GetVisualDescendants().OfType<Button>()
            .Where(button => button.Name == "RemoveRevisionLinkFormatButton").Skip(1).FirstOrDefault()) is not null);
        settings.GetVisualDescendants().OfType<Button>()
            .Count(button => button.Name == "RemoveRevisionLinkFormatButton" && button.IsVisible).Should().Be(2);
        UiClicks.Raise(removeSecond!, Button.ClickEvent);
        item.Formats.Select(row => row.Caption).Should().Equal("#{0}");
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        RevisionLinkItem stored = new RevisionLinkEditor(AppServices.RevisionLinks.Open(null)).Items.Single();
        (stored.Name, stored.SearchPattern, stored.NestedSearchPattern, stored.SearchMessage,
                stored.SearchLocalBranches)
            .Should().Be(("Issues", "#\\d+", "\\d+", true, true));
        stored.Formats.Single().Format.Should().Be("https://example.com/issues/{0}");

        SettingsWindow again = OpenSettings(window);
        Find<TextBox>(again, "RevisionLinkNameBox").Text.Should().Be("Issues");
        // A command-bound button is clicked only on the page shown.
        Find<TabControl>(again, "Tabs").SelectedItem = Find<TabItem>(again, "RevisionLinksTab");
        Dispatcher.UIThread.RunJobs();
        Click(again, "RemoveRevisionLinkButton");
        Find<ListBox>(again, "RevisionLinksList").ItemCount.Should().Be(0);
        Click(again, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());
        new RevisionLinkEditor(AppServices.RevisionLinks.Open(null)).Items.Should().BeEmpty();
    }

    [AvaloniaTest]
    public void The_commit_details_list_the_links_of_the_message_and_of_the_branches_at_the_commit()
    {
        DistributedSettings stored = AppServices.RevisionLinks.Open(null);
        RevisionLinkEditor editor = new(stored);
        RevisionLinkItem issues = editor.Add();
        issues.Name = "Issues";
        issues.SearchLocalBranches = true;
        issues.SearchPattern = "(#|fix-)\\d+";
        issues.NestedSearchPattern = "\\d+";
        RevisionLinkFormatItem format = issues.AddFormat();
        format.Caption = "#{0}";
        format.Format = "https://example.com/issues/{0}";
        editor.Save();
        AppServices.RevisionLinks.Save(stored);
        File.WriteAllText(Path.Combine(_repo.Path, "a.txt"), "three");
        _repo.Run("commit", "-q", "-am", "Fix #42");
        _repo.Run("branch", "fix-77");

        MainWindow window = NewWindow();
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        Find<ListBox>(window, "CommitList").SelectedIndex = 0;
        InfoTextBlock info = Find<InfoTextBlock>(window, "DetailRevisionInfo");

        IReadOnlyList<InfoSpan> RelatedLinks() =>
            info.Lines.FirstOrDefault(line => line.FirstOrDefault()?.Text.StartsWith("Related links:") == true) ?? [];

        WaitUntil(() => RelatedLinks().Count > 0);

        RelatedLinks().Where(span => span.Link is not null).Select(span => (span.Text, span.Link)).Should()
            .BeEquivalentTo(
            [
                ("#77", "https://example.com/issues/77"),
                ("#42", "https://example.com/issues/42"),
            ]);

        Find<ListBox>(window, "CommitList").SelectedIndex = 1;
        WaitUntil(() => RelatedLinks().Count == 0 && info.Lines.Count > 0);
    }

    [AvaloniaTest]
    public void The_revision_links_tab_edits_the_definitions_of_the_chosen_settings_level()
    {
        MainWindow window = NewWindow();
        window.Show();
        window.OpenRepository(_repo.Path);
        WaitUntil(() => !window.IsBusy);
        SettingsWindow settings = OpenSettings(window);
        Find<TabControl>(settings, "Tabs").SelectedItem = Find<TabItem>(settings, "RevisionLinksTab");
        Dispatcher.UIThread.RunJobs();
        SettingsSourceHeader levels = settings.SourceHeaderOf(Find<TabItem>(settings, "RevisionLinksTab"));
        levels.Levels.Should().Equal(SettingLevel.Effective, SettingLevel.Local, SettingLevel.Distributed,
            SettingLevel.Global);
        levels.Level.Should().Be(SettingLevel.Effective);
        Find<SplitButton>(settings, "AddRevisionLinkButton").IsEffectivelyEnabled.Should()
            .BeFalse("upstream shows the effective settings read-only");

        levels.Level = SettingLevel.Local;
        UiClicks.Raise(Find<SplitButton>(settings, "AddRevisionLinkButton"), SplitButton.ClickEvent);
        Find<TextBox>(settings, "RevisionLinkNameBox").Text = "Local links";
        levels.Level = SettingLevel.Effective;
        Find<ListBox>(settings, "RevisionLinksList").ItemCount.Should().Be(0, "the effective list was read before");
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());

        new RevisionLinkEditor(AppServices.RevisionLinks.Open(_repo.Path, SettingLevel.Local)).Items
            .Select(item => item.Name).Should().Equal("Local links");
        new RevisionLinkEditor(AppServices.RevisionLinks.Open(_repo.Path, SettingLevel.Global)).Items.Should()
            .BeEmpty();
        window.Close();
    }

    private static SettingsWindow OpenSettings(MainWindow window)
    {
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        return settings;
    }

    private static MainWindow NewWindow() =>
        new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));

    private static void Click(Window window, string name)
    {
        Control control = Find<Control>(window, name);
        RoutedEvent click = control is MenuItem ? MenuItem.ClickEvent : Button.ClickEvent;
        UiClicks.Raise(control, click);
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
