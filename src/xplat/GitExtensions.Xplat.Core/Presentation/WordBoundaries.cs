namespace GitExtensions.Xplat.Core.Presentation;

/// <summary>
///  Upstream's word boundaries of plain text boxes (<c>TextBoxWordBreakExtensions</c>, 78e16775d): letters, digits, '_', '+'
///  and '-' make words, as upstream's spell checker reads them; each other punctuation character is a class of its own
///  and whitespace one more. A word starts where a class other than whitespace starts, so the word key with Left or Right
///  stops at punctuation, e.g. in "src/app:file.cs".
/// </summary>
public static class WordBoundaries
{
    private const int WordClass = 'w';
    private const int WhitespaceClass = ' ';

    /// <summary>
    ///  Upstream's <c>FindPreviousBoundary</c>: the start of the word at or before <paramref name="position"/>.
    /// </summary>
    public static int Previous(string text, int position)
    {
        for (int i = Math.Min(position, text.Length) - 1; i > 0; i--)
        {
            if (!IsInsideSurrogatePair(text, i) && IsWordStart(text, i))
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>
    ///  Upstream's <c>FindNextBoundary</c>: the start of the next word after <paramref name="position"/>, or the end.
    /// </summary>
    public static int Next(string text, int position)
    {
        for (int i = position + 1; i < text.Length; i++)
        {
            if (!IsInsideSurrogatePair(text, i) && IsWordStart(text, i))
            {
                return i;
            }
        }

        return text.Length;
    }

    /// <summary>
    ///  Upstream's <c>GetWordAt</c>, which a double click selects: the run of characters of one class around
    ///  <paramref name="index"/> (a word, a run of one punctuation character or of whitespace), its end exclusive; empty
    ///  outside the text.
    /// </summary>
    public static (int Start, int End) WordAt(string text, int index)
    {
        if (index < 0 || index >= text.Length)
        {
            return (index, index);
        }

        if (IsInsideSurrogatePair(text, index))
        {
            index--;
        }

        int type = CharClass(text, index);
        int start = index;
        while (start > 0)
        {
            int previous = IsInsideSurrogatePair(text, start - 1) ? start - 2 : start - 1;
            if (CharClass(text, previous) != type)
            {
                break;
            }

            start = previous;
        }

        int end = index + CodePointLength(text, index);
        while (end < text.Length && CharClass(text, end) == type)
        {
            end += CodePointLength(text, end);
        }

        return (start, end);
    }

    private static bool IsWordStart(string text, int index)
    {
        int current = CharClass(text, index);
        int previousIndex = IsInsideSurrogatePair(text, index - 1) ? index - 2 : index - 1;
        return current != WhitespaceClass && current != CharClass(text, previousIndex);
    }

    private static bool IsInsideSurrogatePair(string text, int index)
        => index > 0 && char.IsLowSurrogate(text[index]) && char.IsHighSurrogate(text[index - 1]);

    private static int CodePointLength(string text, int index)
        => char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]) ? 2 : 1;

    // Upstream's GetCharType: a surrogate pair is one code point and one class.
    private static int CharClass(string text, int index)
    {
        if (char.IsLetterOrDigit(text, index) || text[index] is '_' or '+' or '-')
        {
            return WordClass;
        }

        if (char.IsWhiteSpace(text, index))
        {
            return WhitespaceClass;
        }

        return CodePointLength(text, index) == 2 ? char.ConvertToUtf32(text, index) : text[index];
    }
}
