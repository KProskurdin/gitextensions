using System.Diagnostics;
using System.Text;
using System.Xml.Linq;
using AwesomeAssertions;
using GitCommands.Logging;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;
using GitUI;
using Microsoft.VisualStudio.Threading;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

// The process window's commands in upstream's terminal programs.
[NonParallelizable]
internal sealed class CommandTerminalTests
{
    private const string RepositoryPath = "/work/repo";
    private const string CommandLine = "\"git\" commit -m \"[x] ^\"";
    private const string ExitQuestion = "\n\nPress Enter or Esc to exit...";

    private static readonly ConEmuEmulator _conEmu = new("ConEmu.exe");
    private static readonly MinttyEmulator _mintty = new("mintty.exe", "bash.exe", ["monokai-dimmed"]);

    // The command log asks whether a command was started on the UI thread.
    [SetUp]
    public void SetUp() => ThreadHelper.JoinableTaskContext = new JoinableTaskContext();

    [TearDown]
    public void TearDown()
    {
        ThreadHelper.JoinableTaskContext.Dispose();
        ThreadHelper.JoinableTaskContext = null!;
    }

    [Test]
    public void From_should_choose_as_upstreams_registry()
    {
        InMemoryAppPreferences preferences = new() { ConsoleEmulatorName = "Mintty" };

        CommandTerminalStyle.From(preferences, [_conEmu, _mintty])!.Emulator.Should().Be(_mintty);
        CommandTerminalStyle.From(preferences, [_conEmu])!.Emulator.Should().Be(_conEmu);
        CommandTerminalStyle.From(preferences, []).Should().BeNull();

        preferences.ConsoleEmulatorName = "ConEmu";
        CommandTerminalStyle.From(preferences, [_mintty]).Should().BeNull("only ConEmu stands in for the chosen one");

        preferences.UseConsoleEmulatorForCommands = false;
        CommandTerminalStyle.From(preferences, [_conEmu]).Should().BeNull();
    }

    [Test]
    public void CommandArguments_should_log_the_output_and_keep_the_window()
        => ConEmuStart.CommandArguments(0xAB12, "Config.Xml", "Log", "repo", "<Tomorrow>", CommandLine).Should().Be(
            "-InsideWnd 0xAB12 -NoKeyHooks -LoadCfgFile \"Config.Xml\" -Dir \"repo\" -run -cur_console:c -cur_console:L:\"Log\" " +
            $"-new_console:P:\"<Tomorrow>\" {CommandLine}");

    [Test]
    public void Configuration_should_write_the_command_line_first()
    {
        XDocument document = ConEmuStart.Configuration("Consolas", 12, gitFolder: null, CommandLine + "\t\x1B");

        document.Descendants("value").Single(value => (string?)value.Attribute("name") == "EnvironmentSet").Elements("line")
            .Select(line => (string?)line.Attribute("data")).Should()
            .Equal("chcp utf-8", "echo \"\"\"git\"\" commit -m \"\"[x] ^^\"\"^T^E\"");
    }

    [Test]
    public void Macros_should_quote_their_text()
    {
        ConEmuStart.BreakMacro.Should().Be("Break 0");
        ConEmuStart.InputMacro("se\"cret\n").Should().Be("Paste 2 @\"se\"\"cret\n\"");
        ConEmuStart.OutputMacro("Done").Should().Be("Write Done");
    }

    [TestCase("", null, null)]
    [TestCase("no xml", null, null)]
    [TestCase("<Root State=\"NotStarted\" Name=\"git.exe\" />", null, null)]
    [TestCase("<Root State=\"Running\" Name=\"git.exe\" PID=\"42\" ExitCode=\"259\" />", 42, null)]
    [TestCase("<Root\n\tState=\"Exited\"\n\tPID=\"42\"\n\tExitCode=\"128\"\n/>\n", null, 128)]
    [TestCase("<Root State=\"Exited\" PID=\"42\" ExitCode=\"3221225786\" />", null, -1073741510)]
    public void Parse_should_read_the_commands_state(string answer, int? processId, int? exitCode)
        => ConEmuRoot.Parse(answer).Should().Be(processId is null && exitCode is null ? null : new ConEmuRoot(processId, exitCode));

