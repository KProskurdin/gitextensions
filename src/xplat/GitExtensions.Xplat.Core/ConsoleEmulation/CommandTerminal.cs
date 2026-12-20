using GitCommands.Logging;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  A terminal that runs the commands of the process window (upstream's <c>IConsoleCommandRunner</c>). Each command
///  starts a new terminal in the place of the last one, which stays to be read once its command has ended.
/// </summary>
public interface ICommandTerminal
{
    /// <summary>
    ///  The user ended the terminal, e.g. with Enter or Esc after the command (upstream's <c>ConsoleHostTerminated</c>).
    /// </summary>
    event EventHandler? Closed;

    /// <summary>
    ///  The last command's terminal is there, running or done.
    /// </summary>
    bool IsOpen { get; }

    /// <summary>
    ///  Runs <paramref name="command"/> and passes on what it writes, without the command line and the terminal's own
    ///  lines. Returns its exit code. When cancelled, the command is ended first.
    /// </summary>
    Task<int> RunAsync(TerminalCommand command, Action<string> output, CancellationToken cancellationToken);

    /// <summary>
    ///  Types <paramref name="text"/> for the running command.
    /// </summary>
    void SendInput(string text);
}

/// <summary>
///  An output whose commands run in a terminal while there is one.
/// </summary>
public interface ICommandTerminalTarget
{
    ICommandTerminal? Terminal { get; }
}

/// <summary>
///  A program to run in a terminal.
/// </summary>
/// <param name="CommandLine">The program, quoted, with its arguments.</param>
/// <param name="Folder">The folder it runs in.</param>
/// <param name="Environment">Variables added for it, or null.</param>
/// <param name="Log">Its entry in upstream's command log.</param>
public sealed record TerminalCommand(string CommandLine, string Folder, IReadOnlyDictionary<string, string>? Environment,
    ProcessOperation Log);

/// <summary>
///  The terminal program of the process window and its looks, from the settings.
/// </summary>
/// <param name="Emulator">The terminal program.</param>
/// <param name="Theme">The settings' theme.</param>
/// <param name="Font">The settings' font, or null for the emulator's own.</param>
public sealed record CommandTerminalStyle(ConsoleEmulator Emulator, string Theme, FontSetting? Font)
{
    /// <summary>
    ///  Upstream's <c>ConsoleEmulatorsRegistry.CreateCommandController</c>: the emulator the settings name, else ConEmu;
    ///  null, for plain text, without either or with "Use Console Emulator for console output in command dialogs" off.
    /// </summary>
    public static CommandTerminalStyle? From(IAppPreferences preferences, IReadOnlyList<ConsoleEmulator> available)
        => preferences.UseConsoleEmulatorForCommands
           && (ConsoleEmulator.Named(available, preferences.ConsoleEmulatorName)
               ?? available.OfType<ConEmuEmulator>().FirstOrDefault()) is { } emulator
            ? new CommandTerminalStyle(emulator, preferences.ConsoleTheme, preferences.GetFont(AppFont.Console))
            : null;
}
