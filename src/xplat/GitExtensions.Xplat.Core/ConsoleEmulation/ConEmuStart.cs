using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  How upstream's <c>ConEmuWinForms</c> runs ConEmu inside a window: its configuration file, its command line and its
///  macros. That library is WinForms, so this is a port of the parts upstream's Console tab uses.
/// </summary>
public static class ConEmuStart
{
    private const string ConfigurationResource = "ConEmu.xml";
    private const string NameAttribute = "name";
    private const string TypeAttribute = "type";
    private const string DataAttribute = "data";
    private const string ValueElement = "value";

    /// <summary>
    ///  Upstream's configuration (<c>ConEmu.xml</c>) with the font, the folder of git in front of <c>PATH</c> and no
    ///  status bar.
    /// </summary>
    /// <param name="fontFamily">The font's family.</param>
    /// <param name="fontSize">The font's size in points.</param>
    /// <param name="gitFolder">The folder of the git command, or null.</param>
    public static XDocument Configuration(string fontFamily, float fontSize, string? gitFolder)
    {
        using Stream stream = typeof(ConEmuStart).Assembly.GetManifestResourceStream(ConfigurationResource)
            ?? throw new InvalidOperationException($"The resource {ConfigurationResource} is missing.");
        XDocument document = XDocument.Load(stream);

        // The "Software", "ConEmu" and ".Vanilla" keys.
        XElement settings = document.Root?.Element("key")?.Element("key")
            ?? throw new InvalidOperationException($"{ConfigurationResource} has no settings.");
        Set("FontName", "string", fontFamily);
        Set("FontSize", "dword", ((int)Math.Round(fontSize, MidpointRounding.AwayFromZero)).ToString("X8", CultureInfo.InvariantCulture));
        Set("StatusBar.Show", "hex", "0");

        // Upstream: a click on a file opens it without a modifier key.
        Set("FarGotoEditorVk", "hex", "0");
        if (!string.IsNullOrEmpty(gitFolder))
        {
            Value("EnvironmentSet", "multi").Add(new XElement("line", new XAttribute(DataAttribute, $"set PATH={gitFolder};%PATH%")));
        }

        return document;

        void Set(string name, string type, string data) => Value(name, type).SetAttributeValue(DataAttribute, data);

        XElement Value(string name, string type)
        {
            XElement? value = settings.Elements(ValueElement).FirstOrDefault(element => (string?)element.Attribute(NameAttribute) == name);
            if (value is null)
            {
                value = new XElement(ValueElement, new XAttribute(NameAttribute, name));
                settings.Add(value);
            }

            value.SetAttributeValue(TypeAttribute, type);
            return value;
        }
    }

    /// <summary>
    ///  Upstream's command line: ConEmu inside <paramref name="window"/>, closing when the shell exits.
    /// </summary>
    public static string Arguments(nint window, string configurationFile, string folder, string theme, string shellCommandLine)
    {
        // A trailing backslash would escape the closing quote; only a drive's root needs its own.
        string directory = Path.TrimEndingDirectorySeparator(folder);
        if (directory.EndsWith('\\'))
        {
            directory += @"\";
        }

        return string.Create(CultureInfo.InvariantCulture,
            $"-InsideWnd 0x{window:X} -NoKeyHooks -LoadCfgFile \"{configurationFile}\" -Dir \"{directory}\" -run -cur_console:n -new_console:P:\"{theme}\" {shellCommandLine}");
    }

    /// <summary>
    ///  Upstream's <c>ConEmuConsoleShellRunner.ChangeWorkingDirectory</c>: the macros that clear the line typed so far and
    ///  run the shell's command, one after the other. None when the shell has no command for the folder.
    /// </summary>
    public static IReadOnlyList<string> ChangeFolderMacros(ConsoleShell shell, string folder)
    {
        string command = string.IsNullOrWhiteSpace(folder) ? "" : shell.ChangeFolderCommand(folder);
        if (string.IsNullOrWhiteSpace(command))
        {
            return [];
        }

        // Escape clears the line in the other shells.
        return shell.Name == ConsoleShell.Bash
            ? [Macro("Keys", "^A", "^K"), Macro("Paste", "2", command), Macro("Keys", "Enter")]
            : [Macro("Paste", "2", $"\x1B{command}"), Macro("Keys", "Enter")];
    }

    /// <summary>
    ///  The command line of <see cref="ConEmuEmulator.MacroExecutable"/> that runs a macro in a running ConEmu.
    /// </summary>
    public static string MacroArguments(int processId, string macro)
        => string.Create(CultureInfo.InvariantCulture, $"-silent -GuiMacro:{processId} {macro}");

    // Upstream's GuiMacroBuilder.RenderMacroCommand.
    private static string Macro(string name, params string[] parameters)
    {
        StringBuilder macro = new(name);
        foreach (string parameter in parameters)
        {
            macro.Append(' ');
            if (parameter.All(c => char.IsLetterOrDigit(c) || c == '_'))
            {
                macro.Append(parameter);
            }
            else
            {
                macro.Append("@\"").Append(parameter.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
            }
        }

        return macro.ToString();
    }
}
