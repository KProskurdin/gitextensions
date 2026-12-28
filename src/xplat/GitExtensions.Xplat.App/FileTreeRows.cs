using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using GitCommands;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>FileStatusList</c> tree in a list box (core <see cref="FileStatusTree"/>): the folder and the extension
///  or status group nodes as rows with an expander that a click on it or a double-click on the row collapses or expands
///  (all expanded at first, as upstream's <c>ExpandAll</c>), the files below them indented and named below their folder
///  (set on each file's container, <see cref="FileRows"/>). A selected node stays selected when the list is filled again.
///  Shared by the browse window's Diff tab, FormDiff, FormStash and the commit window's lists.
/// </summary>
internal sealed class FileTreeRows<T>
    where T : class
{
    // Upstream's 8 pixels of spacing and the picture.
    private const double TopImageRight = 24;

    private readonly ListBox _list;
    private readonly IAppPreferences _preferences;
    private readonly Func<T, string> _path;
    private readonly Func<T, string> _image;
    private readonly Func<T, ChangeKind> _kind;
    private readonly Action _refresh;
    private readonly Func<T, string?>? _oldPath;
    private readonly Func<T, string?>? _textSuffix;

    private readonly FileListScroll _scroll;

    // Whether the list is filled again for a collapsed or expanded node only.
    private bool _isRefilling;

    // The folder and group nodes the user collapsed.
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);

    // The text and depth of each shown file.
    private readonly Dictionary<object, (string Text, IReadOnlyList<bool> Lines)> _fileRows =
        new(ReferenceEqualityComparer.Instance);

    // The nodes selected when the fill started.
    private HashSet<string> _selectedNodes = new(StringComparer.Ordinal);

    /// <param name="refresh">Fills the list again after a node was collapsed or expanded.</param>
    /// <param name="oldPath">A renamed or copied file's old path, shown after its name.</param>
    /// <param name="textSuffix">What follows a file's whole text, as a submodule's added and removed commits.</param>
    public FileTreeRows(ListBox list, IAppPreferences preferences, Func<T, string> path, Func<T, string> image,
        Func<T, ChangeKind> kind, Action refresh, Func<T, string?>? oldPath = null, Func<T, string?>? textSuffix = null)
    {
        _oldPath = oldPath;
        _textSuffix = textSuffix;
        _list = list;
        _preferences = preferences;
        _path = path;
        _image = image;
        _kind = kind;
        _refresh = refresh;
        list.Classes.Add("files");
        _scroll = new FileListScroll(list);

        // Upstream's tree selects a node on a click and expands or collapses it on its glyph, on the picture of a top node,
        // which has no glyph (MultiSelectTreeView.ShallHandleRootIconClick), or on a double-click.
        list.AddHandler(InputElement.TappedEvent, (_, e) =>
        {
            if (RowOf(e.Source) is { } row && (row.HasExpander ? IsExpander(e.Source) : IsPlainClickOnImage(e)))
            {
                Toggle(row);
            }
        }, handledEventsToo: true);
        list.AddHandler(InputElement.DoubleTappedEvent, (_, e) =>
        {
            if (!IsExpander(e.Source) && RowOf(e.Source) is { } row)
            {
                Toggle(row);
            }
        }, handledEventsToo: true);
        list.ContainerPrepared += (_, e) =>
        {
            if (e.Container.DataContext is { } item
                && _fileRows.TryGetValue(item, out (string Text, IReadOnlyList<bool> Lines) row))
            {
                T? file = item as T;
                string text = TextWithOldPath(file, row.Text);
                FileRows.SetText(e.Container, text + SuffixOf(file));
                FileRows.SetOldText(e.Container, text.Length > row.Text.Length ? text[row.Text.Length..].Trim() : null);
                FileRows.SetIndent(e.Container, FileRows.IndentOf(row.Lines.Count));
                FileRows.SetLines(e.Container, row.Lines);
            }
            else
            {
                // A container the list reuses for another kind of row.
                e.Container.ClearValue(FileRows.TextProperty);
                e.Container.ClearValue(FileRows.OldTextProperty);
                e.Container.ClearValue(FileRows.IndentProperty);
                e.Container.ClearValue(FileRows.LinesProperty);
            }
        };
    }

    /// <summary>
    ///  Forgets the collapsed nodes, for a new set of files.
    /// </summary>
    public void Reset() => _collapsed.Clear();

    /// <summary>
    ///  Expands the nodes with <paramref name="keys"/> at the next fill.
    /// </summary>
    public void Expand(IEnumerable<string> keys) => _collapsed.ExceptWith(keys);

    /// <summary>
    ///  Makes the shown rows of <paramref name="files"/> the list's selection.
    /// </summary>
    public void Select(IEnumerable<object> files)
    {
        if (_list.SelectedItems is not { } selected)
        {
            return;
        }

        HashSet<object> wanted = new(files, ReferenceEqualityComparer.Instance);
        selected.Clear();
        foreach (object file in _list.Items.OfType<T>().Where(wanted.Contains))
        {
            selected.Add(file);
        }
    }

    /// <summary>
    ///  Starts a new fill of the list: the selected nodes are noted, to be selected again by <see cref="EndFill"/>.
    /// </summary>
    public void BeginFill()
    {
        _fileRows.Clear();
        _selectedNodes = new HashSet<string>(
            _list.SelectedItems?.OfType<IFileListNode>().Select(node => node.SelectionKey) ?? [], StringComparer.Ordinal);
    }

    /// <summary>
    ///  Fills the list again after a node was collapsed or expanded, which leaves it scrolled sideways as it is.
    /// </summary>
    public void Refill()
    {
        _isRefilling = true;
        try
        {
            _refresh();
        }
        finally
        {
            _isRefilling = false;
        }
    }

    /// <summary>
    ///  Ends a fill after the list shows its new rows: it is scrolled to the left, as upstream's, and the nodes selected
    ///  before are selected again.
    /// </summary>
    public void EndFill()
    {
        _scroll.SetRows(_list.Items.OfType<object>().Select(WidthPartsOf));
        if (!_isRefilling)
        {
            _scroll.ScrollLeftMost();
        }

        if (_selectedNodes.Count == 0 || _list.SelectedItems is not { } selected)
        {
            return;
        }

        foreach (IFileListNode node in _list.Items.OfType<IFileListNode>()
                     .Where(node => _selectedNodes.Contains(node.SelectionKey)))
        {
            selected.Add(node);
        }
    }

    /// <summary>
    ///  Upstream's tree items for the list (<c>FileStatusList.TreeContextMenu.cs</c>) outside file tree mode: select all,
    ///  collapse all and expand all for the selected nodes; no "Collapse root folders".
    /// </summary>
    /// <param name="setExpanded">Collapses or expands a selected node that is not a <see cref="FileTreeRow"/> (a diff
    /// group's).</param>
    public FileListTree MenuTree(Action<IFileListNode, bool>? setExpanded = null)
    {
        return new FileListTree(
            HasSubnodes: () => SelectedNodes().Count > 0,
            SelectAll: SelectAll,
            CollapseAll: () => SetExpanded(SelectedNodes(), false),
            ExpandAll: () => SetExpanded(SelectedNodes(), true),
            AnyRootExpanded: () => false,
            CollapseRootFolders: () => { });

        // Upstream's SelectAll_Click: the selected nodes expanded all the way down, and only the files below them selected.
        void SelectAll()
        {
            List<IFileListNode> nodes = SelectedNodes();
            List<object> files = [.. nodes.SelectMany(node => node.Files)];
            SetExpanded(nodes, true);
            Select(files);
        }

        void SetExpanded(IReadOnlyList<IFileListNode> nodes, bool expanded)
        {
            foreach (IFileListNode node in nodes)
            {
                foreach (string key in node.NodeKeys)
                {
                    if (expanded)
                    {
                        _collapsed.Remove(key);
                    }
                    else
                    {
                        _collapsed.Add(key);
                    }
                }

                if (node is not FileTreeRow)
                {
                    setExpanded?.Invoke(node, expanded);
                }
            }

            Refill();
        }
    }

    /// <summary>
    ///  The keys of the folder and group nodes <paramref name="files"/> would show below <paramref name="keyPrefix"/>.
    /// </summary>
    public IReadOnlyList<string> NodeKeys(IReadOnlyList<T> files, string keyPrefix)
        => [.. Tree(files).SelectMany(node => node.NodeKeys()).Select(key => keyPrefix + key)];

    private List<IFileListNode> SelectedNodes() => [.. _list.SelectedItems?.OfType<IFileListNode>() ?? []];

    private void Toggle(FileTreeRow row)
    {
        if (!_collapsed.Remove(row.Key))
        {
            _collapsed.Add(row.Key);
        }

        Refill();
    }

    // A row's text and indent; a row without a place in the tree (a stash group's header) shows its own text.
    private (string Text, double Indent) WidthPartsOf(object item) => item switch
    {
        FileTreeRow node => (node.Text, node.Indent.Left),
        DiffGroupHeader header => (header.Text, 0),
        T file when _fileRows.TryGetValue(file, out (string Text, IReadOnlyList<bool> Lines) row)
            => (TextWithOldPath(file, row.Text) + SuffixOf(file), FileRows.IndentOf(row.Lines.Count).Left),
        T file => (_path(file), 0),
        _ => ("", 0),
    };

    private string TextWithOldPath(T? file, string text)
        => file is not null && _oldPath?.Invoke(file) is { } oldPath
            ? FilePathDisplay.Text(text, oldPath, _preferences.TruncatePathMethod)
            : text;

    private string? SuffixOf(T? file) => file is null ? null : _textSuffix?.Invoke(file);

    private static FileTreeRow? RowOf(object? source)
        => (source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as FileTreeRow;

    /// <summary>
    ///  True for a click on a top node's picture, or left of it, without a modifier key.
    /// </summary>
    public static bool IsPlainClickOnImage(TappedEventArgs e)
        => e.KeyModifiers == KeyModifiers.None
            && (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } row
            && e.GetPosition(row).X <= TopImageRight;

    private static bool IsExpander(object? source)
        => (source as Visual)?.FindAncestorOfType<ExpanderArrow>(includeSelf: true) is not null;

    private IReadOnlyList<FileStatusTreeNode<T>> Tree(IReadOnlyList<T> files)
        => FileStatusTree.Build(files, _preferences.DiffListSorting, _preferences.FileStatusMergeSingleItemWithFolder,
            _preferences.FileStatusShowGroupNodesInFlatList, _path, _image, _kind);

    /// <summary>
    ///  Adds the rows of <paramref name="files"/> at <paramref name="depth"/>, their nodes' keys after
    ///  <paramref name="keyPrefix"/> (a diff group's).
    /// </summary>
    public void Add(List<object> items, IReadOnlyList<T> files, int depth, string keyPrefix)
        => AddNodes(items, Tree(files), depth > 0 ? [] : null, keyPrefix);

    /// <summary>
    ///  Adds an item that is no file path (upstream's range diff item) as a row of its own, out of the tree.
    /// </summary>
    public void AddRow(List<object> items, T file, string text)
    {
        items.Add(file);
        _fileRows[file] = (text, []);
    }

    /// <summary>
    ///  Upstream's <c>CollapseGroups_Click</c> for the extension and status groups among <paramref name="rows"/>; false
    ///  when none was expanded.
    /// </summary>
    public bool CollapseGroups(IEnumerable<object> rows)
    {
        bool collapsed = false;
        foreach (FileTreeRow row in rows.OfType<FileTreeRow>().Where(row => row.IsGroup && row.IsExpanded))
        {
            _collapsed.Add(row.Key);
            collapsed = true;
        }

        return collapsed;
    }

    // The lines of the node above; null for nodes without one (see FileRowPanel.Lines).
    private void AddNodes(List<object> items, IReadOnlyList<FileStatusTreeNode<T>> nodes, IReadOnlyList<bool>? parentLines,
        string keyPrefix)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            FileStatusTreeNode<T> node = nodes[i];
            IReadOnlyList<bool> lines = parentLines is null ? [] : [.. parentLines, i < nodes.Count - 1];
            if (node.File is { } file)
            {
                items.Add(file);
                _fileRows[file] = (node.Text, lines);
                continue;
            }

            string key = keyPrefix + node.Key;
            bool expanded = !_collapsed.Contains(key);
            items.Add(new FileTreeRow(node.Text, node.Image, key, expanded, FileRows.IndentOf(lines.Count),
                node.Kind == FileStatusTreeNodeKind.Group)
            {
                Lines = lines,
                Folder = node.FolderPath,
                Files = [.. node.Files()],
                NodeKeys = [.. node.NodeKeys().Select(nodeKey => keyPrefix + nodeKey)]
            });
            if (expanded)
            {
                AddNodes(items, node.Children, lines, keyPrefix);
            }
        }
    }
}

