using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The picture and text of a button as WinForms' <c>Button</c> draws them (<c>ImageAlign</c> to the left, the text in the
///  middle): the first child at the left edge, the others centered in the button, but never over the picture.
/// </summary>
public class IconTextPanel : Panel
{
    private const double Spacing = 4;

    /// <summary>
    ///  WinForms' <c>TextImageRelation.ImageBeforeText</c>: the picture beside the text, both in the middle.
    /// </summary>
    public static readonly StyledProperty<bool> ImageBeforeTextProperty =
        AvaloniaProperty.Register<IconTextPanel, bool>(nameof(ImageBeforeText));

    public bool ImageBeforeText
    {
        get => GetValue(ImageBeforeTextProperty);
        set => SetValue(ImageBeforeTextProperty, value);
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        if (this.GetLogicalParent() is Button button)
        {
            // The buttons center their content; this one needs the whole width.
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = 0;
        double height = 0;
        foreach (Control child in Children)
        {
            child.Measure(new Size(Math.Max(0, availableSize.Width - width), availableSize.Height));
            if (child.IsVisible)
            {
                width += child.DesiredSize.Width + (width > 0 ? Spacing : 0);
                height = Math.Max(height, child.DesiredSize.Height);
            }
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double textWidth = Children.Skip(1).Sum(child => child.DesiredSize.Width);
        double left = ImageBeforeText && Children.Count > 0
            ? Math.Max(0, (finalSize.Width - textWidth - Spacing - Children[0].DesiredSize.Width) / 2)
            : 0;
        for (int i = 0; i < Children.Count; i++)
        {
            Control child = Children[i];
            if (i == 1)
            {
                double afterPicture = left > 0 ? left + Spacing : 0;
                left = ImageBeforeText ? afterPicture : Math.Max(afterPicture, (finalSize.Width - textWidth) / 2);
            }

            child.Arrange(new Rect(left, 0, child.DesiredSize.Width, finalSize.Height));
            left += child.DesiredSize.Width;
        }

        return finalSize;
    }
}
