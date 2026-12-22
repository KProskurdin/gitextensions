using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using GitExtensions.Extensibility.BuildServerIntegration;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.BuildServer;
using GitExtensions.Xplat.Core.Repository;

namespace GitExtensions.Xplat.Core.CommitHistory;

/// <summary>
///  A commit as the list shows it: its row and where it sits in the revision graph.
/// </summary>
public sealed record CommitListItem(CommitRow Row, GraphRowRef Graph)
{
    /// <summary>
    ///  The branch and tag names of the commit in brackets, e.g. "[main] [v1.0] ", or empty when none point at it.
    /// </summary>
    public string RefsText =>
        Row.Refs is { Count: > 0 } refs ? string.Join(" ", refs.Select(name => $"[{name}]")) + " " : "";

    /// <summary>
    ///  The labels drawn before the subject. Rows read without kinds show their names as branches.
    /// </summary>
    public IReadOnlyList<RefLabel> Labels =>
        Row.Labels ?? [.. (Row.Refs ?? []).Select(name => new RefLabel(name, RefKind.Branch))];

    /// <summary>
    ///  The commit's build status, shared by every item of the same commit.
    /// </summary>
    public BuildStatusCell Build { get; init; } = new();

    /// <summary>
    ///  The labels as upstream's grid draws them (<see cref="GridLabels.Layout"/>).
    /// </summary>
    public IReadOnlyList<GridLabel> GridLabels { get; init; } = [];

    /// <summary>
    ///  Upstream's changed files of an artificial row (<c>ArtificialCommitChangeCount</c>); null for a commit, or when the
    ///  counts are not shown.
    /// </summary>
    public ArtificialChanges? Changes { get; init; }

    /// <summary>
    ///  Upstream's message cell tooltip: an artificial row's summary of its changes
    ///  (<c>ArtificialCommitChangeCount.GetSummary</c>), else the commit's message.
    /// </summary>
    public string? MessageTooltip => IsArtificial ? Changes?.Summary : Row.Tooltip?.Message;

    /// <summary>
    ///  Upstream's author cell tooltip; null for a row without tooltips (an artificial row). The grid binds this, not a path
    ///  through the null tooltip, which Avalonia logs as a binding error for every such row.
    /// </summary>
    public string? AuthorTooltip => Row.Tooltip?.Author;

    /// <summary>
    ///  Upstream's date cell tooltip; null for a row without tooltips (an artificial row).
    /// </summary>
    public string? DateTooltip => Row.Tooltip?.Date;

    /// <summary>
    ///  Upstream's SHA-1 cell tooltip; null for a row without tooltips (an artificial row).
    /// </summary>
    public string? HashTooltip => Row.Tooltip?.Hash;

    /// <summary>
    ///  Upstream's "Draw non relatives text gray": the row's text is gray, as the commit is no relative of the checked-out
    ///  one.
    /// </summary>
    public bool IsNonRelativeText { get; init; }

    /// <summary>
    ///  The commit HEAD points at, whose subject upstream draws bold.
    /// </summary>
    public bool IsCheckedOut => Row.Labels?.Any(label => label.Kind == RefKind.Head) == true;

    public bool IsArtificial => ArtificialCommits.IsArtificial(Row.Hash);

    /// <summary>
    ///  Upstream's fixup, squash and amend commits get a marker before the subject.
    /// </summary>
    public bool IsFixup => Row.Subject.StartsWith("fixup!", StringComparison.Ordinal)
                           || Row.Subject.StartsWith("squash!", StringComparison.Ordinal)
                           || Row.Subject.StartsWith("amend!", StringComparison.Ordinal);

    /// <summary>
    ///  Upstream's commit body after the subject (<c>ShowCommitBodyInRevisionGrid</c>): the message's other lines, each after
    ///  a space; empty when the body is off or not read.
    /// </summary>
    public string BodyText { get; init; } = "";

    /// <summary>
    ///  Upstream's notes column (<c>NotesColumnProvider</c>): the first line of the commit's notes; empty without notes.
    /// </summary>
    public string NotesText => Row.Notes is { } notes ? notes.Split('\n')[0].TrimEnd('\r') : "";

    /// <summary>
    ///  The notes column's tooltip: all the notes, as upstream's.
    /// </summary>
    public string? NotesTooltip => string.IsNullOrEmpty(Row.Notes) ? null : Row.Notes;
}

/// <summary>
///  An icon of an artificial row's counts: upstream's image name and the number of files (none for the clean state).
/// </summary>
public sealed record ArtificialChangePart(string Image, int? Count)
{
    public string Text => Count?.ToString(System.Globalization.CultureInfo.CurrentCulture) ?? "";
}