/// <summary>
///  A node of upstream's <c>FileStatusList</c> tree with nodes below it, as the file list menu takes it when it is the only
///  one selected (upstream's <c>SelectedFolder</c> and <c>SelectedItems</c>).
/// </summary>
internal interface IFileListNode
{
    /// <summary>
    ///  A folder node's path; "" for a group node (upstream takes a node not tagged with a path as the root folder).
    /// </summary>
    string Folder { get; }

    /// <summary>
    ///  The files at or below the node, also those of its collapsed nodes.
    /// </summary>
    IReadOnlyList<object> Files { get; }

    /// <summary>
    ///  The collapse keys of the node and of the nodes below it.
    /// </summary>
    IReadOnlyList<string> NodeKeys { get; }

    /// <summary>
    ///  Names the node across a fill of the list.
    /// </summary>
    string SelectionKey { get; }
}

/// <summary>
///  The selected node of a file list shown as a tree.
/// </summary>
internal static class FileListNodes
{
    /// <summary>
    ///  Upstream FileStatusList's <c>SelectNextVisibleItem</c> and <c>SelectPreviousVisibleItem</c>, as continuous scroll
    ///  uses them: the next or previous shown file becomes the only one selected (the same one at the list's end), the
    ///  first file when none is selected.
    /// </summary>
    public static void SelectNeighbourFile(ListBox list, bool next, Func<object, bool> isFile)
    {
        List<object> items = [.. list.Items.OfType<object>()];
        int current = list.SelectedItem is { } selected ? items.IndexOf(selected) : -1;
        object? target = current < 0
            ? items.FirstOrDefault(isFile)
            : next
                ? items.Skip(current + 1).FirstOrDefault(isFile)
                : items.Take(current).LastOrDefault(isFile);
        if (target is null)
        {
            return;
        }

        list.SelectedItem = target;
        list.ScrollIntoView(target);
    }

