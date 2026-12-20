using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  Sends macros to a running ConEmu, as upstream's <c>GuiMacroExecutor</c>: through ConEmu's library in this process, so
///  that what is typed into the terminal (a password) is on no command line. Where the library does not load (it is x64),
///  ConEmu's console program sends them.
/// </summary>
public sealed class ConEmuMacros(ConEmuEmulator emulator, int processId)
{
    private const string LibraryName = "ConEmuCD64.dll";
    private const string FunctionName = "GuiMacro";
    private const int Succeeded = 133;

    private static readonly object _loadLock = new();
    private static string? _loadedFrom;
    private static GuiMacro? _function;

    // ConEmu's exported function.
    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate int GuiMacro([MarshalAs(UnmanagedType.LPWStr)] string instance, [MarshalAs(UnmanagedType.LPWStr)] string macro,
        [MarshalAs(UnmanagedType.BStr)] out string? answer);

    /// <summary>
    ///  Runs <paramref name="macro"/> and returns ConEmu's answer; null when it failed. The call waits for ConEmu while that
    ///  starts, so it runs on another thread.
    /// </summary>
    public Task<string?> RunAsync(string macro) => Task.Run(async () =>
    {
        if (Function(Path.Combine(Path.GetDirectoryName(emulator.Executable) ?? "", LibraryName)) is { } function)
        {
            int result = function(processId.ToString(CultureInfo.InvariantCulture), macro, out string? answer);
            return result is 0 or Succeeded ? answer ?? "" : null;
        }

        return await RunProgramAsync(macro);
    });

    private async Task<string?> RunProgramAsync(string macro)
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(emulator.MacroExecutable, ConEmuStart.MacroArguments(processId, macro))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            });
            if (process is null)
            {
                return null;
            }

            string answer = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            return process.ExitCode == 0 ? answer : null;
        }
        catch (Win32Exception ex)
        {
            Trace.WriteLine(ex);
            return null;
        }
    }

    // The library stays loaded: the app's ConEmu is always the same one.
    private static GuiMacro? Function(string library)
    {
        lock (_loadLock)
        {
            if (_loadedFrom != library)
            {
                _loadedFrom = library;
                _function = NativeLibrary.TryLoad(library, out nint handle) && NativeLibrary.TryGetExport(handle, FunctionName, out nint address)
                    ? Marshal.GetDelegateForFunctionPointer<GuiMacro>(address)
                    : null;
            }

            return _function;
        }
    }
}
