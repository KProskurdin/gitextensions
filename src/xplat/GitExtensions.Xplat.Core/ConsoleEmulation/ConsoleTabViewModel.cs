using CommunityToolkit.Mvvm.ComponentModel;
using GitCommands;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  The terminal of the Console tab, which runs inside a window of the view.
/// </summary>
public interface IConsoleTerminal
{
    /// <summary>
    ///  The shell runs (upstream's <c>IsShellRunning</c>).
    /// </summary>
    bool IsRunning { get; }

    void Start(ConsoleStart start);

    void ChangeFolder(string folder);

    void FocusTerminal();
}

/// <summary>
///  What the Console tab starts, from the settings as they are then.
/// </summary>
/// <param name="Emulator">The terminal program.</param>
/// <param name="Shell">The shell ConEmu runs; Mintty runs its bash.</param>
/// <param name="Folder">The folder the shell starts in.</param>
/// <param name="Theme">The settings' theme.</param>
/// <param name="Font">The settings' font, or null for the emulator's own.</param>
/// <param name="GitFolder">The folder of the git command, or null.</param>
public sealed record ConsoleStart(ConsoleEmulator Emulator, ConsoleShell Shell, string Folder, string Theme, FontSetting? Font,
    string? GitFolder);

/// <summary>
///  Upstream <c>FormBrowse</c>'s Console tab (<c>FillTerminalTab</c>, <c>ChangeTerminalActiveFolder</c>): the terminal starts
///  when the tab is first selected, and again when it is selected after its shell exited.
/// </summary>
public sealed partial class ConsoleTabViewModel : ObservableObject
{
    private readonly IAppPreferences _preferences;
    private readonly Func<IReadOnlyList<ConsoleEmulator>> _emulators;
    private readonly Func<IReadOnlyList<ConsoleShell>> _shells;

    public ConsoleTabViewModel(IAppPreferences preferences, Func<IReadOnlyList<ConsoleEmulator>> emulators,
        Func<IReadOnlyList<ConsoleShell>> shells)
    {
        _preferences = preferences;
        _emulators = emulators;
        _shells = shells;
        Refresh();
    }

    /// <summary>
    ///  The tab shows: <c>ShowConEmuTab</c> is on and a terminal program is there.
    /// </summary>
    [ObservableProperty]
    public partial bool IsShown { get; private set; }

    /// <summary>
    ///  Reads the setting again, after the settings dialog.
    /// </summary>
    public void Refresh() => IsShown = _preferences.ShowConsoleTab && _emulators().Count > 0;

    /// <summary>
    ///  The tab was selected: the running terminal takes the focus, else one starts in <paramref name="folder"/>.
    /// </summary>
    public void Open(IConsoleTerminal terminal, string? folder)
    {
        if (terminal.IsRunning)
        {
            terminal.FocusTerminal();
            return;
        }

        if (ConsoleEmulator.Chosen(_emulators(), _preferences.ConsoleEmulatorName) is not { } emulator)
        {
            return;
        }

        terminal.Start(new ConsoleStart(emulator, ChosenShell, folder ?? Environment.CurrentDirectory, _preferences.ConsoleTheme,
            _preferences.GetFont(AppFont.Console), GitFolder(_preferences.GitCommand)));
    }

    /// <summary>
    ///  Another repository was opened: the running shell changes to its folder.
    /// </summary>
    public static void ChangeFolder(IConsoleTerminal terminal, string folder)
    {
        if (terminal.IsRunning)
        {
            terminal.ChangeFolder(folder);
        }
    }

    private ConsoleShell ChosenShell => ConsoleShell.Named(_shells(), _preferences.ConsoleShellName);

    private static string? GitFolder(string? gitCommand)
        => string.IsNullOrEmpty(gitCommand) ? null : Path.GetDirectoryName(gitCommand);
}
