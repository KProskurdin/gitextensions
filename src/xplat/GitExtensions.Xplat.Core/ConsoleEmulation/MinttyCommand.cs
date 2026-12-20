using System.ComponentModel;
using System.Diagnostics;

using GitExtensions.Xplat.Core.Settings;
using GitUI.ConsoleEmulation.Mintty;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  Runs a command in Mintty with upstream's script and output reader (<c>MinttyConsoleRuntime</c>, linked as it is), as
///  upstream's <c>MinttyControl.StartCommand</c> and <c>MinttySession</c>.
/// </summary>
public static class MinttyCommand
{
    private const int Aborted = -1;
    private static readonly TimeSpan _readTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    ///  How Mintty is started for <paramref name="command"/>; its standard output is the command's.
    /// </summary>
    public static ProcessStartInfo StartInfo(MinttyEmulator emulator, string? theme, FontSetting? font, TerminalCommand command)
    {
        MinttyStartInfo start = new()
        {
            ConsoleProcessCommandLine = command.CommandLine,
            StartupDirectory = command.Folder,
            ProcessOperation = command.Log,
        };
        foreach ((string name, string value) in command.Environment ?? new Dictionary<string, string>())
        {
            start.EnvironmentVariables[name] = value;
        }

        MinttyConsoleRuntime.CommandLaunchParams launch = MinttyConsoleRuntime.CreateLaunchParams(start);
        ProcessStartInfo info = new(emulator.Executable, MinttyStart.CommandArguments(emulator, theme, font, launch.BashBootstrapCommand))
        {
            WorkingDirectory = command.Folder,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        foreach ((string name, string value) in launch.EnvironmentVariables)
        {
            info.Environment[name] = value;
        }

        return info;
    }

    /// <summary>
    ///  Passes on the command's output and returns its exit code; -1, as upstream, when Mintty ended before it.
    /// </summary>
    public static async Task<int> WaitAsync(Process mintty, Action<string> output, CancellationToken cancellationToken)
    {
        TaskCompletionSource<int> exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        MinttyConsoleRuntime.StartOutputReader(mintty, output, exitCode => exit.TrySetResult(exitCode));
        using CancellationTokenRegistration kill = cancellationToken.Register(() => Kill(mintty));
        if (await Task.WhenAny(exit.Task, mintty.WaitForExitAsync(CancellationToken.None)) != exit.Task)
        {
            // Its last lines may still be on the way.
            await Task.WhenAny(exit.Task, Task.Delay(_readTimeout, CancellationToken.None));
            exit.TrySetResult(Aborted);
        }

        return await exit.Task;
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It has just exited.
            Trace.WriteLine(ex);
        }
    }
}
