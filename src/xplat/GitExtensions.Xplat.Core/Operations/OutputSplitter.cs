using System.Text;
using System.Text.RegularExpressions;

namespace GitExtensions.Xplat.Core.Operations;

/// <summary>
///  Splits what a program writes into lines at '\n' and '\r', as it arrives. A line ended by '\r' alone is a progress line.
/// </summary>
/// <param name="output">Takes the lines.</param>
/// <param name="collected">Collects the lines with text that are no progress, for an error message; or null.</param>
/// <param name="isTerminal">The text was written to a terminal: its control codes are left out, as upstream's
///  <c>MinttyCommandRunner</c> does.</param>
internal sealed partial class OutputSplitter(IProgress<GitOutputLine> output, List<string>? collected, bool isTerminal = false)
{
    private readonly StringBuilder _line = new();
    private bool _pendingCarriageReturn;

    public void Write(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (_pendingCarriageReturn)
            {
                _pendingCarriageReturn = false;

                // "\r\n" ends an ordinary line.
                Emit(isProgress: c != '\n');
                if (c == '\n')
                {
                    continue;
                }
            }

            if (c == '\r')
            {
                _pendingCarriageReturn = true;
            }
            else if (c == '\n')
            {
                Emit(isProgress: false);
            }
            else
            {
                _line.Append(c);
            }
        }
    }

    /// <summary>
    ///  The program waits: text left without a line end is a question, shown at once, which the rest of its line replaces.
    /// </summary>
    public void ReportPrompt()
    {
        if (_line.Length > 0 && !_pendingCarriageReturn)
        {
            output.Report(new GitOutputLine(_line.ToString(), IsProgress: true, IsPrompt: true));
        }
    }

    /// <summary>
    ///  The program has ended.
    /// </summary>
    public void Complete()
    {
        if (_pendingCarriageReturn || _line.Length > 0)
        {
            Emit(isProgress: _pendingCarriageReturn);
            _pendingCarriageReturn = false;
        }
    }

    [GeneratedRegex(@"\x1B(?:[=>@-Z\\-_]|\[[0-?]*[ -/]*[@-~])")]
    private static partial Regex ControlCodes { get; }

    private void Emit(bool isProgress)
    {
        string value = isTerminal ? ControlCodes.Replace(_line.ToString(), "") : _line.ToString();
        _line.Clear();
        if (value.Length == 0 && isProgress)
        {
            return;
        }

        // Upstream's process dialog shows git's blank lines too; an error message made of the lines has no use for them.
        if (!isProgress && value.Length > 0)
        {
            collected?.Add(value);
        }

        output.Report(new GitOutputLine(value, isProgress));
    }
}
