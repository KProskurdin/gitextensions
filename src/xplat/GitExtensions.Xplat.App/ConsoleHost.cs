using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The window a terminal program runs in, on the Console tab (upstream's <c>ConEmuControl</c> and <c>MinttyControl</c>,
///  which are WinForms). Windows only: elsewhere it stays empty. The terminal goes on while another tab shows.
/// </summary>
public sealed class ConsoleHost : NativeControlHost, IConsoleTerminal, IDisposable
{
    private static readonly FontSetting _conEmuFont = new("Consolas", 12);
    private static readonly TimeSpan _idleTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _windowTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan _exitTimeout = TimeSpan.FromSeconds(1);

    private readonly SemaphoreSlim _macroTurn = new(1);
    private IPlatformHandle? _window;
    private nint _holder;
    private nint _topLevel;
    private nint _mintty;
    private nint _job;
    private string? _configuration;
    private ConsoleStart? _pending;
    private ConsoleStart? _started;
    private Process? _process;
    private bool _isDisposed;

    /// <summary>
    ///  The terminal program did not start, or its window could not be taken into the tab.
    /// </summary>
    public event EventHandler<Exception>? Failed;

    public bool IsRunning => _process is { HasExited: false };

    public void Start(ConsoleStart start)
    {
        // The tab's content is not there yet when the tab is being selected for the first time.
        _pending = start;
        Dispatcher.UIThread.Post(StartPending, DispatcherPriority.Background);
    }

    public void FocusTerminal() => Dispatcher.UIThread.Post(() =>
    {
        if (OperatingSystem.IsWindows() && IsRunning && _window is { } window)
        {
            ConsoleWindows.Focus(_mintty != 0 ? _mintty : ConsoleWindows.ChildOf(window.Handle));
        }
    }, DispatcherPriority.Background);

    public void ChangeFolder(string folder)
    {
        if (!OperatingSystem.IsWindows() || _process is not { HasExited: false } process || _started is not { } started)
        {
            return;
        }

        if (started.Emulator is ConEmuEmulator conEmu)
        {
            IReadOnlyList<string> macros = ConEmuStart.ChangeFolderMacros(started.Shell, folder);
            _ = RunMacrosAsync(conEmu.MacroExecutable, process.Id, macros);
        }
        else if (_mintty != 0)
        {
            ConsoleWindows.Type(_mintty, MinttyStart.ChangeFolderInput(folder));
        }
    }

    public void Dispose()
    {
        _isDisposed = true;
        _pending = null;
        if (_process is { } process)
        {
            _process = null;
            Stop(process);
            if (_configuration is { } configuration && process.WaitForExit(_exitTimeout))
            {
                Delete(configuration);
            }

            process.Dispose();
        }

        CloseJob();
    }

    protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
    {
        // A tab control takes the content of a tab it leaves out of the window, which destroys a native control. The
        // terminal's window is kept instead, below the main window (OnDetachedFromVisualTree).
        _window ??= base.CreateNativeControlCore(parent);
        _holder = parent.Handle;
        ShowInHolder();
        Dispatcher.UIThread.Post(StartPending, DispatcherPriority.Background);
        return _window;
    }

    protected override void DestroyNativeControlCore(IPlatformHandle control)
    {
        if (_isDisposed)
        {
            base.DestroyNativeControlCore(control);
            _window = null;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _topLevel = TopLevel.GetTopLevel(this)?.TryGetPlatformHandle()?.Handle ?? 0;
        base.OnAttachedToVisualTree(e);

        // Back before Avalonia let go of the native control: it is not created again.
        ShowInHolder();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (OperatingSystem.IsWindows() && _window is { } window && !_isDisposed)
        {
            ConsoleWindows.Hide(window.Handle, _topLevel);
        }

        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty && _mintty != 0)
        {
            // ConEmu follows its window's size by itself.
            Dispatcher.UIThread.Post(FitMintty, DispatcherPriority.Background);
        }
    }

    private void ShowInHolder()
    {
        if (OperatingSystem.IsWindows() && _window is { } window && _holder != 0)
        {
            ConsoleWindows.Show(window.Handle, _holder);
        }
    }

    private void FitMintty()
    {
        if (OperatingSystem.IsWindows() && _mintty != 0 && _window is { } window)
        {
            ConsoleWindows.Fit(_mintty, window.Handle);
        }
    }

    private void StartPending()
    {
        if (!OperatingSystem.IsWindows() || _pending is not { } start || _window is not { } window || _isDisposed)
        {
            return;
        }

        _pending = null;
        _mintty = 0;
        _process?.Dispose();
        _process = null;
        CloseJob();
        try
        {
            _process = start.Emulator switch
            {
                ConEmuEmulator conEmu => StartConEmu(conEmu, start, window.Handle),
                MinttyEmulator mintty => StartMintty(mintty, start),
                _ => null,
            };
            _started = start;
            if (_process is { } process && start.Emulator is MinttyEmulator)
            {
                _ = TakeMinttyInAsync(process, window.Handle);
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Failed?.Invoke(this, ex);
        }
    }

    [SupportedOSPlatform("windows")]
    private Process StartConEmu(ConEmuEmulator conEmu, ConsoleStart start, nint window)
    {
        string configuration = Path.Combine(Directory.CreateTempSubdirectory("GitExtensions.ConEmu.").FullName, "Config.Xml");
        _configuration = configuration;
        FontSetting font = start.Font ?? _conEmuFont;
        ConEmuStart.Configuration(font.Family, font.Size, start.GitFolder).Save(configuration);

        // As upstream: ConEmu does not offer to save its settings in a read-only file.
        File.SetAttributes(configuration, FileAttributes.ReadOnly);
        string arguments = ConEmuStart.Arguments(window, configuration, start.Folder,
            conEmu.Theme(start.Theme, ThemeBrushes.Current.IsDark), start.Shell.CommandLine ?? ConsoleShell.DefaultCommandLine);
        Process process = new() { StartInfo = new ProcessStartInfo(conEmu.Executable, arguments) { UseShellExecute = false } };
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => Delete(configuration);
        process.Start();

        // Only to find the shell later (CloseJob): a program the user started from it stays open, as upstream.
        _job = ConsoleWindows.CreateJob(endsWithApp: false);
        ConsoleWindows.AddToJob(_job, process.Handle);
        return process;
    }

    [SupportedOSPlatform("windows")]
    private Process StartMintty(MinttyEmulator mintty, ConsoleStart start)
    {
        _configuration = null;
        Process process = Process.Start(new ProcessStartInfo(mintty.Executable,
            MinttyStart.Arguments(mintty, mintty.Theme(start.Theme), start.Font))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = start.Folder,
        }) ?? throw new InvalidOperationException("Failed to start mintty.exe");

        // As upstream: Mintty ends with the app, also when the app is ended by force.
        _job = ConsoleWindows.CreateJob(endsWithApp: true);
        ConsoleWindows.AddToJob(_job, process.Handle);
        return process;
    }

    // Ends what is left of the last terminal: with Mintty everything started in it, as upstream does, and with ConEmu its
    // shell, which upstream leaves running without a window (Git Bash outlives ConEmu's end).
    private void CloseJob()
    {
        if (!OperatingSystem.IsWindows() || _job == 0)
        {
            return;
        }

        if (_started is { Emulator: ConEmuEmulator, Shell: var shell })
        {
            ConsoleWindows.EndJobProcesses(_job, shell.ProcessName);
        }

        ConsoleWindows.CloseJob(_job);
        _job = 0;
    }

    private static void Delete(string configuration)
    {
        try
        {
            if (File.Exists(configuration))
            {
                File.SetAttributes(configuration, FileAttributes.Normal);
                File.Delete(configuration);
                Directory.Delete(Path.GetDirectoryName(configuration)!);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine(ex);
        }
    }

    // The shell in ConEmu is ended by CloseJob.
    private void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: _started?.Emulator is MinttyEmulator);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It has just exited.
            Trace.WriteLine(ex);
        }
    }

    // Upstream's FindAndEmbedWindowAsync and EmbedWindowAsync. The calls into Mintty's window wait for its message loop, so
    // they run off the UI thread.
    [SupportedOSPlatform("windows")]
    private async Task TakeMinttyInAsync(Process process, nint window)
    {
        try
        {
            nint mintty = await Task.Run(async () =>
            {
                if (!process.WaitForInputIdle(_idleTimeout))
                {
                    throw new TimeoutException($"Mintty did not start within {_idleTimeout.TotalSeconds} seconds.");
                }

                Stopwatch waited = Stopwatch.StartNew();
                nint found;
                while ((found = ConsoleWindows.FindMintty(process.Id)) == 0)
                {
                    if (waited.Elapsed > _windowTimeout)
                    {
                        throw new TimeoutException($"Could not locate the mintty window within {_windowTimeout.TotalSeconds} seconds.");
                    }

                    await Task.Delay(_pollInterval);
                }

                ConsoleWindows.TakeIn(found, window);
                return found;
            });
            if (_process == process)
            {
                _mintty = mintty;
                FitMintty();
                FocusTerminal();
            }
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or Win32Exception)
        {
            if (_process == process)
            {
                Stop(process);
                Failed?.Invoke(this, ex);
            }
        }
    }

    // One after the other, as upstream: the Enter must not overtake the text before it.
    private async Task RunMacrosAsync(string executable, int processId, IReadOnlyList<string> macros)
    {
        await _macroTurn.WaitAsync();
        try
        {
            foreach (string macro in macros)
            {
                using Process? process = Process.Start(new ProcessStartInfo(executable, ConEmuStart.MacroArguments(processId, macro))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                if (process is not null)
                {
                    await process.WaitForExitAsync();
                }
            }
        }
        catch (Win32Exception ex)
        {
            Trace.WriteLine(ex);
        }
        finally
        {
            _macroTurn.Release();
        }
    }
}