/// <summary>
///  The changes of an artificial row by upstream's groups (<c>ArtificialCommitChangeCount</c>): changed, new (added or
///  untracked) and deleted files, submodules whose commit changed and dirty submodules (a submodule can be both).
/// </summary>
public sealed record ArtificialChanges(int Changed, int New, int Deleted, int SubmodulesChanged = 0, int SubmodulesDirty = 0)
{
    /// <summary>
    ///  The counts before the repository's status has been read (upstream's <c>DataValid</c> false), shown with upstream's
    ///  unknown state image.
    /// </summary>
    public static ArtificialChanges Unknown { get; } = new(0, 0, 0) { IsKnown = false };

    /// <summary>
    ///  False while the status has not been read (upstream's <c>DataValid</c>).
    /// </summary>
    public bool IsKnown { get; init; } = true;

    /// <summary>
    ///  Upstream's <c>GetSummary</c>, the row's tooltip: each group's count and its first files; null without changes.
    /// </summary>
    public string? Summary { get; init; }

    public bool HasChanges => IsKnown && Changed + New + Deleted + SubmodulesChanged + SubmodulesDirty > 0;

    /// <summary>
    ///  Upstream's DrawArtificialRevision icons: the counts of the groups that have changes, the clean state image without
    ///  any, or the unknown state image before the status has been read.
    /// </summary>
    public IReadOnlyList<ArtificialChangePart> Parts =>
        !IsKnown
            ? [new ArtificialChangePart("RepoStateUnknown", null)]
            : HasChanges
                ?
                [
                    .. new[]
                        {
                            new ArtificialChangePart("FileStatusModified", Changed),
                            new ArtificialChangePart("FileStatusAdded", New),
                            new ArtificialChangePart("FileStatusRemoved", Deleted),
                            new ArtificialChangePart("SubmoduleRevisionDown", SubmodulesChanged),
                            new ArtificialChangePart("SubmoduleDirty", SubmodulesDirty),
                        }
                        .Where(part => part.Count > 0)
                ]
                : [new ArtificialChangePart("RepoStateClean", null)];

    /// <summary>
    ///  Groups <paramref name="changes"/> as upstream's <c>ArtificialCommitChangeCount.Update</c> does, with its summary.
    /// </summary>
    public static ArtificialChanges Of(IReadOnlyList<FileChange> changes)
    {
        List<FileChange> files = [.. changes.Where(change => !change.IsSubmodule)];
        List<string> changed = [.. files.Where(change => !IsNew(change) && change.Kind != ChangeKind.Deleted).Select(Name)];
        List<string> added = [.. files.Where(IsNew).Select(Name)];
        List<string> deleted = [.. files.Where(change => change.Kind == ChangeKind.Deleted).Select(Name)];
        List<string> submodulesChanged = [.. changes.Where(change => change.IsSubmoduleChanged).Select(Name)];
        List<string> submodulesDirty = [.. changes.Where(change => change.IsSubmoduleDirty).Select(Name)];
        string summary = Summarize(
        [
            ("changed file", changed),
            ("deleted file", deleted),
            ("new file", added),
            ("changed submodule", submodulesChanged),
            ("dirty submodule", submodulesDirty),
        ]);

        return new ArtificialChanges(changed.Count, added.Count, deleted.Count, submodulesChanged.Count, submodulesDirty.Count)
        {
            Summary = summary.Length == 0 ? null : summary,
        };

        static bool IsNew(FileChange change) => change.Kind is ChangeKind.Added or ChangeKind.Untracked;

        static string Name(FileChange change) => change.Path;
    }

    /// <summary>
    ///  Upstream's <c>ArtificialCommitChangeCount.GetSummary</c> text: per group with names, its count ("2 changed files")
    ///  and at most five of its names, a blank line between the groups.
    /// </summary>
    public static string Summarize(IEnumerable<(string Singular, IReadOnlyList<string> Names)> groups)
    {
        const int maxItems = 5;
        StringBuilder builder = new();
        foreach ((string singular, IReadOnlyList<string> names) in groups)
        {
            if (names.Count == 0)
            {
                continue;
            }

            if (builder.Length != 0)
            {
                builder.AppendLine();
            }

            builder.Append($"{names.Count} {singular}{(names.Count == 1 ? "" : "s")}").AppendLine();
            foreach (string name in names.Take(maxItems))
            {
                builder.Append("- ").AppendLine(name);
            }

            if (names.Count > maxItems)
            {
                int unlisted = names.Count - maxItems;
                builder.Append("- (").Append(unlisted).Append(" more file").Append(unlisted == 1 ? "" : "s").Append(')')
                    .AppendLine();
            }
        }

        return builder.ToString();
    }
}

