using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The line numbers of upstream's editor in a text editor: gray, the caret's line bold and dark, without AvaloniaEdit's
///  dotted line beside them, and upstream's line height.
/// </summary>
public sealed class EditorLineNumbers : LineNumberMargin
{
    /// <summary>
    ///  Shows these line numbers in the editor it is set on.
    /// </summary>
    public static readonly AttachedProperty<bool> IsShownProperty =
        AvaloniaProperty.RegisterAttached<EditorLineNumbers, TextEditor, bool>("IsShown");

    private const double RightMargin = 3;

    static EditorLineNumbers()
    {
        IsShownProperty.Changed.AddClassHandler<TextEditor>((editor, e) =>
        {
            if (e.NewValue is true && !editor.TextArea.LeftMargins.OfType<EditorLineNumbers>().Any())
            {
                editor.Options.LineHeightFactor = DiffTextView.LineHeightFactor;
                editor.TextArea.LeftMargins.Insert(0, new EditorLineNumbers { Margin = new Thickness(0, 0, RightMargin, 0) });
            }
        });
    }

    public static bool GetIsShown(TextEditor editor) => editor.GetValue(IsShownProperty);

    public static void SetIsShown(TextEditor editor, bool value) => editor.SetValue(IsShownProperty, value);

    public override void Render(DrawingContext context)
    {
        if (TextView is not { VisualLinesValid: true } view)
        {
            return;
        }

        IBrush foreground = GetValue(TextElement.ForegroundProperty) ?? Brushes.Gray;
        FontFamily family = GetValue(TextElement.FontFamilyProperty);
        FontStyle style = GetValue(TextElement.FontStyleProperty);
        Typeface normal = new(family, style, GetValue(TextElement.FontWeightProperty));
        Typeface current = new(family, style, FontWeight.Bold);
        int currentLine = TextArea?.Caret.Line ?? 0;
        foreach (VisualLine line in view.VisualLines)
        {
            int number = line.FirstDocumentLine.LineNumber;
            bool isCurrent = number == currentLine;
            FormattedText text = new(number.ToString(CultureInfo.CurrentCulture), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, isCurrent ? current : normal, GetValue(TextElement.FontSizeProperty), foreground);
            double y = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.TextTop) - view.VerticalOffset;
            using (context.PushOpacity(isCurrent ? 1 : DiffTextView.NumberOpacity))
            {
                context.DrawText(text, new Point(Bounds.Width - text.Width, y));
            }
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TextArea is { } area)
        {
            area.Caret.PositionChanged += OnCaretMoved;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (TextArea is { } area)
        {
            area.Caret.PositionChanged -= OnCaretMoved;
        }
    }

    private void OnCaretMoved(object? sender, EventArgs e) => InvalidateVisual();
}
