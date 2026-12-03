namespace GitExtensions.Xplat.Core.Diff;

/// <summary>
///  The bracket before the caret and its match, which upstream's viewer boxes: ICSharpCode.TextEditor's
///  <c>TextArea.FindMatchingBracketHighlight</c> with its defaults (<c>ShowMatchingBracket</c>,
///  <c>BracketMatchingStyle.After</c>) and the default formatting strategy's quick search, which gives up at a quote or a
///  comment.
/// </summary>
public static class MatchingBracket
{
    private static readonly (char Open, char Close)[] _pairs = [('{', '}'), ('(', ')'), ('[', ']')];

    /// <summary>
    ///  Finds the offsets of the bracket just before <paramref name="caret"/> and of its match, or null when that character
    ///  is not a bracket or its match is not found.
    /// </summary>
    /// <param name="length">The text's length.</param>
    /// <param name="charAt">Reads the text's character at an offset.</param>
    /// <param name="caret">The caret's offset.</param>
    public static (int Open, int Close)? Find(int length, Func<int, char> charAt, int caret)
    {
        if (caret <= 0 || length == 0)
        {
            return null;
        }

        int offset = Math.Min(caret - 1, length - 1);
        char bracket = charAt(offset);
        foreach ((char open, char close) in _pairs)
        {
            if (bracket == open)
            {
                int match = SearchForward(length, charAt, offset + 1, open, close);
                return match >= 0 ? (offset, match) : null;
            }

            if (bracket == close && offset > 0)
            {
                int match = SearchBackward(charAt, offset - 1, open, close);
                return match >= 0 ? (match, offset) : null;
            }
        }

        return null;
    }

    // DefaultFormattingStrategy.SearchBracketBackward.
    private static int SearchBackward(Func<int, char> charAt, int offset, char open, char close)
    {
        int brackets = -1;
        for (int i = offset; i >= 0; --i)
        {
            char c = charAt(i);
            if (c == open)
            {
                ++brackets;
                if (brackets == 0)
                {
                    return i;
                }
            }
            else if (c == close)
            {
                --brackets;
            }
            else if (c is '"' or '\'')
            {
                break;
            }
            else if (c == '/' && i > 0 && charAt(i - 1) is '/' or '*')
            {
                break;
            }
        }

        return -1;
    }

    // DefaultFormattingStrategy.SearchBracketForward.
    private static int SearchForward(int length, Func<int, char> charAt, int offset, char open, char close)
    {
        int brackets = 1;
        for (int i = offset; i < length; ++i)
        {
            char c = charAt(i);
            if (c == open)
            {
                ++brackets;
            }
            else if (c == close)
            {
                --brackets;
                if (brackets == 0)
                {
                    return i;
                }
            }
            else if (c is '"' or '\'')
            {
                break;
            }
            else if (c is '/' or '*' && i > 0 && charAt(i - 1) == '/')
            {
                break;
            }
        }

        return -1;
    }
}