/// <summary>
///  State of the commit list and the selected commit's details. Holds no UI types: a view observes the properties and
///  forwards user actions. Create and use it on the UI thread; results of background reads are applied after an await.
/// </summary>
public sealed class CommitListViewModel : ObservableObject
{
    public const int PageSize = 500;

    private readonly ICommitHistory _history;
    private string? _repositoryPath;
    private int _pages;
    private int _loadVersion;
    private int _detailsVersion;
    private IReadOnlyList<CommitRow> _rows = [];
    private CommitGraph? _graph;
    private bool _drawNonRelativesGray = true;
    private bool _drawNonRelativesTextGray;
    private static readonly string[] _artificialSubjects = [ArtificialCommits.WorkTreeSubject, ArtificialCommits.IndexSubject];

    private Dictionary<string, ArtificialChanges> _artificialChanges = new(StringComparer.Ordinal);
    private GridViewOptions _viewOptions = new();
    private SuperprojectLabels? _superproject;
    private IReadOnlyList<CommitRow>? _graphRows;
    private IReadOnlyList<CommitListItem> _visibleRows = [];
    private string _filterText = "";
    private RevisionFilter _filter = RevisionFilter.AllBranches;
    private CommitRow? _selected;
    private CommitDetails? _details;
    private string _status = "";
    private string _repositoryName = "";
    private bool _hasMore;
    private bool _isEmptyRepository;
    private bool _isLoading;
    private string? _errorMessage;
    private string? _detailsError;
    private IReadOnlyList<CommitFile> _commitFiles = [];
    private readonly Dictionary<string, BuildStatusCell> _buildStatuses = new(StringComparer.OrdinalIgnoreCase);
    private volatile HashSet<string> _loadedHashes = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string, string> _filePaths = new Dictionary<string, string>(StringComparer.Ordinal);

    public CommitListViewModel(ICommitHistory history)
    {
        _history = history;
    }

    /// <summary>
    ///  For a path filter whose renames were followed (upstream's <c>FilePathByObjectId</c>): the file's name in each loaded
    ///  commit, by hash; empty otherwise.
    /// </summary>
    public IReadOnlyDictionary<string, string> FilePaths => _filePaths;

    /// <summary>
    ///  The repository whose history is shown, or null when none could be opened.
    /// </summary>
    public string? RepositoryPath => _repositoryPath;

    public IReadOnlyList<CommitRow> Rows
    {
        get => _rows;
        private set
        {
            if (SetProperty(ref _rows, value))
            {
                _loadedHashes = new HashSet<string>(value.Select(row => row.Hash), StringComparer.OrdinalIgnoreCase);
                RefreshVisibleRows();
            }
        }
    }

    /// <summary>
    ///  Upstream's <c>RevisionGridControl.GetRevisionChildren</c>: the loaded commits that have <paramref name="hash"/> as a
    ///  parent, in the grid's order.
    /// </summary>
    public IReadOnlyList<string> ChildrenOf(string hash)
        =>
        [
            .. _rows.Where(row => row.ParentHashes?.Contains(hash, StringComparer.OrdinalIgnoreCase) == true)
                .Select(row => row.Hash)
        ];

    /// <summary>
    ///  Upstream's <c>SelectNextForkPointAsDiffBase</c>: from <paramref name="earliest"/> (an artificial commit counting as
    ///  the commit below it) along the first parents to the first loaded commit with a local or remote branch, or with
    ///  other than one child, or the last one loaded; null when an artificial commit leads to no loaded commit.
    /// </summary>
    public string? NextForkPoint(CommitRow earliest)
    {
        Dictionary<string, CommitRow> rows = new(StringComparer.OrdinalIgnoreCase);
        foreach (CommitRow row in _rows)
        {
            rows.TryAdd(row.Hash, row);
        }

        CommitRow? revision = earliest;
        while (revision is not null && ArtificialCommits.IsArtificial(revision.Hash))
        {
            revision = FirstParent(revision);
        }

        if (revision is null)
        {
            return null;
        }

        do
        {
            if (FirstParent(revision) is not { } parent)
            {
                break;
            }

            revision = parent;
        }
        while (!(revision.Labels ?? []).Any(label => label.Kind is RefKind.Head or RefKind.Branch or RefKind.RemoteBranch)
               && ChildrenOf(revision.Hash).Count == 1);

        return revision.Hash;

        CommitRow? FirstParent(CommitRow row)
            => row.ParentHashes is [{ } parent, ..] ? rows.GetValueOrDefault(parent) : null;
    }

