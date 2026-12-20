using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  ConEmu's answer about the command it runs (<c>GetInfoRoot</c> of upstream's ConEmu library).
/// </summary>
/// <param name="ProcessId">The command's process while it runs, else null.</param>
/// <param name="ExitCode">The command's exit code once it has ended, else null.</param>
public sealed record ConEmuRoot(int? ProcessId, int? ExitCode)
{
    /// <summary>
    ///  The macro that asks for it.
    /// </summary>
    public const string Macro = "GetInfo Root";

    /// <summary>
    ///  Reads the answer; null while ConEmu has none yet (it is starting).
    /// </summary>
    public static ConEmuRoot? Parse(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer))
        {
            return null;
        }

        XElement root;
        try
        {
            root = XElement.Parse(answer);
        }
        catch (XmlException)
        {
            return null;
        }

        return (string?)root.Attribute("State") switch
        {
            "Running" => new ConEmuRoot(Number("PID"), ExitCode: null),
            "Exited" when Number("ExitCode") is { } exitCode => new ConEmuRoot(ProcessId: null, exitCode),
            _ => null,
        };

        // Windows' exit codes are unsigned: a crash is above int's range.
        int? Number(string name) => long.TryParse((string?)root.Attribute(name), NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out long number) ? unchecked((int)number) : null;
    }
}
