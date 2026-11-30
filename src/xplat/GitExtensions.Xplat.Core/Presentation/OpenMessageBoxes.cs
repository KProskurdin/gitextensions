namespace GitExtensions.Xplat.Core.Presentation;

/// <summary>
///  Keeps one message box open for one content. Upstream code may ask the same question twice at once: the Azure DevOps
///  adapter's two polls fail together and both pass its <c>_projectOnErrorKey</c> check before either sets it, so each
///  showed the same error box. The second asker gets the answer of a box closed without a choice, as if its user had
///  dismissed it, and does not wait for the open one (it may be on the UI thread, which that box needs).
/// </summary>
public sealed class OpenMessageBoxes
{
    private const char KeySeparator = '\0';

    private readonly Lock _lock = new();
    private readonly HashSet<string> _open = new(StringComparer.Ordinal);

    /// <summary>
    ///  Shows the box with <paramref name="show"/> unless a box with the same <paramref name="content"/> is open.
    /// </summary>
    /// <param name="content">What the user sees in the box: its caption, texts and button texts.</param>
    /// <param name="show">Shows the box and returns its answer once it has closed.</param>
    /// <param name="closedAnswer">The answer of the box when it is closed without a choice.</param>
    /// <returns>The answer of the box, or <paramref name="closedAnswer"/> when the same box is already open.</returns>
    public TResult Show<TResult>(IEnumerable<string?> content, Func<TResult> show, TResult closedAnswer)
    {
        string key = string.Join(KeySeparator, content);
        lock (_lock)
        {
            if (!_open.Add(key))
            {
                return closedAnswer;
            }
        }

        try
        {
            return show();
        }
        finally
        {
            lock (_lock)
            {
                _open.Remove(key);
            }
        }
    }
}
