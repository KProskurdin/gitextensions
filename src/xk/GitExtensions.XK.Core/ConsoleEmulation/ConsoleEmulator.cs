using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using GitExtensions.XK.Core.Platform;

namespace GitExtensions.XK.Core.ConsoleEmulation;

/// <summary>
///  A terminal program that runs inside the browse window's Console tab (upstream's <c>IConsoleEmulator</c>).
/// </summary>
/// <param name="Name">Upstream's name, which <c>ConsoleEmulatorName</c> stores.</param>
/// <param name="DisplayName">The name the Console style page shows.</param>
/// <param name="Themes">The themes the Console style page offers.</param>
/// <param name="DefaultTheme">The theme used while none of <paramref name="Themes"/> is chosen, or null.</param>
public abstract record ConsoleEmulator(string Name, string DisplayName, IReadOnlyList<string> Themes, string? DefaultTheme)
{
    /// <summary>
    ///  Upstream's <c>ConsoleEmulatorsRegistry.AvailableConsoleEmulators</c>: both are programs for x64 Windows, which
    ///  upstream does not offer on ARM64. ConEmu ships with the app, Mintty with Git for Windows.
    /// </summary>
    public static IReadOnlyList<ConsoleEmulator> Available(bool isWindows, Architecture architecture, string appFolder,
        TerminalChoices.ShellFinder find)
    {
        if (!isWindows || architecture != Architecture.X64)
        {
            return [];
        }

        List<ConsoleEmulator> available = [];
        if (ConEmuEmulator.Find(appFolder) is { } conEmu)
        {
            available.Add(conEmu);
        }

        if (MinttyEmulator.Find(find) is { } mintty)
        {
            available.Add(mintty);
        }

        return available;
    }

    /// <summary>
    ///  Upstream's <c>CreateShellRunner</c>: the emulator the settings name, else the first one (ConEmu).
    /// </summary>
    public static ConsoleEmulator? Chosen(IReadOnlyList<ConsoleEmulator> available, string? name)
        => Named(available, name) ?? available.FirstOrDefault();

    /// <summary>
    ///  The emulator the settings name, or null.
    /// </summary>
    public static ConsoleEmulator? Named(IReadOnlyList<ConsoleEmulator> available, string? name)
        => available.FirstOrDefault(emulator => string.Equals(emulator.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///  Upstream's <c>ResolveTheme</c>: the theme the settings name when the emulator has it, else its default.
    /// </summary>
    public string? Theme(string? configured)
        => !string.IsNullOrEmpty(configured) && Themes.Contains(configured, StringComparer.OrdinalIgnoreCase)
            ? configured
            : DefaultTheme;
}

/// <summary>
///  ConEmu, upstream's default (<c>ConEmuConsoleEmulator</c>), in the app's <c>ConEmu</c> folder as upstream ships it.
/// </summary>
/// <param name="Executable">The path of <c>ConEmu.exe</c>.</param>
public sealed record ConEmuEmulator(string Executable) : ConsoleEmulator("conemu", "ConEmu", _themes, DefaultTheme: null)
{
    private const string DarkTheme = "<Tomorrow Night>";
    private const string LightTheme = "<Tomorrow>";
    private const string Folder = "ConEmu";
    private const string ExecutableName = "ConEmu.exe";
    private const string MacroExecutableName = "ConEmuC.exe";

    private static readonly string[] _themes =
    [
        "<Default Windows scheme>",
        "<Base16>",
        "<Cobalt2>",
        "<ConEmu>",
        "<Gamma 1>",
        "<Monokai>",
        "<Murena scheme>",
        "<PowerShell>",
        "<Solarized>",
        "<Solarized Git>",
        "<Solarized (Luke Maciak)>",
        "<Solarized (John Doe)>",
        "<Solarized Light>",
        "<SolarMe>",
        "<Standard VGA>",
        "<tc-maxx>",
        "<Terminal.app>",
        "<Tomorrow>",
        "<Tomorrow Night>",
        "<Tomorrow Night Blue>",
        "<Tomorrow Night Bright>",
        "<Tomorrow Night Eighties>",
        "<Twilight>",
        "<Ubuntu>",
        "<xterm>",
        "<Zenburn>",
    ];

    /// <summary>
    ///  The program that sends ConEmu its macros.
    /// </summary>
    public string MacroExecutable => Path.Combine(Path.GetDirectoryName(Executable) ?? "", MacroExecutableName);

    public static ConEmuEmulator? Find(string appFolder)
    {
        string executable = Path.Combine(appFolder, Folder, ExecutableName);
        return File.Exists(executable) ? new ConEmuEmulator(executable) : null;
    }

    /// <summary>
    ///  Upstream's <c>ConEmuConsoleEmulator.ResolveTheme</c>: without a chosen theme, the one that suits the app's.
    /// </summary>
    public string Theme(string? configured, bool isDark)
        => Theme(configured) ?? (isDark ? DarkTheme : LightTheme);
}

/// <summary>
///  Mintty (<c>MinttyConsoleEmulator</c>), which Git for Windows installs. It runs bash only, as upstream's.
/// </summary>
/// <param name="Executable">The path of <c>mintty.exe</c>.</param>
/// <param name="BashExecutable">The path of <c>bash.exe</c>.</param>
/// <param name="ThemeFiles">The theme files next to it.</param>
public sealed record MinttyEmulator(string Executable, string BashExecutable, IReadOnlyList<string> ThemeFiles)
    : ConsoleEmulator("mintty", "Mintty", ThemeFiles,
        ThemeFiles.Contains(PreferredTheme, StringComparer.OrdinalIgnoreCase) ? PreferredTheme : null)
{
    private const string PreferredTheme = "monokai-dimmed";

    public static MinttyEmulator? Find(TerminalChoices.ShellFinder find)
        => find(@"usr\bin\mintty.exe", out string? mintty) && find("bash.exe", out string? bash)
            ? new MinttyEmulator(mintty, bash, LoadThemes(mintty))
            : null;

    [SuppressMessage("Design", "CA1031", Justification = "As upstream: a theme folder that cannot be read has no themes.")]
    private static IReadOnlyList<string> LoadThemes(string mintty)
    {
        try
        {
            string folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(mintty) ?? "", "..", "share", "mintty", "themes"));
            return Directory.Exists(folder)
                ? [.. Directory.EnumerateFiles(folder).Select(file => Path.GetFileName(file)).Order(StringComparer.OrdinalIgnoreCase)]
                : [];
        }
        catch (Exception ex)
        {
            Trace.WriteLine(ex);
            return [];
        }
    }
}
