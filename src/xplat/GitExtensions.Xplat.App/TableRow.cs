using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace GitExtensions.Xplat.App;

/// <summary>
///  A row of a table, or its header, with the lines WinForms' <c>DataGridView</c> draws around its cells: one at the right
///  of each column and one under the row. The <c>Border.table</c> around the table (App.axaml) has the other two.
/// </summary>
public sealed class TableRow : Grid
{
    public static readonly StyledProperty<IBrush?> LineBrushProperty =
        AvaloniaProperty.Register<TableRow, IBrush?>(nameof(LineBrush));

    public static readonly StyledProperty<bool> HasRowLineProperty =
        AvaloniaProperty.Register<TableRow, bool>(nameof(HasRowLine), defaultValue: true);

    // A panel's own rendering is sealed, so a child over all columns draws the lines.
    private readonly Lines _lines;

    public TableRow()
    {
        _lines = new Lines(this);
        SetColumnSpan(_lines, int.MaxValue);
        Children.Add(_lines);
    }

    /// <summary>
    ///  The color of the lines.
    /// </summary>
    public IBrush? LineBrush
    {
        get => GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    /// <summary>
    ///  Draws the line under the row; WinForms' <c>ListView</c> has only the columns' lines.
    /// </summary>
    public bool HasRowLine
    {
        get => GetValue(HasRowLineProperty);
        set => SetValue(HasRowLineProperty, value);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Size size = base.ArrangeOverride(arrangeSize);

        // The columns may have moved although the row kept its size.
        _lines.InvalidateVisual();
        return size;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LineBrushProperty)
        {
            _lines.InvalidateVisual();
        }
    }

    private sealed class Lines : Control
    {
        private readonly TableRow _row;

        public Lines(TableRow row)
        {
            _row = row;
            IsHitTestVisible = false;
        }

        public override void Render(DrawingContext context)
        {
            if (_row.LineBrush is not { } brush)
            {
                return;
            }

            if (_row.HasRowLine)
            {
                context.FillRectangle(brush, new Rect(0, Bounds.Height - 1, Bounds.Width, 1));
            }

            double right = 0;

            // The last column ends at the table's own border.
            for (int i = 0; i < _row.ColumnDefinitions.Count - 1; i++)
            {
                double width = _row.ColumnDefinitions[i].ActualWidth;
                right += width;
                if (width > 0)
                {
                    context.FillRectangle(brush, new Rect(Math.Round(right) - 1, 0, 1, Bounds.Height));
                }
            }
        }
    }
}
