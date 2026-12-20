using System.Globalization;
using System.Text;
using GitCommands;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  How upstream runs Mintty in its Console tab (<c>MinttyControl.StartInteractiveShell</c>).
/// </summary>
public static class MinttyStart
{
    private const char StartOfLine = '\x1';
    private const char ClearToEnd = '\xb';

    /// <summary>
    ///  Upstream's command line: the window starts hidden and shows once it is inside the tab.
    /// </summary>
    public static string Arguments(MinttyEmulator emulator, string? theme, FontSetting? font)
        => $"{Looks(theme, font)}--nodaemon --window hide \"{emulator.BashExecutable}\" --login -i";

    /// <summary>
    ///  Upstream's command line for a command of the process window, whose output Mintty writes to its own too.
    /// </summary>
    /// <param name="bashCommand">The bash command that starts upstream's script.</param>
    public static string CommandArguments(MinttyEmulator emulator, string? theme, FontSetting? font, string bashCommand)
        => $"{Looks(theme, font)}--nodaemon --window hide --log - \"{emulator.BashExecutable}\" -c \"{bashCommand}\"";

    // Upstream's BuildMinttyThemingArgs.
    private static string Looks(string? theme, FontSetting? font)
    {
        StringBuilder arguments = new();
        if (!string.IsNullOrEmpty(theme))
        {
            arguments.Append(CultureInfo.InvariantCulture, $"-o \"ThemeFile={theme}\" ");
        }

        if (font is not null)
        {
            arguments.Append(CultureInfo.InvariantCulture, $"-o \"Font={font.Family}\" -o \"FontHeight={(int)(font.Size + 0.5f)}\" ");
        }

        return arguments.ToString();
    }

    /// <summary>
    ///  Upstream's <c>MinttyShellRunner.ChangeWorkingDirectory</c>: the text typed into the terminal, which clears the line
    ///  typed so far first.
    /// </summary>
    public static string ChangeFolderInput(string folder)
        => $"{StartOfLine}{ClearToEnd}cd \"{folder.ToMountPath("/")}\"\n";
}
