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
    /// <param name="echoedCommandLine">The command line ConEmu writes above its command's output, or null.</param>
    public static XDocument Configuration(string fontFamily, float fontSize, string? gitFolder, string? echoedCommandLine = null)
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
            AddStartLine($"set PATH={gitFolder};%PATH%");
        }

        if (echoedCommandLine is not null)
        {
            AddStartLine($"echo {EscapeEcho(echoedCommandLine)}");
        }

        return document;

        void AddStartLine(string line) => Value("EnvironmentSet", "multi").Add(new XElement("line", new XAttribute(DataAttribute, line)));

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
        => Arguments(window, configurationFile, folder, "-cur_console:n", theme, shellCommandLine);

    /// <summary>
    ///  Upstream's command line for a command of the process window: ConEmu writes what the command writes to a log in
    ///  <paramref name="logFolder"/> too, and stays with a question when the command has ended.
    /// </summary>
    public static string CommandArguments(nint window, string configurationFile, string logFolder, string folder, string theme,
        string commandLine)
        => Arguments(window, configurationFile, folder, $"-cur_console:c -cur_console:L:\"{logFolder}\"", theme, commandLine);

    private static string Arguments(nint window, string configurationFile, string folder, string console, string theme, string commandLine)
    {
        // A trailing backslash would escape the closing quote; only a drive's root needs its own.
        string directory = Path.TrimEndingDirectorySeparator(folder);
        if (directory.EndsWith('\\'))
        {
            directory += @"\";
        }

        return string.Create(CultureInfo.InvariantCulture,
            $"-InsideWnd 0x{window:X} -NoKeyHooks -LoadCfgFile \"{configurationFile}\" -Dir \"{directory}\" -run {console} -new_console:P:\"{theme}\" {commandLine}");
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
    ///  Upstream's <c>SendControlCAsync</c>: Ctrl+C for the command.
    /// </summary>
    public static string BreakMacro => Macro("Break", "0");

    /// <summary>
    ///  Upstream's <c>WriteInputTextAsync</c>: types <paramref name="text"/> for the command.
    /// </summary>
    public static string InputMacro(string text) => Macro("Paste", "2", text);

    /// <summary>
    ///  Upstream's <c>WriteOutputTextAsync</c>: writes <paramref name="text"/> below the command's output.
    /// </summary>
    public static string OutputMacro(string text) => Macro("Write", text);

    /// <summary>
    ///  The command line of <see cref="ConEmuEmulator.MacroExecutable"/> that runs a macro in a running ConEmu and writes
    ///  its answer. (With <c>-silent</c>, which upstream's unused way has, it writes none.)
    /// </summary>
    public static string MacroArguments(int processId, string macro)
        => string.Create(CultureInfo.InvariantCulture, $"-GuiMacro:{processId} {macro}");

    // Upstream's Init_MakeConEmuCommandLine_EmitConfigFile_EscapeEchoText, which by mistake turns [ into the escape character.
    private static string EscapeEcho(string text)
    {
        StringBuilder escaped = new("\"");
        foreach (char c in text)
        {
            escaped.Append(c switch
            {
                '"' => "\"\"",
                '^' => "^^",
                '\r' => "^R",
                '\n' => "^N",
                '\t' => "^T",
                '\a' => "^A",
                '\b' => "^B",
                '\x1B' => "^E",
                _ => c.ToString(),
            });
        }

        return escaped.Append('"').ToString();
    }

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
