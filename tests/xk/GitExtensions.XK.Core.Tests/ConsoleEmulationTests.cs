using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using AwesomeAssertions;
using GitExtensions.XK.Core.ConsoleEmulation;
using GitExtensions.XK.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.XK.Core.Tests;

// Upstream's shells and terminal programs of the Console tab, and how it starts them.
internal sealed class ConsoleEmulationTests
{
    private const string BashPath = @"C:\Git\bin\bash.exe";

    [Test]
    public void All_should_list_upstreams_shells_with_the_command_line_of_those_installed()
    {
        IReadOnlyList<ConsoleShell> shells = ConsoleShell.All(Finds("bash.exe", "git-bash.exe", "cmd.exe"));

        shells.Select(shell => (shell.Name, shell.IsInstalled, shell.CommandLine)).Should().Equal(
            ("bash", true, "\"C:\\bash.exe\" --login -i"),
            ("cmd", true, "\"C:\\cmd.exe\""),
            ("pwsh", false, null),
            ("powershell", false, null));
    }

    [Test]
    public void All_should_run_sh_without_bash_and_nothing_with_git_bash_alone()
    {
        ConsoleShell.All(Finds("sh.exe"))[0].CommandLine.Should().Be("\"C:\\sh.exe\" --login -i");

        ConsoleShell gitBash = ConsoleShell.All(Finds("git-bash.exe"))[0];
        (gitBash.IsInstalled, gitBash.CommandLine).Should().Be((true, null));
    }

    [Test]
    public void ProcessName_should_be_the_executables_or_cmd_for_a_shell_that_cannot_run()
    {
        ConsoleShell.All(Finds("bash.exe", "pwsh.exe")).Select(shell => shell.ProcessName).Should()
            .Equal("bash", "cmd", "pwsh", "cmd");
        ConsoleShell.All(Finds("sh.exe"))[0].ProcessName.Should().Be("sh");
    }

    [Test]
    public void Named_should_fall_back_to_bash()
    {
        IReadOnlyList<ConsoleShell> shells = ConsoleShell.All(Finds());

        ConsoleShell.Named(shells, "pwsh").Name.Should().Be("pwsh");
        ConsoleShell.Named(shells, "fish").Name.Should().Be("bash");
        ConsoleShell.Named(shells, null).Name.Should().Be("bash");
    }

    [Test]
    public void ChangeFolderMacros_should_clear_the_line_and_run_the_shells_command()
    {
        ConEmuStart.ChangeFolderMacros(new ConsoleShell("cmd", true, "cmd"), @"C:\my repo").Should()
            .Equal("Paste 2 @\"\u001Bcd /D \"\"C:\\my repo\"\"\"", "Keys Enter");
        ConEmuStart.ChangeFolderMacros(new ConsoleShell("pwsh", true, "pwsh"), @"C:\repo").Should()
            .Equal("Paste 2 @\"\u001Bcd \"\"C:\\repo\"\"\"", "Keys Enter");
        ConEmuStart.MacroArguments(42, "Keys Enter").Should().Be("-GuiMacro:42 Keys Enter");
    }

    [Test]
    [Platform(Include = "Win")]
    public void ChangeFolderMacros_should_use_bashs_paths()
    {
        ConsoleShell bash = new("bash", true, "bash");
        string folder = Path.TrimEndingDirectorySeparator(Path.GetTempPath());

        IReadOnlyList<string> macros = ConEmuStart.ChangeFolderMacros(bash, folder);

        macros.Should().HaveCount(3);
        macros[0].Should().Be("Keys @\"^A\" @\"^K\"");
        macros[1].Should().StartWith($"Paste 2 @\"cd \"\"/{char.ToLowerInvariant(folder[0])}/").And.NotContain("\\");
        macros[2].Should().Be("Keys Enter");
        MinttyStart.ChangeFolderInput(@"C:\my repo").Should().Be("\u0001\u000Bcd \"/c/my repo\"\n");
    }

