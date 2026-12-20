using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia.Threading;
using GitExtensions.Xplat.Core.ConsoleEmulation;

namespace GitExtensions.Xplat.App;

// The terminal of the process window (upstream's ConEmuConsoleCommandRunner and MinttyCommandRunner): one after the other,
// each command in a terminal of its own.
public sealed partial class ConsoleHost : ICommandTerminal
{
    private const string LogFolder = "Log";

    // Upstream writes this below a command that has ended.
    private const string DoneText = "Done";

    // What ConEmu starts for its console, which outlives it when it is ended before its question is answered.
    private static readonly string[] _conEmuConsoles = ["ConEmuC64", "ConEmuC"];

    private readonly TaskCompletionSource _windowCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc/>
    public event EventHandler? Closed;

    /// <summary>
    ///  The terminal program for commands and its looks.
    /// </summary>
    public CommandTerminalStyle? CommandStyle { get; init; }

    /// <inheritdoc/>
    public bool IsOpen => IsRunning;

    /// <inheritdoc/>
    public Task<int> RunAsync(TerminalCommand command, Action<string> output, CancellationToken cancellationToken)
        => OperatingSystem.IsWindows() && CommandStyle is { } style
            ? RunInWindowAsync(style, command, output, cancellationToken)
            : throw new PlatformNotSupportedException();

    /// <inheritdoc/>
    public void SendInput(string text)
    {
        if (!OperatingSystem.IsWindows() || !IsRunning)
        {
            return;
        }

        if (_macros is { } macros)
        {
            _ = RunMacrosAsync(macros, [ConEmuStart.InputMacro(text)]);
        }
        else if (_mintty != 0)
        {
            ConsoleWindows.Type(_mintty, text);
        }
    }

    // The window opens as the command is started; the terminal needs its size.
    [SupportedOSPlatform("windows")]
    private async Task<int> RunInWindowAsync(CommandTerminalStyle style, TerminalCommand command, Action<string> output,
        CancellationToken cancellationToken)
    {
        await _windowCreated.Task.WaitAsync(cancellationToken);
        return await Dispatcher.UIThread.InvokeAsync(() => StartCommandAsync(style, command, output, cancellationToken),
            DispatcherPriority.Background);
    }

    [SupportedOSPlatform("windows")]
    private async Task<int> StartCommandAsync(CommandTerminalStyle style, TerminalCommand command, Action<string> output,
        CancellationToken cancellationToken)
    {
        if (_window is not { } window || _isDisposed)
        {
            throw new OperationCanceledException();
        }

        EndTerminal();
        Process process;
        Task<int> run;
        if (style.Emulator is ConEmuEmulator conEmu)
        {
            string folder = CreateConfiguration(style.Font, gitFolder: null, command.CommandLine);
            string logFolder = Directory.CreateDirectory(Path.Combine(folder, LogFolder)).FullName;
            process = StartConEmu(conEmu, folder, ConEmuStart.CommandArguments(window.Handle, Path.Combine(folder, ConfigurationFile),
                logFolder, command.Folder, conEmu.Theme(style.Theme, ThemeBrushes.Current.IsDark), command.CommandLine),
                command.Environment);
            _endsWithTerminal = _conEmuConsoles;
            ConEmuMacros macros = _macros!;
            run = Task.Run(async () =>
            {
                int exitCode = await new ConEmuCommand(process, macros, logFolder, new ConEmuCommandOutput(command.CommandLine, output))
                    .WaitAsync(cancellationToken);
                _ = macros.RunAsync(ConEmuStart.OutputMacro(DoneText));
                return exitCode;
            }, CancellationToken.None);
        }
        else if (style.Emulator is MinttyEmulator mintty)
        {
            process = StartMintty(MinttyCommand.StartInfo(mintty, mintty.Theme(style.Theme), style.Font, command));
            command.Log.SetProcessId(process.Id);
            _ = TakeMinttyInAsync(process, window.Handle);
            run = Task.Run(() => MinttyCommand.WaitAsync(process, output, cancellationToken), CancellationToken.None);
        }
        else
        {
            throw new NotSupportedException(style.Emulator.Name);
        }

        _process = process;
        process.Exited += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (_process == process)
            {
                Closed?.Invoke(this, EventArgs.Empty);
            }
        });

        int exitCode = await run;
        if (cancellationToken.IsCancellationRequested && _process == process)
        {
            // Abort ends what the command started too: a shell's programs do not end with it.
            _endsWithTerminal = null;
            EndTerminal();
        }

        return exitCode;
    }
}
