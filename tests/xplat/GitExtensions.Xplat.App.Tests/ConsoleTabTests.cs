using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.LogicalTree;
using GitCommands;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

// Upstream's Console tab. The headless platform has no native windows, so no terminal starts here; what it would start is
// covered by the view model's tests.
internal sealed class ConsoleTabTests
{
    [TearDown]
    public void TearDown()
    {
        AppServices.ConsoleEmulators = [];
        TestAppBuilder.Preferences.ShowConsoleTab = true;
    }

    [AvaloniaTest]
    public void The_console_tab_shows_after_the_gpg_tab_when_there_is_a_terminal_program_and_the_setting_is_on()
    {
        Tab(NewWindow()).IsVisible.Should().BeFalse("there is no terminal program");

        AppServices.ConsoleEmulators = [new ConEmuEmulator("ConEmu.exe")];
        MainWindow window = NewWindow();
        TabItem tab = Tab(window);
        tab.IsVisible.Should().BeTrue();
        TabControl tabs = window.FindControl<TabControl>("DetailTabs")!;
        tabs.Items.OfType<TabItem>().TakeWhile(item => item != tab).Last().Name.Should().Be("GpgInfoTab");

        TestAppBuilder.Preferences.ShowConsoleTab = false;
        Tab(NewWindow()).IsVisible.Should().BeFalse("the setting is off");
    }

    private static MainWindow NewWindow() => new(new GitDiscoveryResult(GitDiscoveryStatus.Found, "git", Version: null));

    private static TabItem Tab(MainWindow window) =>
        window.GetLogicalDescendants().OfType<TabItem>().Single(item => item.Name == "ConsoleTab");
}