    [Test]
    public void ChangeFolderMacros_should_do_nothing_for_a_folder_bash_cannot_go_to()
        => ConEmuStart.ChangeFolderMacros(new ConsoleShell("bash", true, "bash"), Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()))
            .Should().BeEmpty();

    [Test]
    public void Arguments_should_be_upstreams_command_line()
    {
        string arguments = ConEmuStart.Arguments(0xAB12, @"C:\temp\Config.Xml", @"C:\my repo\", "<Tomorrow>", "\"C:\\bash.exe\" --login -i");

        arguments.Should().Be(
            "-InsideWnd 0xAB12 -NoKeyHooks -LoadCfgFile \"C:\\temp\\Config.Xml\" -Dir \"C:\\my repo" +
            (OperatingSystem.IsWindows() ? "" : @"\\") +
            "\" -run -cur_console:n -new_console:P:\"<Tomorrow>\" \"C:\\bash.exe\" --login -i");
    }

    [Test]
    public void Configuration_should_be_upstreams_with_the_font_and_gits_folder()
    {
        XDocument document = ConEmuStart.Configuration("Cascadia Mono", 11.5f, @"C:\Git\cmd");

        Value("FontName").Should().Be("Cascadia Mono");
        Value("FontSize").Should().Be("0000000C");
        Value("StatusBar.Show").Should().Be("0");
        Value("SingleInstance").Should().Be("00");
        Setting("EnvironmentSet").Elements("line").Select(line => (string?)line.Attribute("data")).Should()
            .Equal("chcp utf-8", @"set PATH=C:\Git\cmd;%PATH%");

        XElement Setting(string name) => document.Descendants("value").Single(value => (string?)value.Attribute("name") == name);

        string? Value(string name) => (string?)Setting(name).Attribute("data");
    }

    [Test]
    public void Theme_should_be_the_stored_one_the_emulator_has_or_its_default()
    {
        ConEmuEmulator conEmu = new("ConEmu.exe");
        conEmu.Theme("<monokai>", isDark: true).Should().Be("<monokai>");
        conEmu.Theme("Default", isDark: false).Should().Be("<Tomorrow>");
        conEmu.Theme("Default", isDark: true).Should().Be("<Tomorrow Night>");

        new MinttyEmulator("mintty.exe", BashPath, ["dracula", "monokai-dimmed"]).Theme("<monokai>").Should().Be("monokai-dimmed");
        new MinttyEmulator("mintty.exe", BashPath, ["dracula"]).Theme("Default").Should().BeNull();
    }

    [Test]
    public void Mintty_arguments_should_name_the_theme_and_font_only_when_there_are_any()
    {
        MinttyEmulator mintty = new("mintty.exe", BashPath, []);

        MinttyStart.Arguments(mintty, null, null).Should().Be($"--nodaemon --window hide \"{BashPath}\" --login -i");
        MinttyStart.Arguments(mintty, "dracula", new FontSetting("Consolas", 10.5f)).Should().Be(
            $"-o \"ThemeFile=dracula\" -o \"Font=Consolas\" -o \"FontHeight=11\" --nodaemon --window hide \"{BashPath}\" --login -i");
    }

    [Test]
    public void Available_should_be_empty_off_x64_Windows_and_leave_out_what_is_not_there()
    {
        ConsoleEmulator.Available(isWindows: false, Architecture.X64, "app", Finds(@"usr\bin\mintty.exe", "bash.exe")).Should().BeEmpty();
        ConsoleEmulator.Available(isWindows: true, Architecture.Arm64, "app", Finds(@"usr\bin\mintty.exe", "bash.exe")).Should().BeEmpty();
        ConsoleEmulator.Available(isWindows: true, Architecture.X64, "app", Finds("bash.exe")).Should().BeEmpty();

        IReadOnlyList<ConsoleEmulator> available =
            ConsoleEmulator.Available(isWindows: true, Architecture.X64, "app", Finds(@"usr\bin\mintty.exe", "bash.exe"));
        available.Should().ContainSingle().Which.Name.Should().Be("mintty");
        ConsoleEmulator.Chosen(available, "ConEmu").Should().BeSameAs(available[0]);
    }

    private static Platform.TerminalChoices.ShellFinder Finds(params string[] executables)
    {
        return Find;

        bool Find(string executable, [NotNullWhen(true)] out string? path)
        {
            path = executables.Contains(executable) ? $@"C:\{executable}" : null;
            return path is not null;
        }
    }
}
