using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Keeps the width a file list scrolls sideways over (<see cref="FilePathTrimming.ScrollBarResourceKey"/>). The list
///  creates only the rows in view, so by itself its width, and with it the scroll bar, would change on the way down; upstream's
///  tree knows all its nodes.
/// </summary>
internal sealed class FileListScroll
{
    // A row beside its indent and text: the item's padding, the image and the text's padding (the ListBox.files styles).
    private const double RowChrome = 5 + 16 + 6;

    // Measuring every text would be slow for thousands of files; the widest one is among those with the most characters.
    private const int MeasuredRows = 50;

    // About the width of a character for the font's size, to weigh a text against its indent.
    private const double CharacterShare = 0.5;

    private readonly ListBox _list;
    private IReadOnlyList<(string Text, double Indent)> _longestRows = [];

    public FileListScroll(ListBox list)
    {
        _list = list;
        list.TemplateApplied += (_, _) => Update();
        list.PropertyChanged += (_, change) =>
        {
            if (change.Property == ScrollViewer.HorizontalScrollBarVisibilityProperty
                || change.Property == ItemsControl.ItemCountProperty
                || change.Property == TextElement.FontFamilyProperty
                || change.Property == TextElement.FontSizeProperty
                || change.Property == TextElement.FontWeightProperty
                || change.Property == TextElement.FontStyleProperty)
            {
                Update();
            }
        };
    }

    /// <summary>
    ///  Takes the rows of a new fill of the list.
    /// </summary>
    public void SetRows(IEnumerable<(string Text, double Indent)> rows)
    {
        double characterWidth = TextElement.GetFontSize(_list) * CharacterShare;
        _longestRows =
        [
            .. rows.OrderByDescending(row => (row.Text.Length * characterWidth) + row.Indent).Take(MeasuredRows)
        ];
        Update();
    }

    /// <summary>
    ///  Upstream's <c>ScrollLeftMost</c>.
    /// </summary>
    public void ScrollLeftMost()
    {
        if (_list.Scroll is { } scroll)
        {
            scroll.Offset = scroll.Offset.WithX(0);
        }
    }

    private void Update()
    {
        if (_list.Presenter is not { } presenter)
        {
            return;
        }

        // Without the scroll bar a row has the list's width, which its text is shortened to.
        bool scrolls = ScrollViewer.GetHorizontalScrollBarVisibility(_list) != ScrollBarVisibility.Disabled;
        presenter.MinWidth = scrolls && _list.ItemCount > 0 && _longestRows.Count > 0 ? _longestRows.Max(Width) : 0;
    }

    private double Width((string Text, double Indent) row)
    {
        Typeface typeface = new(TextElement.GetFontFamily(_list), TextElement.GetFontStyle(_list),
            TextElement.GetFontWeight(_list));
        FormattedText text = new(row.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface,
            TextElement.GetFontSize(_list), foreground: null);
        return Math.Ceiling(row.Indent + RowChrome + text.WidthIncludingTrailingWhitespace);
    }
}