    /// <summary>
    ///  Upstream FileStatusList's <c>SelectNextItem</c>: the shown file after (or before) the selected one becomes the only
    ///  one selected, around at the ends with <paramref name="loop"/>; the first or last file without a selection. The
    ///  selected file, or null when there is none to select.
    /// </summary>
    public static object? SelectNextFile(ListBox list, bool backward, bool loop, Func<object, bool> isFile)
    {
        List<object> files = [.. list.Items.OfType<object>().Where(isFile)];
        if (files.Count == 0)
        {
            return null;
        }

        int current = list.SelectedItem is { } selected ? files.IndexOf(selected) : -1;
        int next = current < 0
            ? backward ? files.Count - 1 : 0
            : current + (backward ? -1 : 1);
        if (next < 0 || next >= files.Count)
        {
            if (!loop)
            {
                return list.SelectedItem;
            }

            next = backward ? files.Count - 1 : 0;
        }

        list.SelectedItem = files[next];
        list.ScrollIntoView(files[next]);
        return files[next];
    }

    /// <summary>
    ///  The selection when it is a single folder or group node, as upstream's <c>SelectedFolder</c>; else null.
    /// </summary>
    public static IFileListNode? SelectedNode(ListBox list)
        => list.SelectedItems is { Count: 1 } selected && selected[0] is IFileListNode node ? node : null;
}

