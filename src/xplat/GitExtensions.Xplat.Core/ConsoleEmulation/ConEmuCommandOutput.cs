namespace GitExtensions.Xplat.Core.ConsoleEmulation;

/// <summary>
///  Takes the command's own output out of ConEmu's log (upstream's <c>ConsoleCommandLineOutputProcessor</c>): the log
///  starts with the command line, which ConEmu writes, and can end with ConEmu's question after the command.
/// </summary>
public sealed class ConEmuCommandOutput(string commandLine, Action<string> output)
{
    /// <summary>
    ///  What ConEmu writes once the command has ended (<c>-cur_console:c</c>).
    /// </summary>
    private const string ExitQuestion = "\n\nPress Enter or Esc to exit...";

    private bool _isCommandLineDone;
    private string _held = "";

    /// <summary>
    ///  Adds a piece of the log.
    /// </summary>
    public void Write(string text)
    {
        _held += text;
        if (!_isCommandLineDone)
        {
            if (_held.IndexOf('\n', Math.Min(commandLine.Length, _held.Length)) is var end && end < 0)
            {
                return;
            }

            PassCommandLine(end);
        }

        int kept = QuestionLength();
        Emit(_held[..^kept]);
        _held = _held[^kept..];
    }

    /// <summary>
    ///  The command has ended and the log was read to its end.
    /// </summary>
    public void Complete()
    {
        if (!_isCommandLineDone)
        {
            PassCommandLine(_held.Length - 1);
        }

        if (_held != ExitQuestion)
        {
            Emit(_held);
        }

        _held = "";
    }

    private void PassCommandLine(int end)
    {
        _isCommandLineDone = true;
        if (_held.StartsWith(commandLine, StringComparison.Ordinal))
        {
            _held = _held[(end + 1)..];
        }
    }

    // How much of the text's end may be the start of the question, whose rest is still to come.
    private int QuestionLength()
    {
        for (int length = Math.Min(ExitQuestion.Length, _held.Length); length > 0; length--)
        {
            if (_held.AsSpan(_held.Length - length).SequenceEqual(ExitQuestion.AsSpan(0, length)))
            {
                return length;
            }
        }

        return 0;
    }

    private void Emit(string text)
    {
        if (text.Length > 0)
        {
            output(text);
        }
    }
}
