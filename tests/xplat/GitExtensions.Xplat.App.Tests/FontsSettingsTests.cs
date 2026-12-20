using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitCommands;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.App.Tests;

internal sealed class FontsSettingsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    [SetUp]
    public void Setup() => TestAppBuilder.Preferences.ResetFonts();

    [TearDown]
    public void TearDown()
    {
        // Saving the settings once more applies the defaults again for the next tests.
        TestAppBuilder.Preferences.ResetFonts();
        MainWindow window = NewWindow();
        window.Show();
        Save(window, OpenSettings(window));
        window.Close();
    }

    [AvaloniaTest]
    public void The_fonts_tab_lists_upstreams_fonts_and_stores_a_chosen_one()
    {
        TestAppBuilder.Preferences.SetFont(AppFont.Monospace, new FontSetting("No Such Font", 9, Bold: true));
        TestAppBuilder.Preferences.SetFont(AppFont.Code, new FontSetting("Courier New", 10));
        MainWindow window = NewWindow();
        window.Show();
        SettingsWindow settings = OpenSettings(window);

        settings.ViewModel.Fonts.Select(font => font.Font).Should()
            .Equal(AppFont.Code, AppFont.Application, AppFont.Commit, AppFont.Monospace);
        Font(settings, AppFont.Code).Current.ToString().Should().Be("Courier New, 10");
        FontChoice commit = Font(settings, AppFont.Commit);
        commit.Current.Family.Should().NotBeEmpty("upstream's button names the font in use");
        (commit.Current.Size, commit.Chosen).Should().Be((9, null));
        Font(settings, AppFont.Monospace).Current.Should().Be(new FontSetting("No Such Font", 9, Bold: true));

        // The font dialog, opened by the font's button.
        settings.GoToPage("AppearanceFontsSettingsPage");
        Dispatcher.UIThread.RunJobs();
        settings.UpdateLayout();
        UiClicks.Click(Find<ItemsControl>(settings, "FontsList").GetVisualDescendants().OfType<Button>().First());
        WaitUntil(() => settings.OwnedWindows.OfType<FontWindow>().Any());
        FontWindow dialog = settings.OwnedWindows.OfType<FontWindow>().Single();
        dialog.ViewModel.Family.Should().Be("Courier New", "a stored family is listed even when it is not installed");
        Find<ListBox>(dialog, "StyleList").SelectedIndex = 1;
        Find<ListBox>(dialog, "SizeList").SelectedItem = "12";
        Find<TextBox>(dialog, "SizeBox").Text.Should().Be("12");
        Find<TextBlock>(dialog, "Sample").FontStyle.Should().Be(FontStyle.Italic);
        UiClicks.Click(Find<Button>(dialog, "OkButton"));
        WaitUntil(() => Font(settings, AppFont.Code).Current.Size == 12);
        Save(window, settings);

        TestAppBuilder.Preferences.GetFont(AppFont.Code).Should().Be(new FontSetting("Courier New", 12, Italic: true));
        TestAppBuilder.Preferences.GetFont(AppFont.Commit).Should().BeNull();
        TestAppBuilder.Preferences.GetFont(AppFont.Monospace).Should()
            .Be(new FontSetting("No Such Font", 9, Bold: true), "an untouched font is kept as stored");
    }

    [AvaloniaTest]
    public void Saved_fonts_apply_to_the_views_at_once_and_none_stored_brings_the_apps_own_back()
    {
        MainWindow window = NewWindow();
        window.Show();

        InfoTextBlock message = Find<InfoTextBlock>(window, "DetailMessage");

        TestAppBuilder.Preferences.SetFont(AppFont.Commit, new FontSetting("Arial", 15));
        TestAppBuilder.Preferences.SetFont(AppFont.Monospace, new FontSetting("Courier New", 6, Bold: true, Italic: true));
        TestAppBuilder.Preferences.SetFont(AppFont.Application, new FontSetting("Arial", 12));
        Save(window, OpenSettings(window));

        (message.FontFamily.Name, message.FontSize).Should().Be(("Arial", 20));
        ((FontFamily)window.FindResource("MonospaceFontFamily")!).Name.Should().StartWith("Courier New");
        window.FindResource("MonospaceFontSize").Should().Be(8.0);
        (window.FindResource("MonospaceFontWeight"), window.FindResource("MonospaceFontStyle")).Should()
            .Be((FontWeight.Bold, FontStyle.Italic));
        message.FontWeight.Should().Be(FontWeight.Normal);
        Application.Current!.Resources["ControlContentThemeFontSize"].Should().Be(16.0);
        InfoTextBlock author = Find<InfoTextBlock>(window, "DetailRevisionInfo");
        (author.FontFamily.Name, author.FontSize).Should().Be(("Arial", 16), "the window takes Fluent's font resources");

        TestAppBuilder.Preferences.SetFont(AppFont.Commit, null);
        Save(window, OpenSettings(window));

        TestAppBuilder.Preferences.GetFont(AppFont.Commit).Should().BeNull("the page stores only a font that was chosen");
        (message.FontFamily.Name, message.FontSize).Should().Be(("Arial", 16), "the commit font follows the application's");
    }

    private static SettingsWindow OpenSettings(MainWindow window)
    {
        Click(window, "SettingsMenuItem");
        WaitUntil(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        SettingsWindow settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        WaitUntil(() => settings.IsGitConfigLoaded);
        return settings;
    }

    private static FontChoice Font(SettingsWindow settings, AppFont font)
        => settings.ViewModel.Fonts.Single(choice => choice.Font == font);

    private static void Save(MainWindow window, SettingsWindow settings)
    {
        Click(settings, "SaveButton");
        WaitUntil(() => !window.OwnedWindows.OfType<SettingsWindow>().Any());
        Dispatcher.UIThread.RunJobs();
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