/// <summary>
///  A folder node, or a group node of the extension or status grouping, of upstream's <c>FileStatusList</c> tree.
/// </summary>
public sealed class FileTreeRow(string text, string image, string key, bool isExpanded, Thickness indent, bool isGroup)
    : IFileListNode
{
    public string Text { get; } = text;

    public string Image { get; } = image;

    public string Key { get; } = key;

    public bool IsExpanded { get; } = isExpanded;

    public Thickness Indent { get; } = indent;

    /// <summary>
    ///  The tree lines before the node (<see cref="FileRowPanel.Lines"/>).
    /// </summary>
    public IReadOnlyList<bool> Lines { get; init; } = [];

    /// <summary>
    ///  Upstream's tree has no expander before its top nodes (<c>ShowRootLines</c> is off); a double-click toggles them.
    /// </summary>
    public bool HasExpander => Lines.Count > 0;

    /// <summary>
    ///  An extension or status group (collapsed by upstream's collapse button), not a folder.
    /// </summary>
    public bool IsGroup { get; } = isGroup;

    /// <summary>
    ///  A folder's path; "" for a group.
    /// </summary>
    public string Folder { get; init; } = "";

    IReadOnlyList<object> IFileListNode.Files => Files;

    internal IReadOnlyList<object> Files { get; init; } = [];

    IReadOnlyList<string> IFileListNode.NodeKeys => NodeKeys;

    internal IReadOnlyList<string> NodeKeys { get; init; } = [];

    string IFileListNode.SelectionKey => "node\n" + Key;
}

