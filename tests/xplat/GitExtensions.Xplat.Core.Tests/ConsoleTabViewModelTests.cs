using AwesomeAssertions;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class ConsoleTabViewModelTests
{
    private static readonly ConsoleShell[] _shells = [new("bash", true, "bash"), new("pwsh", true, "pwsh")];

    private readonly List<ConsoleEmulator> _emulators = [];
    private readonly FakeTerminal _terminal = new();
    private InMemoryAppPreferences _preferences = null!;

    [SetUp]
    public void SetUp()
    {
        _emulators.Clear();
        _emulators.AddRange([new ConEmuEmulator("ConEmu.exe"), new MinttyEmulator("mintty.exe", "bash.exe", ["dracula"])]);
        _preferences = new InMemoryAppPreferences();
        _terminal.IsRunning = false;
        _terminal.Calls.Clear();
        _terminal.Started = null;
    }

    [Test]
    public void IsShown_should_follow_the_setting_and_need_a_terminal_program()
    {
        ConsoleTabViewModel viewModel = New();
        viewModel.IsShown.Should().BeTrue();

        _preferences.ShowConsoleTab = false;
        viewModel.Refresh();
        viewModel.IsShown.Should().BeFalse();

        _preferences.ShowConsoleTab = true;
        _emulators.Clear();
        New().IsShown.Should().BeFalse();
    }

    [Test]
    public void Open_should_start_what_the_settings_say_and_then_only_focus_it()
    {
        _preferences.ConsoleEmulatorName = "mintty";
        _preferences.ConsoleTheme = "dracula";
        _preferences.ConsoleShellName = "pwsh";
        _preferences.SetFont(AppFont.Console, new FontSetting("Consolas", 11));
        _preferences.GitCommand = Path.Combine("git folder", "git.exe");
        ConsoleTabViewModel viewModel = New();

        viewModel.Open(_terminal, "repo");
        viewModel.Open(_terminal, "repo");

        _terminal.Calls.Should().Equal("start", "focus");
        _terminal.Started.Should().Be(new ConsoleStart(_emulators[1], _shells[1], "repo", "dracula", new FontSetting("Consolas", 11), "git folder"));
    }

    [Test]
    public void Open_should_start_again_after_the_shell_ended()
    {
        ConsoleTabViewModel viewModel = New();
        viewModel.Open(_terminal, "repo");
        _terminal.IsRunning = false;

        viewModel.Open(_terminal, "other");

        _terminal.Calls.Should().Equal("start", "start");
        _terminal.Started!.Folder.Should().Be("other");
        _terminal.Started.Emulator.Should().BeOfType<ConEmuEmulator>();
    }

    [Test]
    public void ChangeFolder_should_reach_only_a_running_terminal()
    {
        ConsoleTabViewModel.ChangeFolder(_terminal, "other");
        _terminal.Calls.Should().BeEmpty();

        _terminal.IsRunning = true;
        ConsoleTabViewModel.ChangeFolder(_terminal, "other");
        _terminal.Calls.Should().Equal("folder other");
    }

    private ConsoleTabViewModel New() => new(_preferences, () => _emulators, () => _shells);

    private sealed class FakeTerminal : IConsoleTerminal
    {
        public List<string> Calls { get; } = [];

        public ConsoleStart? Started { get; set; }

        public bool IsRunning { get; set; }

        public void Start(ConsoleStart start)
        {
            Calls.Add("start");
            Started = start;
            IsRunning = true;
        }

        public void ChangeFolder(string folder) => Calls.Add($"folder {folder}");

        public void FocusTerminal() => Calls.Add("focus");
    }
}
