using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using GitCommands;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

// The macOS menu bar's copy of the browse window's menu (PLAN.md question 15). The copy is a NativeMenu, which the headless
// platform does not show, so these open it as macOS's opening does and click it through Avalonia's exporter call, on
// every OS.
internal sealed class SystemMenuBarTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    private TestRepository _repo = null!;

    [SetUp]
    public void Setup() => _repo = new TestRepository();

    [TearDown]
    public void TearDown() => _repo.Dispose();

    [AvaloniaTest]
    public void The_top_menus_are_the_windows_and_follow_it_from_the_dashboard_to_a_repository()
    {
        MainWindow window = NewWindow();
        window.Show();
        Menu menu = window.FindControl<Menu>("MainMenu")!;
        NativeMenu bar = SystemMenuBar.Mirror(menu);
        Top(bar).Should().Equal(Top(menu));
        Top(bar).Should().Contain(("Dashboard", true));

        Open(window, _repo.Path);

        Top(bar).Should().Equal(Top(menu));
        Top(bar).Should().Contain([("Dashboard", false), ("Repository", true), ("Commands", true)]);
    }

    [AvaloniaTest]
    public void A_submenu_is_copied_when_it_opens_with_texts_separators_and_enabled_state()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        MenuItem commands = window.FindControl<MenuItem>("CommandsMenu")!;

        NativeMenu copy = Submenu(SystemMenuBar.Mirror(window.FindControl<Menu>("MainMenu")!), "Commands");

        copy.Items.Select(Row).Should().Equal(commands.Items.Select(item => item switch
        {
            MenuItem source => (SystemMenuBar.Text(source.Header),
                source.IsEnabled && (source.Command?.CanExecute(source.CommandParameter) ?? true)),
            _ => ("-", true),
        }));
        copy.Items.Select(Row).Should().Contain([("Commit...", true), ("Pull/Fetch...", true)],
            "as upstream, a repository without remotes can open the pull dialog to add one");
    }

    [AvaloniaTest]
    public void A_click_on_a_copy_runs_the_windows_item_and_the_next_opening_shows_its_check()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        bool shown = window.GridViewMenu.ShowTags;
        NativeMenu view = Submenu(SystemMenuBar.Mirror(window.FindControl<Menu>("MainMenu")!), "View");
        NativeMenuItem showTags = Item(view, "Show tags");
        showTags.IsChecked.Should().Be(shown);

        ((INativeMenuItemExporterEventsImplBridge)showTags).RaiseClicked();
        Dispatcher.UIThread.RunJobs();

        window.GridViewMenu.ShowTags.Should().Be(!shown, "the copy runs the View menu's command once");
        SystemMenuBar.Open(view);
        Item(view, "Show tags").IsChecked.Should().Be(!shown);
    }

    // The menu bar shows the submenu's title, which Avalonia sets once.
    [AvaloniaTest]
    public void A_top_menu_whose_text_changes_gets_a_new_item_with_a_new_submenu_at_its_place()
    {
        MenuItem host = new() { Header = "(Repository hosts)" };
        Menu menu = new() { Items = { new MenuItem { Header = "_View" }, host, new MenuItem { Header = "_Help" } } };
        NativeMenu bar = SystemMenuBar.Mirror(menu);
        NativeMenuItem before = (NativeMenuItem)bar.Items[1];

        host.Header = "GitHub";
        host.IsVisible = false;

        Top(bar).Should().Equal(("View", true), ("GitHub", false), ("Help", true));
        bar.Items[1].Should().NotBeSameAs(before);
        ((NativeMenuItem)bar.Items[1]).Menu.Should().NotBeSameAs(before.Menu);
    }

    [AvaloniaTest]
    public void The_items_have_their_keys_only_while_the_menu_is_open_so_macOS_does_not_run_them_too()
    {
        KeyGesture key = new(Key.T, KeyModifiers.Meta);
        MenuItem tags = new() { Header = "Tags", InputGesture = key };
        Menu menu = new() { Items = { new MenuItem { Header = "_View", Items = { tags } } } };
        NativeMenu view = Submenu(SystemMenuBar.Mirror(menu), "View");
        Item(view, "Tags").Gesture.Should().BeNull();

        SystemMenuBar.Open(view, showsKeys: true);
        Item(view, "Tags").Gesture.Should().Be(key);

        SystemMenuBar.Close(view);
        Item(view, "Tags").Gesture.Should().BeNull();
    }

    [AvaloniaTest]
    public void The_windows_menu_stays_where_the_platform_shows_no_system_menu()
    {
        MainWindow window = NewWindow();
        window.Show();
        Menu menu = window.FindControl<Menu>("MainMenu")!;

        SystemMenuBar.Show(window, menu);
        Dispatcher.UIThread.RunJobs();

        NativeMenu.GetMenu(window).Should().NotBeNull();
        menu.IsVisible.Should().BeTrue();
    }

    [AvaloniaTest]
    [TestCase("_Commands", "Commands")]
    [TestCase("Pull_/Fetch...", "Pull/Fetch...")]
    [TestCase("Show SHA_-1 column", "Show SHA-1 column")]
    [TestCase("a__b", "a_b")]
    [TestCase("end_", "end_")]
    public void A_text_loses_its_access_keys(string header, string expected)
        => SystemMenuBar.Text(header).Should().Be(expected);

    // The repository items' headers are controls (the text, and the branch on the right as upstream's shortcut text); the
    // copy showed their type name.
    [AvaloniaTest]
    public void A_recent_repository_is_copied_with_its_number_and_name()
    {
        MainWindow window = NewWindow();
        window.Show();
        Open(window, _repo.Path);
        MenuItem recent = window.FindControl<MenuItem>("RecentMenu")!;
        WaitUntil(() => recent.Items.OfType<MenuItem>().Any(item => item.Header is DockPanel));

        NativeMenu copy = Submenu(Submenu(SystemMenuBar.Mirror(window.FindControl<Menu>("MainMenu")!), "Start"),
            "Recent repositories");

        string first = ((NativeMenuItem)copy.Items[0]).Header!;
        first.Should().StartWith($"1: {Path.GetFileName(_repo.Path)}");
        copy.Items.OfType<NativeMenuItem>().Last().Header.Should().Be("Clear list");
    }

    [AvaloniaTest]
    public void A_header_of_controls_gives_its_texts_and_the_text_on_the_right_after_them()
    {
        TextBlock branch = new() { Text = "feature/x" };
        DockPanel.SetDock(branch, Dock.Right);

        SystemMenuBar.Text(new DockPanel { Children = { branch, new AccessText { Text = "_1: my__repo" } } })
            .Should().Be("1: my_repo (feature/x)");
        SystemMenuBar.Text(new DockPanel { Children = { new AccessText { Text = "_2: repo" } } }).Should().Be("2: repo");
        SystemMenuBar.Text(new TextBlock { Text = "a_b" }).Should().Be("a_b", "a plain text block has no access keys");
        SystemMenuBar.Text(new Image()).Should().BeEmpty();
    }

    private static NativeMenuItem Item(NativeMenu menu, string header)
        => menu.Items.OfType<NativeMenuItem>().Single(item => item.Header == header);

    private static (string Header, bool Enabled) Row(NativeMenuItemBase item)
        => item is NativeMenuItem { } native ? (native.Header ?? "", native.IsEnabled) : ("-", true);

    private static NativeMenu Submenu(NativeMenu bar, string header)
    {
        NativeMenu menu = Item(bar, header).Menu!;
        SystemMenuBar.Open(menu);
        return menu;
    }

    private static (string Header, bool Visible)[] Top(NativeMenu bar)
        => [.. bar.Items.OfType<NativeMenuItem>().Select(item => (item.Header ?? "", item.IsVisible))];

    private static (string Header, bool Visible)[] Top(Menu menu)
        => [.. menu.Items.OfType<MenuItem>().Select(item => (SystemMenuBar.Text(item.Header), item.IsVisible))];

    private static MainWindow NewWindow() =>
        new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));

    private static void Open(MainWindow window, string path)
    {
        window.OpenRepository(path);
        WaitUntil(() => !window.IsBusy);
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