    /// <summary>
    ///  The loaded commits that match <see cref="FilterText"/>; all of them when the filter is empty.
    /// </summary>
    public IReadOnlyList<CommitListItem> VisibleRows
    {
        get => _visibleRows;
        private set => SetProperty(ref _visibleRows, value);
    }

    /// <summary>
    ///  Matches commits whose hash, subject or author contains the text, ignoring case. Only loaded commits are filtered.
    /// </summary>
    public string FilterText
    {
        get => _filterText;
        set
        {
            if (SetProperty(ref _filterText, value.Trim()))
            {
                RefreshVisibleRows();
            }
        }
    }

    /// <summary>
    ///  Which commits are read: the branch choice and the advanced filter. Change it with <see cref="ApplyFilterAsync"/>.
    /// </summary>
    public RevisionFilter Filter
    {
        get => _filter;
        private set => SetProperty(ref _filter, value);
    }

    public CommitRow? Selected
    {
        get => _selected;
        private set => SetProperty(ref _selected, value);
    }

    public CommitDetails? Details
    {
        get => _details;
        private set => SetProperty(ref _details, value);
    }

    public string DetailsError
    {
        get => _detailsError ?? "";
        private set => SetProperty(ref _detailsError, value);
    }

    /// <summary>
    ///  Files changed by the selected commit.
    /// </summary>
    public IReadOnlyList<CommitFile> CommitFiles
    {
        get => _commitFiles;
        private set => SetProperty(ref _commitFiles, value);
    }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public string RepositoryName
    {
        get => _repositoryName;
        private set => SetProperty(ref _repositoryName, value);
    }

    public bool HasMore
    {
        get => _hasMore;
        private set => SetProperty(ref _hasMore, value);
    }