/// <summary>
///  The text and indent of a file's row in a tree of files, set on its container for its template to read.
/// </summary>
public static class FileRows
{
    public static readonly AttachedProperty<string?> TextProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Text", typeof(FileRows));

    public static readonly AttachedProperty<Thickness> IndentProperty =
        AvaloniaProperty.RegisterAttached<Control, Thickness>("Indent", typeof(FileRows));

    public static readonly AttachedProperty<string?> OldTextProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("OldText", typeof(FileRows));

    public static readonly AttachedProperty<IReadOnlyList<bool>?> LinesProperty =
        AvaloniaProperty.RegisterAttached<Control, IReadOnlyList<bool>?>("Lines", typeof(FileRows));

    /// <summary>
    ///  Upstream's tree indents each level by about a node's image.
    /// </summary>
    public static double IndentPerLevel => 16;

    public static string? GetText(Control control) => control.GetValue(TextProperty);

    public static void SetText(Control control, string? value) => control.SetValue(TextProperty, value);

    /// <summary>
    ///  The part of the text upstream grays: a renamed file's old name.
    /// </summary>
    public static string? GetOldText(Control control) => control.GetValue(OldTextProperty);

    public static void SetOldText(Control control, string? value) => control.SetValue(OldTextProperty, value);

    public static IReadOnlyList<bool>? GetLines(Control control) => control.GetValue(LinesProperty);

    public static void SetLines(Control control, IReadOnlyList<bool>? value) => control.SetValue(LinesProperty, value);

    public static Thickness GetIndent(Control control) => control.GetValue(IndentProperty);

    public static void SetIndent(Control control, Thickness value) => control.SetValue(IndentProperty, value);

    /// <summary>
    ///  The indent of a row at <paramref name="depth"/> in the tree.
    /// </summary>
    public static Thickness IndentOf(int depth) => new(depth * IndentPerLevel, 0, 0, 0);
}