    [Test]
    public void ConEmus_own_lines_should_be_left_out_however_the_log_arrives([Values(1, 7, 1000)] int pieceLength,
        [Values("one\r\ntwo\n", "no line end", "", "\n\nPress")] string written, [Values] bool hasQuestion)
    {
        StringBuilder output = new();
        ConEmuCommandOutput log = new(CommandLine, text => output.Append(text));

        foreach (char[] piece in $"{CommandLine}\r\n{written}{(hasQuestion ? ExitQuestion : "")}".Chunk(pieceLength))
        {
            log.Write(new string(piece));
        }

        log.Complete();

        output.ToString().Should().Be(written);
    }

    [Test]
    public void A_log_without_the_command_line_should_be_kept()
    {
        List<string> output = [];
        ConEmuCommandOutput log = new(CommandLine, output.Add);

        log.Write("short");
        log.Complete();

        output.Should().Equal("short");
    }

    [Test]
    public void Mintty_should_run_upstreams_script_and_write_its_output()
    {
        TerminalCommand command = new(CommandLine, RepositoryPath, new Dictionary<string, string> { ["GIT_EDITOR"] = "e" }, NewLog());

        ProcessStartInfo info = MinttyCommand.StartInfo(_mintty, "monokai-dimmed", new FontSetting("Consolas", 10), command);

        info.Arguments.Should().StartWith(
                "-o \"ThemeFile=monokai-dimmed\" -o \"Font=Consolas\" -o \"FontHeight=10\" --nodaemon --window hide --log - \"bash.exe\" -c \"")
            .And.Contain("GITEX_SCRIPT");
        (info.FileName, info.WorkingDirectory, info.RedirectStandardOutput).Should().Be(("mintty.exe", RepositoryPath, true));
        info.Environment["GIT_EDITOR"].Should().Be("e");
        Encoding.UTF8.GetString(Convert.FromBase64String(info.Environment["GITEX_SCRIPT"]!)).Should().Contain("'git' 'commit' '-m' '[x] ^'");
    }

    [Test]
    public async Task RunAsync_should_run_in_the_terminal_and_read_its_output_without_control_codes()
    {
        FakeTerminal terminal = new() { Written = "\x1B[31mred\x1B[m\r\nReceiving: 10%\rReceiving: 99%\r\x1B[Kdone\n", ExitCode = 0 };
        TerminalOutput output = new(terminal);

        await GitOutputRunner.RunAsync(RepositoryPath, "push", output, CancellationToken.None,
            new Dictionary<string, string> { ["NAME"] = "value" }, program: "tool");

        terminal.Command!.CommandLine.Should().Be("\"tool\" push");
        terminal.Command.Folder.Should().Be(RepositoryPath);
        terminal.Command.Environment!["NAME"].Should().Be("value");
        output.Lines.Should().Equal(
            new GitOutputLine("\"tool\" push", IsProgress: false, IsCommand: true),
            new GitOutputLine("red", IsProgress: false),
            new GitOutputLine("Receiving: 10%", IsProgress: true),
            new GitOutputLine("Receiving: 99%", IsProgress: true),
            new GitOutputLine("done", IsProgress: false));
    }

    [Test]
    public async Task RunAsync_should_fail_with_the_terminals_last_lines()
    {
        TerminalOutput output = new(new FakeTerminal { Written = "fatal: no\n", ExitCode = 128 });

        Func<Task> run = () => GitOutputRunner.RunAsync(RepositoryPath, "push", output, CancellationToken.None, program: "tool");

        GitOperationException failure = (await run.Should().ThrowAsync<GitOperationException>()).Which;
        (failure.Message, failure.ExitCode, failure.IsInTerminal).Should().Be(("fatal: no", 128, true));
    }

    [Test]
    public async Task RunAsync_should_type_the_input_into_the_terminal_and_stop_when_cancelled()
    {
        using CancellationTokenSource cancellation = new();
        FakeTerminal terminal = new() { ExitCode = -1 };
        TerminalOutput output = new(terminal);
        terminal.Running = () =>
        {
            output.Input!.Write("secret\n");
            output.Input.Flush();
            cancellation.Cancel();
        };

        Func<Task> run = () => GitOutputRunner.RunAsync(RepositoryPath, "push", output, cancellation.Token, program: "tool");

        await run.Should().ThrowAsync<OperationCanceledException>();
        terminal.Typed.Should().Equal("secret\n");
        output.Input.Should().BeNull();
    }

