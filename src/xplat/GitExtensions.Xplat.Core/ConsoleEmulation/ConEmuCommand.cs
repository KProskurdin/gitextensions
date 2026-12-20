using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  Follows a command that runs in ConEmu, as upstream's <c>ConEmuSession</c>: its output comes from the log ConEmu writes
///  and its exit code from ConEmu's answer about it.
/// </summary>
/// <param name="emulator">The running ConEmu.</param>
/// <param name="macros">Sends ConEmu its macros.</param>
/// <param name="logFolder">The empty folder ConEmu writes the log to.</param>
/// <param name="output">Takes the output.</param>
public sealed class ConEmuCommand(Process emulator, ConEmuMacros macros, string logFolder, ConEmuCommandOutput output)
{
    private const string LogPattern = "ConEmu*.log";
    private const int BufferSize = 4096;

    private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(20);

    // A program that Ctrl+C ends does so at once; another is ended by force.
    private static readonly TimeSpan _abortTimeout = TimeSpan.FromSeconds(1);

    private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();

    /// <summary>
    ///  Waits for the command's end and returns its exit code; ConEmu's own when that was closed before. When cancelled, the
    ///  command gets Ctrl+C, as upstream's Abort sends it, and is ended by force when it goes on.
    /// </summary>
    public async Task<int> WaitAsync(CancellationToken cancellationToken)
    {
        FileStream? log = null;
        Process? command = null;
        Stopwatch? aborting = null;
        try
        {
            while (true)
            {
                Read(ref log);
                if (emulator.HasExited)
                {
                    return Complete(ref log, emulator.ExitCode);
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    if (aborting is null)
                    {
                        aborting = Stopwatch.StartNew();
                        await macros.RunAsync(ConEmuStart.BreakMacro);
                    }
                    else if (aborting.Elapsed > _abortTimeout)
                    {
                        Kill(command);
                        return Complete(ref log, exitCode: -1);
                    }
                }

                if (command is not { HasExited: false })
                {
                    ConEmuRoot? root = ConEmuRoot.Parse(await macros.RunAsync(ConEmuRoot.Macro));
                    if (root?.ExitCode is { } exitCode)
                    {
                        return Complete(ref log, exitCode);
                    }

                    if (root?.ProcessId is { } processId && command is null)
                    {
                        command = Find(processId);
                    }
                }

                await Task.Delay(_pollInterval, CancellationToken.None);
            }
        }
        finally
        {
            if (log is not null)
            {
                await log.DisposeAsync();
            }

            command?.Dispose();
        }
    }

    private static Process? Find(int processId)
    {
        try
        {
            return Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            // It has just exited.
            return null;
        }
    }

    private static void Kill(Process? process)
    {
        try
        {
            process?.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            Trace.WriteLine(ex);
        }
    }

    private int Complete(ref FileStream? log, int exitCode)
    {
        Read(ref log);
        output.Complete();
        return exitCode;
    }

    // ConEmu goes on writing to the file. It makes it with the first output.
    private void Read(ref FileStream? log)
    {
        if (log is null)
        {
            if (Directory.EnumerateFiles(logFolder, LogPattern).FirstOrDefault() is not { } file)
            {
                return;
            }

            log = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }

        byte[] bytes = new byte[BufferSize];
        char[] text = new char[Encoding.UTF8.GetMaxCharCount(BufferSize)];
        int read;
        while ((read = log.Read(bytes)) > 0)
        {
            output.Write(new string(text, 0, _decoder.GetChars(bytes, 0, read, text, 0)));
        }
    }
}
