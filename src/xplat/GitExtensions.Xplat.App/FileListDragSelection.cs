using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's drag selection of <c>MultiSelectTreeView</c> (d0384b083) for a file list: dragging from a file selects the
///  rows from the anchor to the row under the pointer, added to the selection before the press when the toggle key (Ctrl,
///  Cmd on macOS) is held, and from the Shift anchor when Shift is held; above or below the list it selects one row further
///  and scrolls, and below the last row it selects to the last row. The list's own click selection stays as it is, and a
///  press on a selected row without a key does not start it, as upstream leaves that drag to drag and drop.
/// </summary>
internal sealed class FileListDragSelection
{
    // Upstream hit tests the row on the list's edge before it takes the row beyond it.
    private const double EdgeInset = 1;

    private readonly ListBox _list;
    private Pending? _pending;
    private Drag? _drag;

    private FileListDragSelection(ListBox list)
    {
        _list = list;

        // Before the list's own selection, which the press changes, and after it.
        list.AddHandler(InputElement.PointerPressedEvent, OnPressing, RoutingStrategies.Tunnel, handledEventsToo: true);
        list.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Bubble, handledEventsToo: true);
        list.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Bubble, handledEventsToo: true);
        list.AddHandler(InputElement.PointerReleasedEvent, (_, _) => End(), RoutingStrategies.Bubble, handledEventsToo: true);
        list.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => End(), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>
    ///  Adds the drag selection to <paramref name="list"/>.
    /// </summary>
    public static void Attach(ListBox list) => _ = new FileListDragSelection(list);

    private void OnPressing(object? sender, PointerPressedEventArgs e)
    {
        End();
        KeyModifiers toggle = Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers
                              ?? KeyModifiers.Control;
        KeyModifiers modifiers = e.KeyModifiers;
        if (!e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed
            || (modifiers & ~(toggle | KeyModifiers.Shift)) != KeyModifiers.None
            || ItemAt(e.GetPosition(_list)) is not { } item
            || (modifiers == KeyModifiers.None && _list.SelectedItems?.Contains(item) == true))
        {
            return;
        }

        _pending = new Pending(item, Toggle: (modifiers & toggle) != KeyModifiers.None,
            Shift: (modifiers & KeyModifiers.Shift) != KeyModifiers.None, Selected(),
            _list.Selection.AnchorIndex is int anchor and >= 0 && anchor < _list.ItemCount ? _list.Items[anchor] : null);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_pending is not { } pending)
        {
            return;
        }

        _pending = null;
        _drag = new Drag(Anchor: pending.Shift ? pending.ShiftAnchor ?? pending.Item : pending.Item,
            Base: pending.Toggle ? pending.SelectedBefore : [], Pressed: pending.Item, PressedSelection: Selected(),
            AutoScroll: _list.AutoScrollToSelectedItem)
        {
            Current = pending.Item,
        };
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_drag is not { } drag)
        {
            return;
        }

        if (!e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed)
        {
            End();
            return;
        }

        Point position = e.GetPosition(_list);
        Size rows = RowsSize();
        double x = Math.Clamp(position.X, 0, Math.Max(0, rows.Width - 1));
        double height = rows.Height;
        bool scroll = true;
        int target;
        if (position.Y < 0)
        {
            target = Index(ItemAt(new Point(x, EdgeInset))) is var top and >= 0 ? Math.Max(0, top - 1) : -1;
        }
        else if (position.Y >= height)
        {
            target = Index(ItemAt(new Point(x, height - 1 - EdgeInset))) is var bottom and >= 0
                ? Math.Min(_list.ItemCount - 1, bottom + 1)
                : -1;
        }
        else
        {
            target = Index(ItemAt(new Point(x, position.Y)));
            scroll = false;
        }

        // Below the last row the drag selects up to the last row.
        if (target < 0 && _list.ItemCount > 0 && _list.ContainerFromIndex(_list.ItemCount - 1) is { } last
            && last.TranslatePoint(new Point(0, last.Bounds.Height), _list) is { } lastBottom && position.Y >= lastBottom.Y)
        {
            target = _list.ItemCount - 1;
        }

        int anchor = Index(drag.Anchor);
        if (target < 0 || anchor < 0 || Equals(_list.Items[target], drag.Current))
        {
            return;
        }

        object? item = _list.Items[target];
        HashSet<object?> selection = Equals(item, drag.Pressed)
            ? [.. drag.PressedSelection]
            : [.. drag.Base, .. Enumerable.Range(Math.Min(anchor, target), Math.Abs(target - anchor) + 1).Select(index => _list.Items[index])];

        // The list would scroll back to its selected row; the drag scrolls to the row under the pointer instead.
        _list.AutoScrollToSelectedItem = false;
        _list.Selection.BeginBatchUpdate();
        try
        {
            _list.Selection.Clear();
            foreach (int index in Enumerable.Range(0, _list.ItemCount).Where(index => selection.Contains(_list.Items[index])))
            {
                _list.Selection.Select(index);
            }

            _list.Selection.AnchorIndex = anchor;
        }
        finally
        {
            _list.Selection.EndBatchUpdate();
        }

        drag.Current = item;
        if (scroll)
        {
            _list.ScrollIntoView(target);
        }
    }

    private void End()
    {
        _pending = null;
        if (_drag is { } drag)
        {
            _list.AutoScrollToSelectedItem = drag.AutoScroll;
            _drag = null;
        }
    }

    // By equality: a refresh fills the list again with equal rows (records) while the button is down.
    private int Index(object? item)
    {
        if (item is null)
        {
            return -1;
        }

        for (int index = 0; index < _list.ItemCount; index++)
        {
            if (Equals(_list.Items[index], item))
            {
                return index;
            }
        }

        return -1;
    }

    // The part of the list that shows rows: its scroll bars, which lie beside them, have no row to hit.
    private Size RowsSize()
        => _list.Scroll is ScrollViewer { Presenter: { } presenter }
           && presenter.TranslatePoint(new Point(presenter.Bounds.Width, presenter.Bounds.Height), _list) is { } corner
            ? new Size(corner.X, corner.Y)
            : _list.Bounds.Size;

    private object? ItemAt(Point point)
        => _list.InputHitTest(point) is Visual visual
           && visual.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } container
           && ReferenceEquals(container.FindAncestorOfType<ListBox>(), _list)
            ? _list.ItemFromContainer(container)
            : null;

    private object?[] Selected() => [.. _list.SelectedItems?.Cast<object?>() ?? []];

    // The press as it was before the list's own selection handled it.
    private sealed record Pending(object Item, bool Toggle, bool Shift, object?[] SelectedBefore, object? ShiftAnchor);

    // The press's anchor, the rows selected before it that stay selected, the pressed row and the selection right after
    // the press, which the drag returns to on the pressed row; and the row the drag is on.
    private sealed record Drag(object Anchor, object?[] Base, object Pressed, object?[] PressedSelection, bool AutoScroll)
    {
        public object? Current { get; set; }
    }
}
