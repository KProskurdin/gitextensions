using GitCommands;
using GitExtensions.Extensibility;
using GitExtensions.Xplat.Core.Platform;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  A shell the Console tab runs: the parts of upstream's <c>IShellDescriptor</c> the tab needs.
/// </summary>
/// <param name="Name">Upstream's name, which <c>ConEmuTerminal</c> stores.</param>
/// <param name="IsInstalled">Upstream's <c>HasExecutable</c>.</param>
/// <param name="CommandLine">Upstream's <c>ExecutableCommandLine</c>, or null when it cannot run in a console.</param>
public sealed record ConsoleShell(string Name, bool IsInstalled, string? CommandLine)
{
    /// <summary>
    ///  Upstream's <c>BashShell.ShellName</c>, the default shell.
    /// </summary>
    public const string Bash = "bash";

    /// <summary>
    ///  Upstream's <c>ConEmuConstants.DefaultConsoleCommandLine</c>: what runs when the shell is not installed.
    /// </summary>
    public const string DefaultCommandLine = "{cmd}";

    private const string Cmd = "cmd";

    // Upstream's BashShell: git-bash.exe is found but cannot run in a console, so bash or sh runs.
    private const string GitBashExecutable = "git-bash.exe";
    private static readonly string[] _consoleBashExecutables = ["bash.exe", "sh.exe"];

    /// <summary>
    ///  The name of the shell's process (sh where there is no bash).
    /// </summary>
    public string ProcessName => CommandLine?.Split('"') is [_, var executable, ..]
        ? Path.GetFileNameWithoutExtension(executable.Split('\\', '/')[^1])
        : Cmd;

    /// <summary>
    ///  Upstream's <c>ShellProvider.GetShells</c>: all shells, installed or not, in upstream's order.
    /// </summary>
    public static IReadOnlyList<ConsoleShell> All(TerminalChoices.ShellFinder find)
    {
        string? bash = null;
        foreach (string executable in _consoleBashExecutables)
        {
            if (find(executable, out bash))
            {
                break;
            }
        }

        return
        [
            new ConsoleShell(Bash, bash is not null || find(GitBashExecutable, out _), bash is null ? null : $"{bash.Quote()} --login -i"),
            Of(Cmd, "cmd.exe"),
            Of("pwsh", "pwsh.exe"),
            Of("powershell", "powershell.exe"),
        ];

        ConsoleShell Of(string name, string executable)
            => find(executable, out string? path)
                ? new ConsoleShell(name, true, path.Quote())
                : new ConsoleShell(name, false, null);
    }

    /// <summary>
    ///  Upstream's <c>ShellProvider.GetShell</c>: the shell of that name, else bash.
    /// </summary>
    public static ConsoleShell Named(IReadOnlyList<ConsoleShell> shells, string? name)
        => shells.FirstOrDefault(shell => shell.Name == name) ?? shells[0];

    /// <summary>
    ///  Upstream's <c>GetChangeDirCommand</c>: the command that changes to a folder, or an empty text.
    /// </summary>
    public string ChangeFolderCommand(string path)
        => Name switch
        {
            Bash => PosixFolder(path) is { } folder ? $"cd {folder.QuoteNE()}" : "",
            Cmd => $"cd /D {path.QuoteNE()}",
            _ => $"cd {path.QuoteNE()}",
        };

    private static string? PosixFolder(string path)
    {
        try
        {
            DirectoryInfo folder = new(path);
            return folder.Exists ? folder.FullName.ToMountPath("/") : null;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }
}
