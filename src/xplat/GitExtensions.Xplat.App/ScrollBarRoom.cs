using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Keeps a list's rows beside its vertical scroll bar, as WinForms' lists do, where Fluent's bar lies over their end. The
///  rows have the whole width while nothing needs scrolling.
/// </summary>
public static class ScrollBarRoom
{
    /// <summary>
    ///  Whether the list keeps the room.
    /// </summary>
    public static readonly AttachedProperty<bool> IsKeptProperty =
        AvaloniaProperty.RegisterAttached<ListBox, bool>("IsKept", typeof(ScrollBarRoom));

    // The width of WinForms' scroll bar.
    private const double Width = 17;

    static ScrollBarRoom()
    {
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<ListBox>((list, e) =>
        {
            if (e.NameScope.Find<ScrollViewer>("PART_ScrollViewer") is { } viewer)
            {
                viewer.PropertyChanged += (_, change) =>
                {
                    if (change.Property == ScrollViewer.ExtentProperty || change.Property == ScrollViewer.ViewportProperty)
                    {
                        Update(list, viewer);
                    }
                };
            }
        });
    }

    public static bool GetIsKept(ListBox list) => list.GetValue(IsKeptProperty);

    public static void SetIsKept(ListBox list, bool value) => list.SetValue(IsKeptProperty, value);

    private static void Update(ListBox list, ScrollViewer viewer)
    {
        if (GetIsKept(list))
        {
            bool isScrollable = viewer.Extent.Height > viewer.Viewport.Height;
            list.SetCurrentValue(TemplatedControl.PaddingProperty, new Thickness(0, 0, isScrollable ? Width : 0, 0));
        }
    }
}
