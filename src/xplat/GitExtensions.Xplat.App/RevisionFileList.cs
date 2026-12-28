using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Ui;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>FileStatusList</c> for the files of a commit or of a diff between two revisions (the browse window's Diff
///  tab, FormDiff): the group-by buttons (upstream's <c>DiffListSortType</c>, shared with the commit window's lists), the
///  regular expression filter (an invalid one shows its error as a tooltip and filters nothing) and the NoFiles text while
///  a loaded list shows no file. The files are upstream's tree (<see cref="FileTreeRows{T}"/>) below the diff groups'
///  nodes (<see cref="DiffGroupHeader"/>); upstream's tree button switches to the flat variant. The selected files stay
///  selected when the list is grouped or filtered again.
/// </summary>
internal sealed class RevisionFileList<T>
    where T : class
{
    // Upstream's texts.
    public const string NoChanges = "No changes";

    // Upstream's icons of the BASE groups (FileStatusDiffCalculator).
    private const string DiffAIcon = "DiffA";
    private const string DiffBIcon = "DiffB";

    private readonly ListBox _list;
    private readonly FileFilterBox _filter;
    private readonly Func<T, string?>? _oldPath;
    private readonly TextBlock _noFiles;
    private readonly IAppPreferences _preferences;
    private readonly Func<T, string> _path;
    private readonly Func<T, DiffGroup?>? _groupOf;
    private readonly Func<T, DiffBranchStatus> _diffStatus;
    private readonly FileTreeRows<T> _tree;
    private readonly Dictionary<DiffGroup, bool> _expanded = new(ReferenceEqualityComparer.Instance);
    private readonly bool _groupByRevision;
    private IReadOnlyList<T>? _files;

    /// <param name="groupOf">The diff group a file is listed in; with files of several groups the list shows upstream's
    ///  group nodes (<see cref="DiffGroupHeader"/>).</param>
    /// <param name="toolbar">Upstream's toolbar over the list, bound to <see cref="Toolbar"/>.</param>
    /// <param name="diffStatus">Upstream's <c>DiffStatus</c> of a file in a BASE group, for its image and the toolbar's
    ///  diff status filter.</param>
    /// <param name="oldPath">A file's path before a rename, which the filter also matches.</param>
    /// <param name="groupByRevision">Upstream's <c>GroupByRevision</c>: the group node is shown also for one diff group
    ///  that has files, as the browse window's Diff tab shows "(1) Diff with A ...".</param>
    /// <param name="textSuffix">Upstream's <c>AppendItemSubmoduleStatus</c>: how many commits a submodule moved, after its
    ///  name.</param>
    public RevisionFileList(ListBox list, FileFilterBox filter, Panel toolbar, TextBlock noFiles,
        IAppPreferences preferences, Func<T, string> path, Func<T, string> status, Func<T, DiffGroup?>? groupOf = null,
        Func<T, DiffBranchStatus>? diffStatus = null, Func<T, string?>? oldPath = null, bool groupByRevision = false,
        Func<T, string?>? textSuffix = null)
    {
        _groupOf = groupOf;
        _groupByRevision = groupByRevision;
        _diffStatus = diffStatus ?? (_ => DiffBranchStatus.Unknown);
        _list = list;
        _filter = filter;
        _oldPath = oldPath;
        _noFiles = noFiles;
        _preferences = preferences;
        _path = path;
        _tree = new FileTreeRows<T>(list, preferences, path,
            file => FileStatusList.ImageForStatus(status(file), _diffStatus(file)),
            file => FileStatusList.KindOf(status(file)), Show, oldPath, textSuffix);
        Toolbar = new FileListToolbarViewModel(preferences);
        FileListToolbar.Bind(toolbar, Toolbar);
        Toolbar.Changed += (_, _) => Show();
        Toolbar.CollapseGroupsRequested += (_, _) => CollapseGroups();
        _noFiles.Text = UpstreamTranslation.ByText(NoChanges);
        _noFiles.IsVisible = false;
        _filter.FilterChanged += (_, _) => Show();

        // Upstream's diff group nodes expand and collapse on a click on their picture or on a double-click.
        _list.AddHandler(InputElement.TappedEvent, (_, e) =>
        {
            if (FileTreeRows<T>.IsPlainClickOnImage(e) && HeaderOf(e.Source) is { } header)
            {
                Toggle(header);
            }
        }, handledEventsToo: true);
        _list.AddHandler(InputElement.DoubleTappedEvent, (_, e) =>
        {
            if (HeaderOf(e.Source) is { } header)
            {
                Toggle(header);
            }
        }, handledEventsToo: true);
        MenuTree = _tree.MenuTree((node, expanded) =>
        {
            if (node is DiffGroupHeader header)
            {
                _expanded[header.Group] = expanded;
            }
        });
        return;

        static DiffGroupHeader? HeaderOf(object? source)
            => (source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as DiffGroupHeader;

        void Toggle(DiffGroupHeader header)
        {
            _expanded[header.Group] = !header.IsExpanded;
            _tree.Refill();
        }
    }

    /// <summary>
    ///  Upstream's tree items of the list's menu, for its folder, group and diff group nodes.
    /// </summary>
    public FileListTree MenuTree { get; }

    /// <summary>
    ///  The toolbar's grouping, diff status filter and collapse button.
    /// </summary>
    public FileListToolbarViewModel Toolbar { get; }

    /// <summary>
    ///  The paths upstream's <c>SetDiffsAsync</c> looks for in new files, the most wanted first, before it selects the first
    ///  file; only the first group's files count.
    /// </summary>
    public Func<IReadOnlyList<string?>> Preferred { get; init; } = () => [];

    /// <summary>
    ///  The files to list; null while they are being read (the list is empty, without the NoFiles text).
    /// </summary>
    public IReadOnlyList<T>? Files
    {
        get => _files;
        set
        {
            _files = value;
            _expanded.Clear();
            _tree.Reset();
            Show();

            // Upstream's SelectFirstItemOnSetItems: new files select the first shown one unless the selection was kept, so
            // its diff shows at once (not on a filter change, which keeps what it can).
            if (value is not null && _list.SelectedItem is null && _list.ItemsSource is IEnumerable<object> items
                && items.OfType<T>().ToList() is [{ } first, ..] files)
            {
                DiffGroup? firstGroup = _groupOf?.Invoke(first);
                T? preferred = Preferred().OfType<string>()
                    .Select(path => files.Find(file => _path(file) == path && _groupOf?.Invoke(file) == firstGroup))
                    .FirstOrDefault(file => file is not null);
                _list.SelectedItem = preferred ?? first;
                if (preferred is not null)
                {
                    _list.ScrollIntoView(preferred);
                }
            }
        }
    }

    // Upstream's filtered and grouped list, keeping the selection.
    private void Show()
    {
        HashSet<string> selected = [.. (_list.SelectedItems ?? Array.Empty<object>()).OfType<T>().Select(Key)];

        if (_files is null)
        {
            _list.ItemsSource = null;
            _noFiles.IsVisible = false;
            return;
        }

        List<DiffGroup> groups = Groups(_files);
        List<object> items = [];
        _tree.BeginFill();
        int fileCount = 0;
        bool showGroups = ShowsGroupNodes(groups);
        if (!showGroups)
        {
            IReadOnlyList<T> shown = Matching(_files);
            _tree.Add(items, shown, depth: 0, keyPrefix: "");
            fileCount = shown.Count;
        }
        else
        {
            // Upstream's GetNodes: a node per group, its count and summary, the files below it while it is expanded.
            for (int index = 0; index < groups.Count; index++)
            {
                DiffGroup group = groups[index];

                // Upstream's GetNodes: the range diff item stands alone, and IsFilterMatch always keeps it.
                if (group.IsRangeDiff)
                {
                    foreach (T file in _files.Where(file => ReferenceEquals(_groupOf?.Invoke(file), group)))
                    {
                        _tree.AddRow(items, file, _path(file));
                        fileCount++;
                    }

                    continue;
                }

                IReadOnlyList<T> shown = Matching(_files.Where(file => ReferenceEquals(_groupOf?.Invoke(file), group)));
                bool expanded = _expanded.TryGetValue(group, out bool state)
                    ? state
                    : group.ExpandedAt(index, groups.Count);
                string keyPrefix = $"{group.Summary}\n";
                items.Add(new DiffGroupHeader(group, group.Header(shown.Count), expanded)
                {
                    Files = [.. shown],
                    NodeKeys = _tree.NodeKeys(shown, keyPrefix)
                });
                if (expanded)
                {
                    _tree.Add(items, shown, depth: 1, keyPrefix);
                }

                fileCount += shown.Count;
            }
        }

        _list.ItemsSource = items;
        _noFiles.IsVisible = fileCount == 0 && !showGroups;
        _filter.Shown(fileCount);

        // Upstream's SetFileStatusListVisibility: no filter over a list without files, unless the filter left it empty.
        _filter.IsVisible = !_noFiles.IsVisible || _filter.IsActive;

        // Upstream's UpdateToolbar shows the collapse button while the list has diff group nodes, and the diff status
        // filter while it has a BASE group (HasDiffABGroups).
        Toolbar.IsCollapseGroupsVisible = showGroups;
        Toolbar.IsDiffStatusFilterVisible = groups.Any(group => group.Icon is DiffAIcon or DiffBIcon);

        // Avalonia keeps a selected item that the new list has an equal one of (the files are records); adding that one
        // too would list the file twice in SelectedItems.
        foreach (T file in items.OfType<T>().Where(file => selected.Contains(Key(file))))
        {
            if (_list.SelectedItems is { } selectedItems && !selectedItems.Contains(file))
            {
                selectedItems.Add(file);
            }
        }

        _tree.EndFill();
    }

    // The files' diff groups in their order.
    private List<DiffGroup> Groups(IReadOnlyList<T> files)
        => _groupOf is null
            ? []
            :
            [
                .. files.Select(_groupOf).OfType<DiffGroup>().Distinct(ReferenceEqualityComparer.Instance)
                    .Cast<DiffGroup>()
            ];

    // Upstream's IsFilterMatch: the diff status filter, then the regular expression.
    private IReadOnlyList<T> Matching(IEnumerable<T> files)
        =>
        [
            .. files.Where(file => Toolbar.Shows(_diffStatus(file))
                                   && _filter.IsMatch(_path(file), _oldPath?.Invoke(file)))
        ];

    // Upstream's CollapseGroups_Click: the diff groups and the extension or status groups collapse; when none was expanded,
    // the selected file's diff group expands.
    private void CollapseGroups()
    {
        List<object> rows = [.. _list.ItemsSource?.Cast<object>() ?? []];
        bool collapsed = false;
        foreach (DiffGroupHeader header in rows.OfType<DiffGroupHeader>().Where(header => header.IsExpanded))
        {
            _expanded[header.Group] = false;
            collapsed = true;
        }

        collapsed |= _tree.CollapseGroups(rows);
        if (!collapsed && _list.SelectedItem is T file && _groupOf?.Invoke(file) is { } group)
        {
            _expanded[group] = true;
        }

        _tree.Refill();
    }

    /// <summary>
    ///  Upstream's <c>SelectFirstGroupChanges</c> hotkey (<c>FirstGroupItems</c>): the shown files of the first diff group,
    ///  or all shown files without diff groups, become the selection. Upstream selects the files of collapsed nodes as they
    ///  are; a list here holds only the rows shown, so their nodes are expanded first.
    /// </summary>
    public void SelectFirstGroupFiles()
    {
        if (_files is null)
        {
            return;
        }

        List<DiffGroup> groups = Groups(_files);
        IReadOnlyList<T> files;
        string keyPrefix = "";
        if (!ShowsGroupNodes(groups))
        {
            files = Matching(_files);
        }
        else
        {
            DiffGroup first = groups[0];
            files = Matching(_files.Where(file => ReferenceEquals(_groupOf?.Invoke(file), first)));
            keyPrefix = $"{first.Summary}\n";
            _expanded[first] = true;
        }

        _tree.Expand(_tree.NodeKeys(files, keyPrefix));
        Show();
        _tree.Select(files);
    }

    // Upstream's GetNodes (showDiffGroups): a node per group for several groups and, with GroupByRevision, for one group
    // that has files.
    private bool ShowsGroupNodes(IReadOnlyList<DiffGroup> groups)
        => groups.Count >= 2 || (_groupByRevision && groups is [{ Files.Count: > 0 }]);

    // A file is the same across a reload by its group's summary and its path.
    private string Key(T file) => $"{_groupOf?.Invoke(file)?.Summary}\n{_path(file)}";

    /// <summary>
    ///  Upstream's <c>SelectedGitItem</c> setter, as "Find file" uses it: the first shown file with the path is the only one
    ///  selected and scrolled into view.
    /// </summary>
    public void SelectPath(string path)
    {
        if (_list.Items.OfType<T>().FirstOrDefault(file => _path(file) == path) is { } file)
        {
            _list.SelectedItem = file;
            _list.ScrollIntoView(file);
        }
    }
}

/// <summary>
///  Upstream's group node of a <c>FileStatusList</c> with several diff groups: the group's icon, its count and summary,
///  and whether its files are shown below it.
/// </summary>
public sealed class DiffGroupHeader(DiffGroup group, string text, bool isExpanded) : IFileListNode
{
    public DiffGroup Group { get; } = group;

    public string Text { get; } = text;

    public bool IsExpanded { get; } = isExpanded;

    // Upstream's group node is not tagged with a path: the menu takes it as the root folder.
    string IFileListNode.Folder => "";

    IReadOnlyList<object> IFileListNode.Files => Files;

    internal IReadOnlyList<object> Files { get; init; } = [];

    IReadOnlyList<string> IFileListNode.NodeKeys => NodeKeys;

    internal IReadOnlyList<string> NodeKeys { get; init; } = [];

    string IFileListNode.SelectionKey => "group\n" + Group.Summary;
}