    /// <summary>
    ///  Upstream's <c>EmptyRepoControl</c> condition (<c>OnRevisionReadCompleted</c>): the history read without a filter
    ///  has no commit, and no working directory and index rows stand in (they are off, or the repository is bare).
    /// </summary>
    public bool IsEmptyRepository
    {
        get => _isEmptyRepository;
        private set => SetProperty(ref _isEmptyRepository, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    /// <summary>
    ///  Set when a repository cannot be read. A view shows it and then calls <see cref="ClearError"/>.
    /// </summary>
    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public void ClearError() => ErrorMessage = null;

    /// <summary>
    ///  Upstream's counts of the artificial rows (<c>ArtificialCommitChangeCount</c>): the files changed in the working
    ///  directory and in the index; null hides them.
    /// </summary>
    public void SetArtificialChangeCounts(ArtificialChanges? workTree, ArtificialChanges? index)
    {
        Dictionary<string, ArtificialChanges> changes = new(StringComparer.Ordinal);
        if (workTree is not null)
        {
            changes[ArtificialCommits.WorkTreeHash] = workTree;
        }

        if (index is not null)
        {
            changes[ArtificialCommits.IndexHash] = index;
        }

        if (changes.Count == _artificialChanges.Count && changes.All(change =>
                _artificialChanges.TryGetValue(change.Key, out ArtificialChanges? shown) && shown == change.Value))
        {
            return;
        }

        _artificialChanges = changes;
        if (_rows.Any(row => ArtificialCommits.IsArtificial(row.Hash)))
        {
            RefreshVisibleRows();
        }
    }

    /// <summary>
    ///  Upstream's superproject labels of a submodule's grid (<c>TryGetSuperProjectInfo</c>), read after the commits as
    ///  upstream reads them; null outside a submodule. Opening another repository forgets them.
    /// </summary>
    public void SetSuperprojectLabels(SuperprojectLabels? labels)
    {
        if (labels == _superproject)
        {
            return;
        }

        _superproject = labels;
        if (_rows.Count > 0)
        {
            RefreshVisibleRows();
        }
    }

    /// <summary>
    ///  Upstream's View menu choices for the rows: which labels show and whether the body follows the subject.
    /// </summary>
    public GridViewOptions ViewOptions
    {
        get => _viewOptions;
        set
        {
            if (SetProperty(ref _viewOptions, value))
            {
                RefreshVisibleRows();
            }
        }
    }

    /// <summary>
    ///  Raised when the graph is to be drawn again with the same rows: its draw style or highlight changed.
    /// </summary>
    public event EventHandler? GraphAppearanceChanged;

    /// <summary>
    ///  Upstream's "Draw non relatives gray" (<c>revisiongraphdrawnonrelativesgray</c>): commits that are not ancestors of
    ///  the checked-out one are drawn gray. A highlighted branch lasts until the next read, as upstream's.
    /// </summary>
    public bool DrawNonRelativesGray
    {
        get => _drawNonRelativesGray;
        set
        {
            if (SetProperty(ref _drawNonRelativesGray, value) && _graph is { } graph)
            {
                graph.DrawStyle = BaseDrawStyle;
                GraphAppearanceChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>
    ///  Upstream's "Draw non relatives text gray" (<c>revisiongraphdrawnonrelativestextgray</c>): the text of commits that
    ///  are not relatives (<see cref="GraphRowRef.IsRelative"/>) is gray (<see cref="CommitListItem.IsNonRelativeText"/>).
    /// </summary>
    public bool DrawNonRelativesTextGray
    {
        get => _drawNonRelativesTextGray;
        set
        {
            if (SetProperty(ref _drawNonRelativesTextGray, value) && _graph is not null)
            {
                RefreshVisibleRows();
            }
        }
    }

    private GraphDrawStyle BaseDrawStyle =>
        _drawNonRelativesGray ? GraphDrawStyle.DrawNonRelativesGray : GraphDrawStyle.Normal;

    /// <summary>
    ///  Upstream's "Highlight selected branch (until refresh)": the ancestry of <paramref name="row"/> in color, the rest gray.
    /// </summary>
    public void HighlightBranch(CommitRow row)
    {
        if (_graph is { } graph)
        {
            graph.HighlightBranch(row.Hash);
            GraphAppearanceChanged?.Invoke(this, EventArgs.Empty);

            // Upstream's highlight changes which commits are relatives, and so the gray text.
            if (_drawNonRelativesTextGray)
            {
                RefreshVisibleRows();
            }
        }
    }

    /// <summary>
    ///  Upstream's hover highlight while a ref label of <paramref name="item"/> is under the mouse: its ancestry in color, the
    ///  rest gray; null ends it.
    /// </summary>
    public void SetHoverHighlight(CommitListItem? item)
    {
        if (_graph is not { } graph || !ReferenceEquals(item?.Graph.Graph ?? graph, graph))
        {
            return;
        }

        IReadOnlySet<ObjectId>? highlighted = item is null ? null : graph.AncestryOf(item.Graph.Index);
        if (graph.HoverHighlighted is null && highlighted is null)
        {
            return;
        }

        graph.HoverHighlighted = highlighted;
        GraphAppearanceChanged?.Invoke(this, EventArgs.Empty);
    }

    // The list shows the commits in the graph's order, as upstream's grid does. The graph is built once per read; the quick
    // filter only hides rows, which keep their place in the graph.
    private void RefreshVisibleRows()
    {
        if (_graph is null || !ReferenceEquals(_graphRows, _rows))
        {
            _graph = CommitGraph.Build(_rows, _filter.FirstParent);
            _graph.DrawStyle = BaseDrawStyle;
            _graphRows = _rows;
        }

        List<CommitListItem> items = [];
        for (int i = 0; i < _graph.OrderedRows.Count; i++)
        {
            CommitRow row = _graph.OrderedRows[i];
            if (_filterText.Length == 0 || Matches(row, _filterText))
            {
                GraphRowRef graphRow = _graph.RowAt(i);
                items.Add(new CommitListItem(row, graphRow)
                {
                    Build = BuildStatusOf(row.Hash),
                    IsNonRelativeText = _drawNonRelativesTextGray && !graphRow.IsRelative,
                    Changes = _artificialChanges.GetValueOrDefault(row.Hash),

                    GridLabels = LabelsOf(row),
                    BodyText = _viewOptions.ShowCommitBody ? BodyOf(row, _viewOptions) : "",
                });
            }
        }

        VisibleRows = items;
    }

    // Upstream's OnCellPainting: a submodule's superproject marks, the refs, the superproject's other refs, then a stash's
    // selector. An artificial row's subject is a label of its own; it and the selector are in OtherTag's color.
    private IReadOnlyList<GridLabel> LabelsOf(CommitRow row)
    {
        if (ArtificialCommits.IsArtificial(row.Hash))
        {
            return [new GridLabel(row.Subject, RefKind.Head) { AlignedTexts = _artificialSubjects }];
        }

        IReadOnlyList<GridLabel> marks = _superproject?.Marks(row.Hash) ?? [];
        IReadOnlyList<GridLabel> refs = GridLabels.Layout(row.Labels ?? [], _viewOptions, _superproject?.RefsOf(row.Hash));
        return row.StashLabel is { } stash ? [.. marks, .. refs, new GridLabel(stash, RefKind.Head)] : [.. marks, .. refs];
    }

    // Upstream's DrawCommitMessage: the message's non-empty lines after the subject, each after a space; with "Show git
    // notes" and no notes column, the notes after the message as upstream's GetBody formats them.
    private static string BodyOf(CommitRow row, GridViewOptions options)
    {
        if (ArtificialCommits.IsArtificial(row.Hash) || row.Body is null)
        {
            return "";
        }

        string message = options.ShowGitNotes && !options.NotesInSeparateColumn
            ? GitExtensions.Extensibility.Extensions.UIExtensions.FormatBodyAndNotes(row.Body, row.Notes)
            : row.Body;
        return string.Concat(message.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1)
            .Select(line => " " + line.TrimEnd('\r')));
    }

    private static bool Matches(CommitRow row, string text) =>
        row.Hash.Contains(text, StringComparison.OrdinalIgnoreCase)
        || row.Subject.Contains(text, StringComparison.OrdinalIgnoreCase)
        || row.Author.Contains(text, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///  Upstream's <c>CurrentCheckout</c>: the commit HEAD pointed at when the rows were read last, also when the rows do
    ///  not have it; null before the first commit. Set before <see cref="Rows"/>.
    /// </summary>
    public string? Head { get; private set; }

    public Task OpenAsync(string repositoryPath) => LoadPagesAsync(repositoryPath, pages: 1);

    /// <summary>
    ///  Reads the first page again with <paramref name="filter"/>. Before a repository is open it only sets the filter for
    ///  the next open.
    /// </summary>
    public Task ApplyFilterAsync(RevisionFilter filter)
    {
        Filter = filter;
        return _repositoryPath is null ? Task.CompletedTask : LoadPagesAsync(_repositoryPath, pages: 1);
    }

    /// <summary>
    ///  Closes the repository: the list empties and <see cref="RepositoryPath"/> becomes null. A read still in flight is
    ///  ignored when it completes.
    /// </summary>
    public void Close()
    {
        _loadVersion++;
        ClearSelection();
        _repositoryPath = null;
        _pages = 0;
        CommitFiles = [];
        Rows = [];
        IsEmptyRepository = false;
        HasMore = false;
        Status = "";
        RepositoryName = "";
        IsLoading = false;
    }

    /// <summary>
    ///  The build status of the commit <paramref name="hash"/>, kept while the repository is shown, so a commit read later
    ///  (another page) shows the builds already found.
    /// </summary>
    public BuildStatusCell BuildStatusOf(string hash)
    {
        if (!_buildStatuses.TryGetValue(hash, out BuildStatusCell? cell))
        {
            cell = new BuildStatusCell();
            _buildStatuses[hash] = cell;
        }

        return cell;
    }

    /// <summary>
    ///  Shows a build result on each of its commits. Call it on the UI thread.
    /// </summary>
    public void ApplyBuildInfo(BuildInfo buildInfo)
    {
        foreach (ObjectId commit in buildInfo.CommitHashList)
        {
            BuildStatusOf(commit.ToString()).Apply(buildInfo);
        }
    }

    /// <summary>
    ///  Forgets the build results, when the repository or its build server changes.
    /// </summary>
    public void ClearBuildStatuses()
    {
        foreach (BuildStatusCell cell in _buildStatuses.Values)
        {
            cell.Clear();
        }
    }

    /// <summary>
    ///  Whether the commit is among the loaded ones; safe to call from any thread (build server adapters ask from theirs).
    /// </summary>
    public bool IsLoaded(ObjectId commit) => _loadedHashes.Contains(commit.ToString());

    /// <summary>
    ///  Reads the next page after the loaded commits and adds it to the list; the loaded commits and the selection stay.
    /// </summary>
    public async Task LoadMoreAsync()
    {
        if (_repositoryPath is not { } repositoryPath || Remaining(CommitCount(_rows)) <= 0)
        {
            return;
        }

        int version = ++_loadVersion;
        IReadOnlyList<CommitRow> loaded = _rows;
        IsLoading = true;
        Status = "Loading...";

        try
        {
            CommitPage page =
                await _history.LoadPageAsync(repositoryPath, Math.Min(PageSize, Remaining(CommitCount(loaded))),
                    _filter,
                    skip: CommitCount(loaded));
            if (version != _loadVersion)
            {
                return;
            }

            // A commit made since the first read moves the history down by one, so the next page may repeat a loaded one.
            HashSet<string> known = new(loaded.Select(row => row.Hash), StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<CommitRow> rows = [.. loaded, .. page.Rows.Where(row => known.Add(row.Hash))];
            if (!await PrepareGraphAsync(rows, version))
            {
                return;
            }

            _pages++;
            if (page.FilePaths is { Count: > 0 } paths)
            {
                Dictionary<string, string> merged = new(_filePaths, StringComparer.Ordinal);
                foreach ((string hash, string path) in paths)
                {
                    merged.TryAdd(hash, path);
                }

                _filePaths = merged;
            }

            Rows = rows;
            HasMore = page.HasMore && Remaining(CommitCount(rows)) > 0;
            Status = PageStatus(CommitCount(rows), page.HasMore);
        }
        catch (Exception ex)
        {
            if (version == _loadVersion)
            {
                Status = PageStatus(CommitCount(loaded), HasMore);
                ErrorMessage = ex.Message;
            }
        }
        finally
        {
            if (version == _loadVersion)
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>
    ///  Loads enough pages to hold at least <paramref name="count"/> commits, in one read.
    /// </summary>
    public Task LoadAtLeastAsync(int count)
        => _repositoryPath is null
            ? Task.CompletedTask
            : LoadPagesAsync(_repositoryPath, Math.Max(1, (count + PageSize - 1) / PageSize));

    /// <summary>
    ///  The shown row of <paramref name="row"/>'s first parent (upstream's grid "go to parent"), or null when it is not
    ///  loaded or filtered out.
    /// </summary>
    public int? IndexOfParent(CommitRow row)
        => row.ParentHashes is [{ } parent, ..] ? IndexOf(item => item.Row.Hash == parent) : null;

    /// <summary>
    ///  The nearest shown row above <paramref name="row"/> that has it as a parent (upstream's "go to child"), or null.
    /// </summary>
    public int? IndexOfChild(CommitRow row)
    {
        int index = IndexOf(item => item.Row.Hash == row.Hash) ?? 0;
        for (int i = index - 1; i >= 0; i--)
        {
            if (_visibleRows[i].Row.ParentHashes?.Contains(row.Hash) == true)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>
    ///  The shown row labeled HEAD (upstream's "select current revision"), or null.
    /// </summary>
    public int? IndexOfHead()
        => IndexOf(item => item.Row.Labels?.Any(label => label.Kind == RefKind.Head) == true);

    /// <summary>
    ///  The shown row of <paramref name="row"/>'s last parent (upstream's "go to last parent commit"), or null.
    /// </summary>
    public int? IndexOfLastParent(CommitRow row)
        => row.ParentHashes is [.., { } parent] ? IndexOfHash(parent) : null;

    /// <summary>
    ///  The shown row of the commit <paramref name="hash"/>, or null when it is not loaded or filtered out.
    /// </summary>
    public int? IndexOfHash(string hash)
        => IndexOf(item => string.Equals(item.Row.Hash, hash, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///  Upstream's <c>ToggleBetweenArtificialAndHeadCommits</c>: the shown row after <paramref name="selected"/> in the
    ///  circle of the working directory, the index and HEAD, passing over an artificial row whose counts show no changes;
    ///  HEAD when none of the three is shown.
    /// </summary>
    public int? IndexOfNextArtificialOrHead(CommitRow? selected)
    {
        const string head = "HEAD";
        string? current = selected?.Hash;
        for (int i = 0; i < 3; i++)
        {
            current = current == ArtificialCommits.WorkTreeHash ? ArtificialCommits.IndexHash
                : current == ArtificialCommits.IndexHash ? head
                : ArtificialCommits.WorkTreeHash;
            int? index = current == head ? IndexOfHead() : IndexOfHash(current);
            if (index is { } found && (current == head || _visibleRows[found].Changes?.HasChanges != false))
            {
                return found;
            }
        }

        return IndexOfHead();
    }

    private int? IndexOf(Func<CommitListItem, bool> match)
    {
        for (int i = 0; i < _visibleRows.Count; i++)
        {
            if (match(_visibleRows[i]))
            {
                return i;
            }
        }

        return null;
    }

    public async Task SelectAsync(CommitRow? row)
    {
        Selected = row;
        int version = ++_detailsVersion;
        string? repositoryPath = _repositoryPath;

        if (row is null || repositoryPath is null)
        {
            Details = null;
            CommitFiles = [];
            DetailsError = "";
            return;
        }

        try
        {
            CommitDetails details = await _history.LoadDetailsAsync(repositoryPath, row.Hash);
            IReadOnlyList<CommitFile> files = await _history.LoadFilesAsync(repositoryPath, row.Hash);
            if (version == _detailsVersion)
            {
                DetailsError = "";
                Details = details;
                CommitFiles = files;
            }
        }
        catch (Exception ex)
        {
            if (version == _detailsVersion)
            {
                Details = null;
                CommitFiles = [];
                DetailsError = ex.Message;
            }
        }
    }

    /// <summary>
    ///  Shows the commits whose message contains <paramref name="text"/>. Paging does not apply to a search, and empty text
    ///  shows the first page of HEAD again.
    /// </summary>
    public async Task SearchAsync(string text)
    {
        if (_repositoryPath is null)
        {
            return;
        }

        string search = text.Trim();
        if (search.Length == 0)
        {
            await LoadPagesAsync(_repositoryPath, 1);
            return;
        }

        int version = ++_loadVersion;
        IsLoading = true;
        Status = "Searching...";
        ClearSelection();

        try
        {
            CommitPage page = await _history.SearchAsync(_repositoryPath, search, PageSize);
            if (version != _loadVersion)
            {
                return;
            }

            if (!await PrepareGraphAsync(page.Rows, version))
            {
                return;
            }

            Rows = page.Rows;
            HasMore = false;
            string count = page.Rows.Count == 1 ? "1 commit" : $"{page.Rows.Count} commits";
            Status = page.HasMore ? $"{count} match, more not shown" : $"{count} match";
        }
        catch (Exception ex)
        {
            if (version == _loadVersion)
            {
                Rows = [];
                HasMore = false;
                Status = "";
                ErrorMessage = ex.Message;
            }
        }
        finally
        {
            if (version == _loadVersion)
            {
                IsLoading = false;
            }
        }
    }

    // Upstream's graph straightens its lanes while it is built, which takes a while for thousands of commits, so it is built
    // off the UI thread before the rows are shown. False when a newer read has started meanwhile.
    private async Task<bool> PrepareGraphAsync(IReadOnlyList<CommitRow> rows, int version)
    {
        bool onlyFirstParent = _filter.FirstParent;
        CommitGraph graph = await Task.Run(() => CommitGraph.Build(rows, onlyFirstParent));
        if (version != _loadVersion)
        {
            return false;
        }

        graph.DrawStyle = BaseDrawStyle;
        _graph = graph;
        _graphRows = rows;
        return true;
    }

    private async Task LoadPagesAsync(string repositoryPath, int pages)
    {
        int version = ++_loadVersion;
        IsLoading = true;
        Status = "Loading...";
        ClearSelection();

        try
        {
            CommitPage page =
                await _history.LoadPageAsync(repositoryPath, Math.Min(pages * PageSize, Remaining(0)), _filter);
            if (version != _loadVersion)
            {
                return;
            }

            if (!await PrepareGraphAsync(page.Rows, version))
            {
                return;
            }

            if (!string.Equals(_repositoryPath, repositoryPath, StringComparison.Ordinal))
            {
                _superproject = null;
            }

            _repositoryPath = repositoryPath;
            _filePaths = page.FilePaths ?? new Dictionary<string, string>(StringComparer.Ordinal);
            _pages = pages;
            RepositoryName = Path.GetFileName(repositoryPath.TrimEnd('/', '\\'));
            Head = page.Head;
            Rows = page.Rows;
            IsEmptyRepository = page.Rows.Count == 0 && !_filter.IsNarrowed;
            HasMore = page.HasMore && Remaining(CommitCount(page.Rows)) > 0;
            Status = PageStatus(CommitCount(page.Rows), page.HasMore);
        }
        catch (Exception ex)
        {
            if (version != _loadVersion)
            {
                return;
            }

            _repositoryPath = null;
            _pages = 0;
            Rows = [];
            IsEmptyRepository = false;
            HasMore = false;
            Status = "";
            RepositoryName = "";
            ErrorMessage = ex.Message;
        }
        finally
        {
            if (version == _loadVersion)
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>
    ///  Upstream's <c>maxrevisiongraphcommits</c> ("Limit number of commits to be loaded"): no more commits are read than
    ///  this; 0 is no limit.
    /// </summary>
    public int MaxCommits { get; set; }

    // Upstream's FilterInfo.CommitsLimit: the filter's limit while it has one, else MaxRevisionGraphCommits.
    private int Remaining(int loaded)
    {
        int limit = Filter.CommitsLimit > 0 ? Filter.CommitsLimit : MaxCommits;
        return limit > 0 ? limit - loaded : int.MaxValue;
    }

    // The commits git listed, without the artificial working directory and index rows.
    private static int CommitCount(IReadOnlyList<CommitRow> rows) =>
        rows.Count(row => !ArtificialCommits.IsArtificial(row.Hash));

    private string PageStatus(int rows, bool hasMore)
    {
        string count = rows == 1 ? "1 commit" : $"{rows} commits";
        string filtered = _filter.IsNarrowed ? " (filtered)" : "";
        return hasMore ? $"{count}{filtered}, more available" : count + filtered;
    }

    private void ClearSelection()
    {
        _detailsVersion++;
        Selected = null;
        Details = null;
        DetailsError = "";
    }
}
