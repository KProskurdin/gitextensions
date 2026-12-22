using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The space before a tree node's image with WinForms' dotted lines (<c>TreeView.ShowLines</c> and <c>ShowRootLines</c>),
///  part of the node's template (TreeTheme.axaml).
/// </summary>
public sealed class TreeLines : Control
{
    /// <summary>
    ///  WinForms' <c>TreeView.Indent</c> of the tree: the width of a level.
    /// </summary>
    public static readonly AttachedProperty<double> IndentProperty =
        AvaloniaProperty.RegisterAttached<TreeLines, Control, double>("Indent", defaultValue: 18, inherits: true);

    private const double ImageLeft = 20;
    private const double LineLeft = 9;
    private const double ExpanderHalf = 6;

    // The dots of the lines, one pixel on and one off at 100 %.
    private static readonly DashStyle _dots = new([1, 1], 0);

    private readonly List<ItemsControl> _parents = [];

    static TreeLines()
    {
        AffectsMeasure<TreeLines>(IndentProperty);
    }

    public static double GetIndent(Control control) => control.GetValue(IndentProperty);

    public static void SetIndent(Control control, double value) => control.SetValue(IndentProperty, value);

    public override void Render(DrawingContext context)
    {
        if (TemplatedParent is not TreeViewItem item)
        {
            return;
        }

        IBrush brush = this.TryFindResource(ThemeApplier.TreeLineKey, out object? resource) && resource is IBrush themed
            ? themed
            : Brushes.Gray;
        Pen pen = new(brush, 1, _dots);
        double middle = Math.Floor(Bounds.Height / 2) + 0.5;
        double gap = item.ItemCount > 0 ? ExpanderHalf : 0;
        double x = Bounds.Width - ImageLeft + LineLeft + 0.5;
        bool isFirstRoot = item.Parent is TreeView && !HasSibling(item, -1);
        if (!isFirstRoot)
        {
            context.DrawLine(pen, new Point(x, 0), new Point(x, middle - gap));
        }

        if (HasSibling(item, 1))
        {
            context.DrawLine(pen, new Point(x, middle + gap), new Point(x, Bounds.Height));
        }

        context.DrawLine(pen, new Point(x + gap, middle), new Point(Bounds.Width, middle));
        for (TreeViewItem? above = item.Parent as TreeViewItem; above is not null; above = above.Parent as TreeViewItem)
        {
            x -= GetIndent(this);
            if (HasSibling(above, 1))
            {
                context.DrawLine(pen, new Point(x, 0), new Point(x, Bounds.Height));
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize)
        => new(ImageLeft + (((TemplatedParent as TreeViewItem)?.Level ?? 0) * GetIndent(this)), 0);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // A node added or removed beside this one or a node above it changes the lines.
        for (StyledElement? parent = TemplatedParent as TreeViewItem; parent is TreeViewItem item; parent = item.Parent)
        {
            if (item.Parent is ItemsControl items)
            {
                items.Items.CollectionChanged += OnSiblingsChanged;
                _parents.Add(items);
            }
        }

        if (TemplatedParent is TreeViewItem own)
        {
            own.Items.CollectionChanged += OnSiblingsChanged;
            _parents.Add(own);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        foreach (ItemsControl parent in _parents)
        {
            parent.Items.CollectionChanged -= OnSiblingsChanged;
        }

        _parents.Clear();
    }

    private static bool HasSibling(TreeViewItem item, int offset)
        => item.Parent is ItemsControl parent && parent.IndexFromContainer(item) + offset is int index
            && index >= 0 && index < parent.ItemCount;

    private void OnSiblingsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();
}
