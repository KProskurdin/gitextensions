using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace GitExtensions.Xplat.App;

/// <summary>
///  A row of a list of files with WinForms' tree lines (<c>TreeView.ShowLines</c>, no root lines), drawn in the row's indent:
///  from the image of the node above down to the row's own, and past it to the next node of the same parent.
/// </summary>
public sealed class FileRowPanel : DockPanel
{
    /// <summary>
    ///  For each level from the top one down to the row's own, whether another node of the same parent follows below; empty for
    ///  a row without a node above it.
    /// </summary>
    public static readonly StyledProperty<IReadOnlyList<bool>?> LinesProperty =
        AvaloniaProperty.Register<FileRowPanel, IReadOnlyList<bool>?>(nameof(Lines));

    /// <summary>
    ///  The highlight behind the image of a selected row; the text has its own.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ImageBackgroundProperty =
        AvaloniaProperty.Register<FileRowPanel, IBrush?>(nameof(ImageBackground));

    private const double ImageCenter = 8;
    private const double ImageWidth = 16;

    // The dots of the lines, one pixel on and one off at 100 %.
    private static readonly DashStyle _dots = new([1, 1], 0);

    private readonly LinesView _lines;

    public FileRowPanel()
    {
        // A click between the image and the text is the row's too.
        Background = Brushes.Transparent;
        _lines = new LinesView(this) { Width = 0, IsHitTestVisible = false };
        SetDock(_lines, Dock.Left);
        Children.Add(_lines);
    }

    public IReadOnlyList<bool>? Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    public IBrush? ImageBackground
    {
        get => GetValue(ImageBackgroundProperty);
        set => SetValue(ImageBackgroundProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LinesProperty || change.Property == ImageBackgroundProperty)
        {
            _lines.InvalidateVisual();
        }
    }

    // A panel cannot draw, so a part without a width does, to its left.
    private sealed class LinesView(FileRowPanel row) : Control
    {
        public override void Render(DrawingContext context)
        {
            if (row.ImageBackground is { } background)
            {
                context.FillRectangle(background, new Rect(0, 0, ImageWidth, Bounds.Height));
            }

            if (row.Lines is not { Count: > 0 } lines)
            {
                return;
            }

            IBrush brush = this.TryFindResource(ThemeApplier.TreeLineKey, out object? resource) && resource is IBrush themed
                ? themed
                : Brushes.Gray;
            Pen pen = new(brush, 1, _dots);
            double middle = Math.Floor(Bounds.Height / 2) + 0.5;
            for (int level = 0; level < lines.Count; level++)
            {
                bool isOwn = level == lines.Count - 1;
                if (!isOwn && !lines[level])
                {
                    continue;
                }

                double x = ((level - lines.Count) * FileRows.IndentPerLevel) + ImageCenter + 0.5;
                context.DrawLine(pen, new Point(x, 0), new Point(x, lines[level] ? Bounds.Height : middle));
                if (isOwn)
                {
                    context.DrawLine(pen, new Point(x, middle), new Point(0, middle));
                }
            }
        }
    }
}
