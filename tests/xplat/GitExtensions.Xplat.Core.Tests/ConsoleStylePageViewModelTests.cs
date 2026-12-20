using AwesomeAssertions;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class ConsoleStylePageViewModelTests
{
    private static readonly ConsoleEmulator[] _emulators =
        [new ConEmuEmulator("ConEmu.exe"), new MinttyEmulator("mintty.exe", "bash.exe", ["dracula"])];

    private InMemoryAppPreferences _preferences = null!;
    private FontSetting? _offered;
    private FontSetting? _chosen;

    [SetUp]
    public void SetUp()
    {
        _preferences = new InMemoryAppPreferences();
        _offered = _chosen = null;
    }

    [Test]
    public void Load_should_show_the_stored_values()
    {
        _preferences.ConsoleEmulatorName = "MINTTY";
        _preferences.ConsoleTheme = "Dracula";

        ConsoleStylePageViewModel viewModel = New();

        viewModel.SelectedEmulator!.DisplayName.Should().Be("Mintty");
        viewModel.Themes.Should().Equal("Default", "dracula");
        viewModel.SelectedTheme.Should().Be("dracula");
        (viewModel.FontText, viewModel.HasFont).Should().Be(("Console Default", false));
    }

    [Test]
    public void SelectedEmulator_should_bring_its_themes()
    {
        _preferences.ConsoleTheme = "<Monokai>";
        ConsoleStylePageViewModel viewModel = New();
        viewModel.SelectedTheme.Should().Be("<Monokai>");

        viewModel.SelectedEmulator = _emulators[1];
        viewModel.SelectedTheme.Should().Be("Default");
        viewModel.Store(_preferences);

        (_preferences.ConsoleEmulatorName, _preferences.ConsoleTheme).Should().Be(("mintty", "Default"));
    }

    [Test]
    public async Task ChooseFont_should_offer_Consolas_12_and_ResetFont_should_take_the_font_away()
    {
        ConsoleStylePageViewModel viewModel = New();

        await viewModel.ChooseFontCommand.ExecuteAsync(null);
        _offered.Should().Be(new FontSetting("Consolas", 12));
        viewModel.Font.Should().BeNull("the dialog was cancelled");

        _chosen = new FontSetting("Courier New", 10);
        await viewModel.ChooseFontCommand.ExecuteAsync(null);
        (viewModel.FontText, viewModel.HasFont).Should().Be(("Courier New, 10", true));
        viewModel.Store(_preferences);
        _preferences.GetFont(AppFont.Console).Should().Be(_chosen);

        viewModel.ResetFontCommand.Execute(null);
        viewModel.Store(_preferences);
        _preferences.GetFont(AppFont.Console).Should().BeNull();
    }

    [Test]
    public void Store_should_keep_the_stored_values_without_a_terminal_program()
    {
        _preferences.ConsoleTheme = "<Monokai>";
        ConsoleStylePageViewModel viewModel = new([], _ => Task.FromResult<FontSetting?>(null), text => text);
        viewModel.Load(_preferences);

        viewModel.CanChooseTheme.Should().BeFalse();
        viewModel.Store(_preferences);

        (_preferences.ConsoleEmulatorName, _preferences.ConsoleTheme).Should().Be(("ConEmu", "<Monokai>"));
    }

    private ConsoleStylePageViewModel New()
    {
        ConsoleStylePageViewModel viewModel = new(_emulators, font =>
        {
            _offered = font;
            return Task.FromResult(_chosen);
        }, text => text);
        viewModel.Load(_preferences);
        return viewModel;
    }
}