    [Test]
    public async Task The_window_should_show_the_terminal_while_it_tells_what_happened()
    {
        FakeGitOperations git = new();
        RepositoryOperationsViewModel actions = new(git);
        FakeTerminal terminal = new() { IsOpen = true };
        FakeDialogHost host = new();
        ProcessViewModel viewModel = new(host, actions, new InMemoryAppPreferences { CloseProcessDialog = false }, terminal);
        viewModel.ShowsTerminal.Should().BeFalse("nothing has run");
        int started = 0;
        Task<bool> fetch = StartFetch(runsCommand: false);
        ((ICommandTerminalTarget)git.OutputAt(0)!).Terminal.Should().BeSameAs(terminal);
        viewModel.ShowsTerminal.Should().BeTrue();
        git.Complete(0);
        await fetch;
        viewModel.ShowsTerminal.Should().BeFalse("no command ran in it");

        fetch = StartFetch();
        git.Fail(1, new GitOperationException("fatal") { IsInTerminal = true });
        await fetch;
        viewModel.ShowsTerminal.Should().BeTrue();

        fetch = StartFetch();
        git.Fail(2, new GitOperationException("no git"));
        await fetch;
        viewModel.ShowsTerminal.Should().BeFalse("the terminal does not tell why");

        fetch = StartFetch();
        terminal.End();
        host.IsClosed.Should().BeFalse("the command runs");
        git.Complete(3);
        await fetch;
        viewModel.ShowsTerminal.Should().BeFalse("it has ended");
        terminal.End();
        host.IsClosed.Should().BeTrue("Enter or Esc ended the terminal");

        viewModel.Detach();
        actions.Terminal.Should().BeNull();

        Task<bool> StartFetch(bool runsCommand = true)
        {
            Task<bool> run = actions.FetchAsync(RepositoryPath, "origin", prune: false);
            IProgress<GitOutputLine> output = git.OutputAt(started++)!;
            if (runsCommand)
            {
                output.Report(new GitOutputLine("git fetch", IsProgress: false, IsCommand: true));
            }

            return run;
        }
    }

    [Test]
    public async Task Abort_should_remove_the_index_lock()
    {
        FakeGitOperations git = new();
        List<string> unlocked = [];
        RepositoryOperationsViewModel actions = new(git) { UnlockIndex = unlocked.Add };
        Task<bool> fetch = actions.FetchAsync(RepositoryPath, "origin", prune: false);

        actions.Cancel();
        git.Fail(0, new OperationCanceledException());

        (await fetch).Should().BeFalse();
        actions.RemoteState.Should().Be(RemoteOperationState.Cancelled);
        unlocked.Should().Equal(RepositoryPath);
    }

    private static ProcessOperation NewLog() => CommandLog.LogProcessStart("git", "", RepositoryPath);

    private sealed class TerminalOutput(ICommandTerminal terminal) : IProgress<GitOutputLine>, ICommandTerminalTarget, IGitInputTarget
    {
        public List<GitOutputLine> Lines { get; } = [];

        public TextWriter? Input { get; private set; }

        public ICommandTerminal? Terminal => terminal;

        public void Attach(TextWriter? input) => Input = input;

        public void Report(GitOutputLine value) => Lines.Add(value);
    }

    private sealed class FakeTerminal : ICommandTerminal
    {
        public event EventHandler? Closed;

        public bool IsOpen { get; set; }

        public string Written { get; init; } = "";

        public int ExitCode { get; init; }

        public Action? Running { get; set; }

        public TerminalCommand? Command { get; private set; }

        public List<string> Typed { get; } = [];

        public Task<int> RunAsync(TerminalCommand command, Action<string> output, CancellationToken cancellationToken)
        {
            Command = command;
            output(Written);
            Running?.Invoke();
            return Task.FromResult(ExitCode);
        }

        public void SendInput(string text) => Typed.Add(text);

        public void End()
        {
            IsOpen = false;
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }
}
