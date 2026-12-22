using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class SplitterTrackerTests
{
    private const string Form = "TestForm";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    [SetUp]
    public void Setup() => TestAppBuilder.Splitters.Clear();

    [TearDown]
    public void TearDown() => TestAppBuilder.Splitters.Clear();

    [AvaloniaTest]
    public void A_stored_splitter_is_restored_when_its_grid_is_laid_out_and_saved_when_the_window_closes()
    {
        TestAppBuilder.Splitters.Store(Form, "columns", new SplitterSettings(800, 96, 300, null, null));
        TestAppBuilder.Splitters.Store(Form, "rows", new SplitterSettings(606, 96, 150, null, null));
        Grid columns = new() { ColumnDefinitions = new ColumnDefinitions("200,6,*") };
        Grid rows = new() { RowDefinitions = new RowDefinitions("*,6,*") };
        Window window = new() { Width = 800, Height = 606, Content = new Panel { Children = { columns, rows } } };
        SplitterTracker tracker = new(window, TestAppBuilder.Splitters, Form);
        tracker.Add("columns", columns, rows: false, SplitterFixedPanel.Panel1);
        tracker.Add("rows", rows, rows: true, SplitterFixedPanel.None, splitterWidth: 6);

        window.Show();

        WaitUntil(() => columns.ColumnDefinitions[0].ActualWidth == 300);
        WaitUntil(() => Math.Abs(rows.RowDefinitions[0].ActualHeight - 150) < 1);
        rows.RowDefinitions[2].ActualHeight.Should().BeApproximately(450, 1, "both rows keep their proportion");
        columns.ColumnDefinitions[0].Width = new GridLength(250);
        Dispatcher.UIThread.RunJobs();
        window.Close();

        TestAppBuilder.Splitters.Saved[$"{Form}.columns"].Should().Be(new SplitterSettings(800, 96, 250, false, false));
        TestAppBuilder.Splitters.Saved[$"{Form}.rows"].Distance.Should().Be(150);
    }

    [AvaloniaTest]
    public void The_default_distance_is_taken_only_while_nothing_is_stored()
    {
        Grid rows = new() { RowDefinitions = new RowDefinitions("160,5,*") };
        Window window = new() { Width = 600, Height = 400, Content = rows };
        new SplitterTracker(window, TestAppBuilder.Splitters, Form).Add("rows", rows, rows: true, SplitterFixedPanel.Panel1,
            defaultDistance: 26);
        window.Show();
        WaitUntil(() => rows.RowDefinitions[0].ActualHeight == 26);
        window.Close();

        TestAppBuilder.Splitters.Store(Form, "rows", new SplitterSettings(400, 96, 120, null, null));
        Grid stored = new() { RowDefinitions = new RowDefinitions("160,5,*") };
        window = new() { Width = 600, Height = 400, Content = stored };
        new SplitterTracker(window, TestAppBuilder.Splitters, Form).Add("rows", stored, rows: true, SplitterFixedPanel.Panel1,
            defaultDistance: 26);
        window.Show();
        WaitUntil(() => stored.RowDefinitions[0].ActualHeight == 120);
        window.Close();
    }

    [AvaloniaTest]
    public void The_blame_views_splitters_are_kept_under_upstreams_names_and_start_at_the_designers_distances()
    {
        BlameView blame = new();
        Window window = new() { Width = 600, Height = 400, Content = blame };
        blame.TrackSplitter(new SplitterTracker(window, TestAppBuilder.Splitters, "FormBlame"), "FormBlame.blameControl1");
        window.Show();
        WaitUntil(() => blame.FindControl<Grid>("Layout")!.RowDefinitions[0].ActualHeight == 160);
        WaitUntil(() => blame.GutterWidth == 186);
        window.Close();

        TestAppBuilder.Splitters.Saved["FormBlame.FormBlame.blameControl1.splitContainer1"].Distance.Should()
            .Be(160, "the commit can be read before the splitter is moved");
        TestAppBuilder.Splitters.Saved["FormBlame.FormBlame.blameControl1.splitContainer2"].Distance.Should()
            .Be(186, "and so can the authors");
    }

    [AvaloniaTest]
    public void A_default_share_sets_the_distance_only_while_nothing_is_stored()
    {
        Grid first = Show();
        WaitUntil(() => first.ColumnDefinitions[0].ActualWidth == 240);
        (TopLevel.GetTopLevel(first) as Window)!.Close();

        TestAppBuilder.Splitters.Store(Form, "columns", new SplitterSettings(600, 96, 100, null, null));
        Grid second = Show();
        WaitUntil(() => second.ColumnDefinitions[0].ActualWidth == 100);
        (TopLevel.GetTopLevel(second) as Window)!.Close();
        return;

        Grid Show()
        {
            Grid columns = new() { ColumnDefinitions = new ColumnDefinitions("200,6,*") };
            Window window = new() { Width = 600, Height = 400, Content = columns };
            new SplitterTracker(window, TestAppBuilder.Splitters, Form)
                .Add("columns", columns, rows: false, SplitterFixedPanel.None, defaultShare: 0.4);
            window.Show();
            return columns;
        }
    }

    [AvaloniaTest]
    public void A_stored_distance_too_large_for_the_first_layout_is_restored_once_the_window_is_enlarged()
    {
        TestAppBuilder.Splitters.Store(Form, "columns", new SplitterSettings(1200, 96, 900, null, null));
        Grid columns = new() { ColumnDefinitions = new ColumnDefinitions("200,6,*") };
        Window window = new() { Width = 600, Height = 400, Content = columns };
        SplitterTracker tracker = new(window, TestAppBuilder.Splitters, Form);
        tracker.Add("columns", columns, rows: false, SplitterFixedPanel.Panel1);
        window.Show();
        WaitUntil(() => columns.Bounds.Width > 0);
        columns.ColumnDefinitions[0].ActualWidth.Should().Be(200, "900 does not fit a 600 wide window");

        window.Width = 1200;

        WaitUntil(() => columns.ColumnDefinitions[0].ActualWidth == 900);
        window.Close();
    }

    [AvaloniaTest]
    public void The_browse_window_restores_a_hidden_left_panel_and_keeps_its_width()
    {
        TestAppBuilder.Splitters.Store("FormBrowse", "MainSplitContainer",
            new SplitterSettings(1000, 96, 350, Panel1Collapsed: true, Panel2Collapsed: false));
        // The layout buttons act on an open repository's panels.
        using TestRepository repository = new();
        MainWindow window = new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));
        window.Show();
        window.OpenRepository(repository.Path);
        WaitUntil(() => !window.IsBusy);
        ToggleButton toggle = Find<ToggleButton>(window, "ToggleLeftPanelButton");

        WaitUntil(() => toggle.IsChecked == false);
        Find<Grid>(window, "MainSplitGrid").ColumnDefinitions[0].Width.Value.Should().Be(0);
        UiClicks.Raise(toggle, Button.ClickEvent);
        Dispatcher.UIThread.RunJobs();
        Find<Grid>(window, "MainSplitGrid").ColumnDefinitions[0].Width.Value.Should().Be(350);
        UiClicks.Raise(toggle, Button.ClickEvent);
        window.Close();

        SplitterSettings saved = TestAppBuilder.Splitters.Saved["FormBrowse.MainSplitContainer"];
        (saved.Distance, saved.Panel1Collapsed).Should().Be((350, true));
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
