using CommunityToolkit.Mvvm.ComponentModel;
using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.CommitHistory;

namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  The kinds of node in upstream's left panel (<c>RepoObjectsTree</c>): its six trees, then the nodes they hold.
/// </summary>
public enum RepoObjectKind
{
    BranchesRoot,
    RemotesRoot,
    WorktreesRoot,
    TagsRoot,
    SubmodulesRoot,
    StashesRoot,
    Folder,
    LocalBranch,
    Remote,
    RemoteBranch,
    Tag,
    Submodule,
    Stash,
    Worktree,

    /// <summary>
    ///  Upstream's <c>RemoteRepoFolderNode</c>: the folder of the inactive remotes below the remotes.
    /// </summary>
    InactiveRemotes,

    /// <summary>
    ///  Upstream's <c>SubmoduleFolderNode</c>: a folder of the submodule paths that is not a submodule itself.
    /// </summary>
    SubmoduleFolder,

    /// <summary>
    ///  Upstream's <c>BisectTree</c> (750cf7349): shown while a bisect is in progress, always first, and not one of the
    ///  trees the user orders or hides.
    /// </summary>
    BisectRoot,

    /// <summary>
    ///  Upstream's <c>BisectNode</c>: a ref of the bisect.
    /// </summary>
    Bisect,

    /// <summary>
    ///  Upstream's <c>WorktreeFolderNode</c> (dd34edf6c): a folder of the worktree paths, shown like a branch folder.
    /// </summary>
    WorktreeFolder,
}

/// <summary>
///  The item of a <see cref="RepoObjectKind.WorktreeFolder"/> node: upstream's <c>FullPath</c> of the folder in the tree,
///  its folders joined with "/" as the search matches it, and its <c>Directory</c> on disk, which names it across refreshes.
/// </summary>
public sealed record WorktreeFolderInfo(string TreePath, string Directory);

/// <summary>
///  A node of the left panel: upstream's <c>Tree</c> and <c>Node</c> classes in one, with the image and font upstream gives
///  each kind.
/// </summary>
public sealed class RepoObjectNode : ObservableObject
{
    private readonly string _image;
    private readonly string? _toolTip;
    private bool _isExpanded;
    private string? _mergedToolTip;
    private bool _isHidden;
    private string? _hiddenToolTip;
    private WorktreeInfo? _worktree;
    private string? _worktreeToolTip;
    private bool _isSearchMatch;
    private bool _isMultiSelected;

    public RepoObjectNode(RepoObjectKind kind, string name, string image, object? item = null, bool isExpanded = false)
    {
        Kind = kind;
        Name = name;
        _image = image;
        Item = item;
        _isExpanded = isExpanded;
    }

    public RepoObjectKind Kind { get; }

    public string Name { get; }

    /// <summary>
    ///  Upstream's image name (<c>GitUI.Properties.Images</c>); a hidden node has <c>EyeClosed</c>, else a merged branch
    ///  upstream's merged image (<c>BranchLocalMerged</c>, <c>BranchRemoteMerged</c>).
    /// </summary>
    public string Image => IsHidden ? HiddenImage
        : $"{_image}{(IsMerged ? MergedImageSuffix : "")}{(IsInOtherWorktree ? WorktreeImageSuffix : "")}";

    /// <summary>
    ///  Upstream's <c>LocalBranchNode.Worktree</c> (855bd36c0): the worktree a local branch is checked out in, as
    ///  <see cref="RepoObjectsTree.Build"/> finds it in the Worktrees tree's list; null for others, and while that tree is
    ///  hidden.
    /// </summary>
    public WorktreeInfo? Worktree => _worktree;

    /// <summary>
    ///  Upstream's <c>LocalBranchNode.ApplyStyle</c>: a branch checked out in a worktree has the worktree badge on its image
    ///  and the worktree in its tooltip, but for the current branch, which is bold instead, and a hidden one.
    /// </summary>
    public bool IsInOtherWorktree => _worktree is not null && !IsBold && !IsHidden;

    /// <summary>
    ///  Upstream's <c>BaseBranchLeafNode.IsMerged</c>: the branch is contained in the commit selected in the grid, as
    ///  <see cref="RepoObjectsTree.ShowMerged"/> sets it.
    /// </summary>
    public bool IsMerged => _mergedToolTip is not null;

    /// <summary>
    ///  Upstream's <c>BaseRevisionNode.Visible</c> false: the grid has not loaded the commit of this branch, tag or stash
    ///  (upstream's <c>UpdateVisibility</c>), so the node has upstream's <c>EyeClosed</c> image and gray text, as
    ///  <see cref="RepoObjectsTree.ShowHidden"/> sets it.
    /// </summary>
    public bool IsHidden => _isHidden;

    /// <summary>
    ///  The node matches the left panel's search (<see cref="RepoObjectSearch"/>), which upstream highlights in the Info
    ///  colors.
    /// </summary>
    public bool IsSearchMatch => _isSearchMatch;

    /// <summary>
    ///  Upstream's <c>NodeBase.IsSelected</c>: the node is marked for the left panel's multi-selection
    ///  (<see cref="RepoObjectSelection"/>), which upstream underlines.
    /// </summary>
    public bool IsMultiSelected => _isMultiSelected;

    /// <summary>
    ///  What the node stands for: a <see cref="BranchInfo"/>, the tag or remote name, a <see cref="StashInfo"/>,
    ///  <see cref="SubmoduleProject"/> or <see cref="WorktreeInfo"/>, or a folder's path below its tree.
    /// </summary>
    public object? Item { get; }

    public BranchInfo? Branch => Item as BranchInfo;

    public List<RepoObjectNode> Children { get; } = [];

    /// <summary>
    ///  Upstream shows the checked-out branch and the current worktree in bold.
    /// </summary>
    public bool IsBold { get; init; }

    /// <summary>
    ///  Upstream shows the folders of the submodule tree in italics.
    /// </summary>
    public bool IsItalic { get; init; }

    /// <summary>
    ///  Upstream shows a worktree whose folder is gone, or that git would prune, in gray.
    /// </summary>
    public bool IsDimmed { get; init; }

    /// <summary>
    ///  Upstream's <c>AheadBehindData.ToDisplay</c> text after a branch's name.
    /// </summary>
    public string? AheadBehind { get; init; }

    /// <summary>
    ///  Upstream's <c>BaseBranchLeafNode.RelatedBranch</c>: for a local branch its upstream, for a remote branch the local
    ///  branch tracking it, as a full ref name; set with the ahead and behind counts.
    /// </summary>
    public string? RelatedBranch { get; init; }

    /// <summary>
    ///  The node's tooltip; for a branch upstream's "not currently visible" text while it is hidden, else its "contained in
    ///  the currently selected commit" text while it is merged.
    /// </summary>
    public string? ToolTip
    {
        get => _hiddenToolTip ?? (IsInOtherWorktree && _worktreeToolTip is not null
            ? string.IsNullOrEmpty(_mergedToolTip ?? _toolTip) ? _worktreeToolTip : $"{_mergedToolTip ?? _toolTip}\n{_worktreeToolTip}"
            : _mergedToolTip ?? _toolTip);
        init => _toolTip = value;
    }

    /// <summary>
    ///  An inactive remote (upstream's <c>RemoteRepoNode.Enabled</c> false), which can be activated but not fetched.
    /// </summary>
    public bool IsInactive { get; init; }

    /// <summary>
    ///  Upstream's <c>DisplayText</c>: the name, and the ahead and behind counts of a branch in parentheses.
    /// </summary>
    public string Text => string.IsNullOrEmpty(AheadBehind) ? Name : $"{Name} ({AheadBehind})";

    /// <summary>
    ///  Identifies the node across refreshes, so its expanded state can be kept.
    /// </summary>
    public string Key { get; init; } = "";

    public bool IsRoot => Kind <= RepoObjectKind.StashesRoot || Kind == RepoObjectKind.BisectRoot;

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    // Upstream's merged images are the branch images' names with this suffix.
    private const string MergedImageSuffix = "Merged";

    // Upstream's images of a branch checked out in a worktree are its images with this suffix
    // (LocalBranchNode.BranchLocalWorktreeImageKey, BranchLocalMergedWorktreeImageKey).
    public const string WorktreeImageSuffix = "Worktree";

    // Upstream's image of a node whose commit the grid does not show.
    private const string HiddenImage = "EyeClosed";

    // A hidden branch has upstream's InvisibleCommit tooltip; tags and stashes have none.
    internal void SetHidden(bool isHidden, string? hiddenToolTip)
    {
        string? toolTip = isHidden ? hiddenToolTip : null;
        if (_isHidden != isHidden)
        {
            _isHidden = isHidden;
            OnPropertyChanged(nameof(IsHidden));
            OnPropertyChanged(nameof(Image));
        }

        if (_hiddenToolTip != toolTip)
        {
            _hiddenToolTip = toolTip;
            OnPropertyChanged(nameof(ToolTip));
        }
    }

    internal void SetWorktree(WorktreeInfo worktree, string toolTip)
    {
        _worktree = worktree;
        _worktreeToolTip = toolTip;
        OnPropertyChanged(nameof(Worktree));
        OnPropertyChanged(nameof(IsInOtherWorktree));
        OnPropertyChanged(nameof(Image));
        OnPropertyChanged(nameof(ToolTip));
    }

    internal void SetSearchMatch(bool isSearchMatch)
        => SetProperty(ref _isSearchMatch, isSearchMatch, nameof(IsSearchMatch));

    internal void SetMultiSelected(bool isMultiSelected)
        => SetProperty(ref _isMultiSelected, isMultiSelected, nameof(IsMultiSelected));

    // A null tooltip clears the merged state.
    internal void SetMerged(string? mergedToolTip)
    {
        if (_mergedToolTip == mergedToolTip)
        {
            return;
        }

        bool wasMerged = IsMerged;
        _mergedToolTip = mergedToolTip;
        if (wasMerged != IsMerged)
        {
            OnPropertyChanged(nameof(IsMerged));
            OnPropertyChanged(nameof(Image));
        }

        OnPropertyChanged(nameof(ToolTip));
    }

    /// <summary>
    ///  This node and every node below it, depth first.
    /// </summary>
    public IEnumerable<RepoObjectNode> Descendants()
    {
        yield return this;
        foreach (RepoObjectNode descendant in Children.SelectMany(child => child.Descendants()))
        {
            yield return descendant;
        }
    }
}

/// <summary>
///  What the left panel shows, read from the repository.
/// </summary>
public sealed record RepoObjects(
    IReadOnlyList<BranchInfo> Branches,
    IReadOnlyList<string> Remotes,
    IReadOnlyList<string> Tags,
    IReadOnlyList<StashInfo> Stashes,
    SubmoduleStructure? Submodules,
    IReadOnlyList<WorktreeInfo> Worktrees,
    IReadOnlyDictionary<string, string> AheadBehind,
    IReadOnlyDictionary<string, string> RemoteUrls,
    string RepositoryPath,
    IReadOnlyList<string>? InactiveRemotes = null,
    IReadOnlyDictionary<string, string>? RelatedBranches = null,
    IReadOnlyList<BisectRef>? BisectRefs = null);

/// <summary>
///  Builds upstream's left panel (<c>RepoObjectsTree</c> and its trees): the shown trees in their order, each with
///  upstream's root image, and below them the branches and tags in folders, remotes, worktrees, submodules and stashes.
/// </summary>
public static class RepoObjectsTree
{
    // Upstream's TranslatedStrings for the trees.
    public const string BranchesText = "Branches";
    public const string RemotesText = "Remotes";
    public const string WorktreesText = "Worktrees";
    public const string TagsText = "Tags";
    public const string SubmodulesText = "Submodules";
    public const string StashesText = "Stashes";
    public const string BisectText = "Bisect";
    public const string InactiveText = "[ Inactive ]";
    public const string ContainedInCurrentCommitText = "'{0}' is contained in the currently selected commit";
    public const string InvisibleCommitText = "'{0}' is not currently visible";
    public const string WorktreeLockedText = "Locked";
    public const string WorktreeLockedWithReasonText = "Locked: {0}";
    public const string WorktreePrunableText = "Prunable: {0}";
    public const string BranchCheckedOutInWorktreeText = "Checked out in worktree {0}";

    // Upstream's tooltip shows this many characters of a worktree's HEAD.
    private const int ShortHashLength = 7;

    // What upstream asks about for an artificial commit.
    private const string HeadRevision = "HEAD";

    /// <summary>
    ///  The six trees in upstream's default order (its <c>RepoObjectsTree.*Index</c> defaults).
    /// </summary>
    public static IReadOnlyList<RepoObjectKind> Roots { get; } =
    [
        RepoObjectKind.BranchesRoot, RepoObjectKind.RemotesRoot, RepoObjectKind.WorktreesRoot, RepoObjectKind.TagsRoot,
        RepoObjectKind.SubmodulesRoot, RepoObjectKind.StashesRoot,
    ];

    /// <summary>
    ///  Upstream's text and image of a tree's root node.
    /// </summary>
    public static (string Text, string Image) RootOf(RepoObjectKind root) => root switch
    {
        RepoObjectKind.BranchesRoot => (BranchesText, "BranchLocalRoot"),
        RepoObjectKind.RemotesRoot => (RemotesText, "BranchRemoteRoot"),
        RepoObjectKind.WorktreesRoot => (WorktreesText, "WorkTree"),
        RepoObjectKind.TagsRoot => (TagsText, "TagHorizontal"),
        RepoObjectKind.SubmodulesRoot => (SubmodulesText, "FolderSubmodule"),
        RepoObjectKind.StashesRoot => (StashesText, "Stash"),
        RepoObjectKind.BisectRoot => (BisectText, "Bisect"),
        _ => throw new ArgumentOutOfRangeException(nameof(root)),
    };

    /// <summary>
    ///  The trees in <paramref name="order"/> (the shown ones only), their texts passed through
    ///  <paramref name="translate"/>. As upstream's trees on their first fill, the branches, remotes and submodules roots
    ///  start expanded (their folders and remotes collapsed, but the checked-out branch's folders), and the worktrees root
    ///  with more than one worktree.
    /// </summary>
    public static IReadOnlyList<RepoObjectNode> Build(RepoObjects objects, IReadOnlyList<RepoObjectKind> order,
        Func<string, string> translate, RefSorting? sorting = null)
    {
        List<RepoObjectNode> roots = [];
        foreach (RepoObjectKind kind in order)
        {
            (string text, string image) = RootOf(kind);
            RepoObjectNode root = new(kind, translate(text), image, isExpanded: kind is not (RepoObjectKind.TagsRoot or RepoObjectKind.StashesRoot))
            {
                Key = kind.ToString(),
            };
            switch (kind)
            {
                case RepoObjectKind.BranchesRoot:
                case RepoObjectKind.RemotesRoot:
                    AddBranches(root, objects, sorting, translate);
                    break;
                case RepoObjectKind.WorktreesRoot:
                    AddWorktrees(root, objects, translate);

                    // Upstream's WorktreeTree expands on its first fill only with more than one worktree.
                    root.IsExpanded = root.Children.Count > 1;
                    break;
                case RepoObjectKind.TagsRoot:
                    foreach (string tag in objects.Tags)
                    {
                        AddInFolders(root, tag, tag, RepoObjectKind.Tag, "TagHorizontal");
                    }

                    break;
                case RepoObjectKind.SubmodulesRoot when objects.Submodules is { } structure:
                    AddSubmodules(root, structure);
                    break;
                case RepoObjectKind.StashesRoot:
                    foreach (StashInfo stash in objects.Stashes)
                    {
                        root.Children.Add(new RepoObjectNode(RepoObjectKind.Stash, stash.TreeText, "Stash", stash)
                        {
                            Key = $"{root.Key}/{stash.Name}",
                        });
                    }

                    break;
            }

            roots.Add(root);
        }

        // Upstream's RefreshBisectTree: while a bisect is in progress its tree is the first one, expanded.
        if (objects.BisectRefs is { Count: > 0 } bisectRefs)
        {
            (string text, string image) = RootOf(RepoObjectKind.BisectRoot);
            RepoObjectNode root = new(RepoObjectKind.BisectRoot, translate(text), image, isExpanded: true)
            {
                Key = nameof(RepoObjectKind.BisectRoot),
            };
            foreach (BisectRef bisect in bisectRefs)
            {
                root.Children.Add(new RepoObjectNode(RepoObjectKind.Bisect, bisect.Display, bisect.Image, bisect)
                {
                    Key = $"{root.Key}/{bisect.CompleteName}",
                    ToolTip = bisect.CompleteName,
                });
            }

            roots.Insert(0, root);
        }

        MarkWorktreeBranches(roots, objects.Worktrees, translate);
        return roots;
    }

    // Upstream 855bd36c0 (WorktreeTree.BranchWorktreesChanged, LocalBranchTree.SetWorktrees): the local branches checked
    // out in a worktree are marked from the Worktrees tree's list, without running git, and none while that tree is hidden.
    // Git checks a branch out in one worktree only, unless forced to: the first one is taken.
    private static void MarkWorktreeBranches(IReadOnlyList<RepoObjectNode> roots, IReadOnlyList<WorktreeInfo> worktrees,
        Func<string, string> translate)
    {
        if (roots.All(root => root.Kind != RepoObjectKind.WorktreesRoot)
            || roots.FirstOrDefault(root => root.Kind == RepoObjectKind.BranchesRoot) is not { } branches)
        {
            return;
        }

        Dictionary<string, WorktreeInfo> worktreeByBranch = new(StringComparer.Ordinal);
        foreach (WorktreeInfo worktree in worktrees)
        {
            if (worktree is { HeadType: GitWorktreeHeadType.Branch, Branch: { } branch })
            {
                worktreeByBranch.TryAdd(branch, worktree);
            }
        }

        foreach (RepoObjectNode node in branches.Descendants())
        {
            if (node is { Kind: RepoObjectKind.LocalBranch, Branch: { } branch }
                && worktreeByBranch.TryGetValue(branch.Name, out WorktreeInfo? worktree))
            {
                node.SetWorktree(worktree, string.Format(translate(BranchCheckedOutInWorktreeText), worktree.Path));
            }
        }
    }

    /// <summary>
    ///  Upstream's <c>FindWorktree</c> and <c>FindBranch</c> (855bd36c0): the Worktrees tree's node of the worktree a branch
    ///  is checked out in, or the Branches tree's node of the branch a worktree has checked out; null when that tree is
    ///  hidden or has no such node.
    /// </summary>
    public static RepoObjectNode? Counterpart(IReadOnlyList<RepoObjectNode> roots, RepoObjectNode node)
    {
        return node switch
        {
            { Kind: RepoObjectKind.LocalBranch, Worktree: { } worktree }
                => Find(RepoObjectKind.WorktreesRoot, candidate => candidate is
                    { Kind: RepoObjectKind.Worktree, Item: WorktreeInfo { Path: var path } } && path == worktree.Path),
            { Kind: RepoObjectKind.Worktree, Item: WorktreeInfo { HeadType: GitWorktreeHeadType.Branch, Branch: { } branch } }
                => Find(RepoObjectKind.BranchesRoot, candidate => candidate is
                    { Kind: RepoObjectKind.LocalBranch, Branch.Name: var name } && name == branch),
            _ => null,
        };

        RepoObjectNode? Find(RepoObjectKind rootKind, Func<RepoObjectNode, bool> match)
            => roots.FirstOrDefault(root => root.Kind == rootKind)?.Descendants().FirstOrDefault(match);
    }

    // Upstream's WorktreeNode.ApplyStyle: a locked worktree may be missing on purpose (on a removable drive), so the lock
    // wins.
    private static string WorktreeImage(WorktreeInfo worktree)
        => worktree.IsLocked ? "Lock"
            : worktree.IsDeleted || worktree.IsPrunable ? "DeleteFile"
            : "WorkTree";

    // Upstream's WorktreeNode.GetToolTipText, which translates the lock's and the prune's texts only.
    private static string WorktreeToolTip(WorktreeInfo worktree, bool isCurrent, Func<string, string> translate)
    {
        string? shortSha = worktree.Sha1 is { Length: >= ShortHashLength } sha1 ? sha1[..ShortHashLength] : worktree.Sha1;
        string status = isCurrent ? " (current)" : worktree.IsDeleted ? " (deleted)" : "";
        string branch = worktree.HeadType switch
        {
            GitWorktreeHeadType.Bare => "bare",
            GitWorktreeHeadType.Detached => $"detached at {shortSha}",
            _ => worktree.Branch ?? "unknown",
        };
        List<string> lines = [$"{worktree.Path}{status}", $"Branch: {branch}"];
        if (shortSha is not null)
        {
            lines.Add($"HEAD: {shortSha}");
        }

        if (worktree.IsLocked)
        {
            lines.Add(worktree.LockReason is { } reason
                ? string.Format(translate(WorktreeLockedWithReasonText), reason)
                : translate(WorktreeLockedText));
        }

        if (worktree.IsPrunable)
        {
            lines.Add(string.Format(translate(WorktreePrunableText), worktree.PrunableReason));
        }

        return string.Join('\n', lines);
    }

    /// <summary>
    ///  Keeps the expanded state of the nodes that were in <paramref name="previous"/>, as upstream's tree keeps it across
    ///  a refresh; new nodes keep their default.
    /// </summary>
    public static void KeepExpansion(IEnumerable<RepoObjectNode> previous, IEnumerable<RepoObjectNode> next)
    {
        RepoObjectNode[] previousNodes = [.. previous.SelectMany(root => root.Descendants())];
        Dictionary<string, bool> expanded = previousNodes
            .Where(node => node.Children.Count > 0)
            .GroupBy(node => node.Key)
            .ToDictionary(group => group.Key, group => group.First().IsExpanded);

        // Upstream's WorktreeTree.RestoreFolders (dd34edf6c): after a refresh a worktree folder new to the tree is expanded
        // only when it holds a folder that was expanded, as when an expanded chain "a/b" is split into "a" and "b".
        bool hadWorktrees = previousNodes.Any(node => node.Kind == RepoObjectKind.WorktreesRoot);
        string[] expandedFolders =
        [
            .. previousNodes.Where(node => node.IsExpanded).Select(node => node.Item).OfType<WorktreeFolderInfo>()
                .Select(folder => folder.Directory)
        ];
        foreach (RepoObjectNode node in next.SelectMany(root => root.Descendants()))
        {
            if (expanded.TryGetValue(node.Key, out bool isExpanded))
            {
                node.IsExpanded = isExpanded;
            }
            else if (hadWorktrees && node.Item is WorktreeFolderInfo folder)
            {
                node.IsExpanded = expandedFolders.Any(directory => IsInDirectory(directory, folder.Directory));
            }
        }

        static bool IsInDirectory(string path, string directory)
            => path.Length > directory.Length && path[directory.Length] == Path.DirectorySeparatorChar
               && path.StartsWith(directory, StringComparison.Ordinal);
    }

    /// <summary>
    ///  The revision upstream's <c>OnSelected</c> goes to in the grid when <paramref name="node"/> is selected
    ///  (<c>GoToRevision</c>): a branch's name (local or remote), a tag's, a stash's commit and a worktree's checked-out commit;
    ///  <see langword="null"/> for the other nodes. With <paramref name="relatedBranch"/> (upstream's Alt) a branch with a
    ///  <see cref="RepoObjectNode.RelatedBranch"/> goes to that one (<c>BaseBranchLeafNode.SelectRevision</c>).
    /// </summary>
    public static string? RevisionOf(RepoObjectNode node, bool relatedBranch = false)
        => node switch
        {
            { Kind: RepoObjectKind.LocalBranch or RepoObjectKind.RemoteBranch, RelatedBranch: { } related }
                when relatedBranch => related,
            { Kind: RepoObjectKind.LocalBranch or RepoObjectKind.RemoteBranch, Branch: { } branch } => branch.Name,
            { Kind: RepoObjectKind.Tag, Item: string tag } => tag,
            { Kind: RepoObjectKind.Stash, Item: StashInfo stash } => stash.Name,
            { Kind: RepoObjectKind.Worktree, Item: WorktreeInfo { Sha1: { Length: > 0 } sha1 } } => sha1,
            { Kind: RepoObjectKind.Bisect, Item: BisectRef bisect } => bisect.Sha,
            _ => null,
        };

    /// <summary>
    ///  Upstream's <c>SelectionChanged</c> returns at once when nothing is selected in the grid or in the tree, or when the
    ///  grid's one selected commit is the one of the branch or tag selected in the tree (the grid followed the tree); the
    ///  merged branches stay as they were.
    /// </summary>
    /// <param name="selected">The grid's selected commits, the latest selected first.</param>
    /// <param name="node">The node selected in the tree.</param>
    public static bool KeepsMerged(IReadOnlyList<CommitRow> selected, RepoObjectNode? node)
        => (selected.Count == 0 && node is null)
           || (selected.Count == 1 && node is not null && CompleteNameOf(node) is { } name
               && (selected[0].Labels ?? []).Any(label => CompleteNameOf(label) == name));

    /// <summary>
    ///  The commit upstream's <c>SelectionChanged</c> asks <c>git branch -a --merged</c> about: the latest selected one, HEAD
    ///  for an artificial commit; <see langword="null"/> when none is selected, which clears every branch's merged state.
    /// </summary>
    /// <param name="selected">The grid's selected commits, the latest selected first.</param>
    public static string? MergedBranchesCommit(IReadOnlyList<CommitRow> selected)
        => selected.Count == 0 ? null
            : ArtificialCommits.IsArtificial(selected[0].Hash) ? HeadRevision
            : selected[0].Hash;

    /// <summary>
    ///  Upstream's end of <c>SelectionChanged</c>: the local and remote branches in <paramref name="merged"/> (full ref
    ///  names, as <c>git branch -a --merged --format=%(refname)</c> lists them) get upstream's merged image and tooltip,
    ///  except the ones at the <paramref name="selected"/> commit itself; the other branches lose them.
    /// </summary>
    public static void ShowMerged(IEnumerable<RepoObjectNode> roots, IEnumerable<string> merged, CommitRow? selected,
        Func<string, string> translate)
    {
        HashSet<string> names = new(merged, StringComparer.Ordinal);
        foreach (RefLabel label in selected?.Labels ?? [])
        {
            if (CompleteNameOf(label) is { } name)
            {
                names.Remove(name);
            }
        }

        string text = translate(ContainedInCurrentCommitText);
        foreach (RepoObjectNode node in roots.SelectMany(root => root.Descendants()))
        {
            if (node.Kind is RepoObjectKind.LocalBranch or RepoObjectKind.RemoteBranch)
            {
                node.SetMerged(CompleteNameOf(node) is { } name && names.Contains(name) ? string.Format(text, node.Name) : null);
            }
        }
    }

    /// <summary>
    ///  Upstream's <c>BaseRevisionTree.UpdateVisibility</c> after the grid has loaded: a local or remote branch, a tag, a
    ///  stash or a bisect ref whose commit is not among <paramref name="loaded"/> (the grid's rows) is hidden; the others
    ///  are shown. The
    ///  rows' labels name every ref at their commit, and a stash row its stash, which stands in for upstream's check of
    ///  the node's object id (<c>ICheckRefs.Contains</c>). A hidden branch gets upstream's <c>InvisibleCommit</c> tooltip
    ///  with its full name.
    /// </summary>
    public static void ShowHidden(IEnumerable<RepoObjectNode> roots, IEnumerable<CommitRow> loaded,
        Func<string, string> translate)
    {
        HashSet<string> refs = new(StringComparer.Ordinal);
        HashSet<string> stashes = new(StringComparer.Ordinal);
        HashSet<string> commits = new(StringComparer.Ordinal);
        foreach (CommitRow row in loaded)
        {
            commits.Add(row.Hash);
            foreach (RefLabel label in row.Labels ?? [])
            {
                if (CompleteNameOf(label) is { } name)
                {
                    refs.Add(name);
                }
            }

            if (row.StashLabel is { } stash)
            {
                stashes.Add(stash);
            }
        }

        string text = translate(InvisibleCommitText);
        foreach (RepoObjectNode node in roots.SelectMany(root => root.Descendants()))
        {
            bool refHidden = CompleteNameOf(node) is not { } refName || !refs.Contains(refName);
            switch (node)
            {
                case { Kind: RepoObjectKind.LocalBranch or RepoObjectKind.RemoteBranch, Branch: { } branch }:
                    node.SetHidden(refHidden, string.Format(text, branch.Name));
                    break;
                case { Kind: RepoObjectKind.Tag }:
                    node.SetHidden(refHidden, hiddenToolTip: null);
                    break;
                case { Kind: RepoObjectKind.Stash, Item: StashInfo stash }:
                    node.SetHidden(!stashes.Contains(stash.Name), hiddenToolTip: null);
                    break;
                case { Kind: RepoObjectKind.Bisect, Item: BisectRef bisect }:
                    node.SetHidden(!commits.Contains(bisect.Sha), hiddenToolTip: null);
                    break;
            }
        }
    }

    /// <summary>
    ///  The nodes from a root down to <paramref name="node"/>, so a view can expand them.
    /// </summary>
    public static IReadOnlyList<RepoObjectNode> PathTo(IReadOnlyList<RepoObjectNode> roots, RepoObjectNode node)
    {
        foreach (RepoObjectNode root in roots)
        {
            List<RepoObjectNode> path = [];
            if (Find(root, path))
            {
                return path;
            }
        }

        return [];

        bool Find(RepoObjectNode parent, List<RepoObjectNode> path)
        {
            path.Add(parent);
            if (parent == node || parent.Children.Any(child => Find(child, path)))
            {
                return true;
            }

            path.RemoveAt(path.Count - 1);
            return false;
        }
    }

    // Upstream's RemoteRepoNode image: the host's logo for GitHub, Bitbucket and Azure DevOps.
    public static string RemoteImage(string? url)
        => url is null ? "Remote"
            : url.Contains("github.com", StringComparison.Ordinal) ? "GitHub"
            : url.Contains("bitbucket.", StringComparison.Ordinal) ? "BitBucket"
            : url.Contains("visualstudio.com", StringComparison.Ordinal) || url.Contains("dev.azure.com", StringComparison.Ordinal)
                ? "VisualStudioTeamServices"
                : "Remote";

    // A branch's or tag's full ref name (upstream's IGitRef.CompleteName).
    private static string? CompleteNameOf(RepoObjectNode node)
        => node switch
        {
            { Kind: RepoObjectKind.LocalBranch, Branch: { } branch } => GitRefName.RefsHeadsPrefix + branch.Name,
            { Kind: RepoObjectKind.RemoteBranch, Branch: { } branch } => GitRefName.RefsRemotesPrefix + branch.Name,
            { Kind: RepoObjectKind.Tag, Item: string tag } => GitRefName.RefsTagsPrefix + tag,
            _ => null,
        };

    private static string? CompleteNameOf(RefLabel label)
        => label.Kind switch
        {
            RefKind.Branch => GitRefName.RefsHeadsPrefix + label.Name,
            RefKind.RemoteBranch => GitRefName.RefsRemotesPrefix + label.Name,
            RefKind.Tag => GitRefName.RefsTagsPrefix + label.Name,
            _ => null,
        };

    // Upstream's SubmoduleTree.AddTopAndNodesToTree: the top project, below it a folder for each folder of the submodules'
    // paths below the top project that is not a submodule, the submodules as leaves of their folders and projects, and
    // chains of single folders compacted into one ("extension/src/test"). Everything starts expanded, as upstream's
    // ExpandAll on the first fill.
    private static void AddSubmodules(RepoObjectNode root, SubmoduleStructure structure)
    {
        SubmodulePathNode top = new(structure.Top.Text, structure.Top, "");
        Dictionary<string, SubmodulePathNode> pathToNodes = [];
        List<(SubmodulePathNode Node, string[] Parts)> submodules = [];
        foreach (SubmoduleProject submodule in structure.Submodules)
        {
            string path = submodule.SuperPath.SubstringAfter(structure.Top.Path).ToPosixPath() + submodule.LocalPath;
            SubmodulePathNode node = new(submodule.Name, submodule, path);
            pathToNodes[path] = node;
            submodules.Add((node, path.Split('/')));
        }

        foreach ((_, string[] parts) in submodules)
        {
            for (int i = 0; i < parts.Length - 1; ++i)
            {
                string path = string.Join("/", parts.Take(i + 1));
                pathToNodes.TryAdd(path, new SubmodulePathNode(parts[i], project: null, path));
            }
        }

        HashSet<SubmodulePathNode> inTree = [];
        foreach ((_, string[] parts) in submodules)
        {
            SubmodulePathNode parent = top;
            for (int i = 0; i < parts.Length; ++i)
            {
                SubmodulePathNode node = pathToNodes[string.Join("/", parts.Take(i + 1))];
                if (inTree.Add(node))
                {
                    parent.Children.Add(node);
                }

                parent = node;
            }
        }

        root.Children.Add(ToRepoObjectNode(top, root.Key));
        return;

        static RepoObjectNode ToRepoObjectNode(SubmodulePathNode node, string rootKey)
        {
            // Upstream's SubmoduleFolderNode.CompactSingleChildFolders.
            string name = node.Name;
            List<SubmodulePathNode> children = node.Children;
            string path = node.Path;
            while (node.Project is null && children is [{ Project: null } folder])
            {
                name += "/" + folder.Name;
                children = folder.Children;
                path = folder.Path;
            }

            RepoObjectNode result = node.Project is { } project
                ? new RepoObjectNode(RepoObjectKind.Submodule, project.DisplayText, project.Image, project, isExpanded: true)
                {
                    Key = $"{rootKey}/{(path.Length == 0 ? project.Path : path)}",
                    IsBold = project.IsCurrent,
                    ToolTip = project.ToolTip,
                }
                : new RepoObjectNode(RepoObjectKind.SubmoduleFolder, name, "FolderClosed", path, isExpanded: true)
                {
                    Key = $"{rootKey}/{path}/",
                    IsItalic = true,
                };
            result.Children.AddRange(children.Select(child => ToRepoObjectNode(child, rootKey)));
            return result;
        }
    }

    // A submodule, or a folder of the submodules' paths (Project null), while upstream's tree of them is built.
    private sealed class SubmodulePathNode(string name, SubmoduleProject? project, string path)
    {
        public string Name { get; } = name;

        public SubmoduleProject? Project { get; } = project;

        public string Path { get; } = path;

        public List<SubmodulePathNode> Children { get; } = [];
    }

    // The branch trees as BranchTree groups them (upstream's prioritized branches and remotes first), with upstream's
    // images, the current branch in bold and the ahead and behind counts; remotes without branches are listed too.
    private static void AddBranches(RepoObjectNode root, RepoObjects objects, RefSorting? sorting,
        Func<string, string> translate)
    {
        IReadOnlyList<BranchTreeNode> groups = BranchTree.Build(objects.Branches, sorting);
        if (root.Kind == RepoObjectKind.BranchesRoot)
        {
            foreach (BranchTreeNode child in groups.First(group => group.Name == BranchTree.LocalGroupName).Children)
            {
                root.Children.Add(Convert(child, root.Key, "", objects));
            }

            return;
        }

        BranchTreeNode? remotes = groups.FirstOrDefault(group => group.Name == BranchTree.RemoteGroupName);
        foreach (BranchTreeNode remote in remotes?.Children ?? [])
        {
            root.Children.Add(RemoteNode(remote.Name, root.Key, objects, remote.Children, remote.IsExpanded));
        }

        foreach (string name in objects.Remotes.Where(name => root.Children.All(remote => remote.Name != name)).Order(StringComparer.Ordinal))
        {
            root.Children.Add(RemoteNode(name, root.Key, objects, [], isExpanded: true));
        }

        // Upstream's RemoteBranchTree: the inactive remotes last, in a folder of their own.
        if (objects.InactiveRemotes is { Count: > 0 } inactiveRemotes)
        {
            RepoObjectNode folder = new(RepoObjectKind.InactiveRemotes, translate(InactiveText), "EyeClosed")
            {
                Key = $"{root.Key}/{InactiveText}",
            };
            foreach (string name in inactiveRemotes.Order(StringComparer.Ordinal))
            {
                folder.Children.Add(RemoteNode(name, folder.Key, objects, [], isExpanded: false, isInactive: true));
            }

            root.Children.Add(folder);
        }
    }

    private static RepoObjectNode RemoteNode(string name, string parentKey, RepoObjects objects,
        IReadOnlyList<BranchTreeNode> branches, bool isExpanded, bool isInactive = false)
    {
        objects.RemoteUrls.TryGetValue(name, out string? url);
        RepoObjectNode node = new(RepoObjectKind.Remote, name, RemoteImage(url), name, isExpanded)
        {
            Key = $"{parentKey}/{name}",
            ToolTip = url,
            IsInactive = isInactive,
        };
        foreach (BranchTreeNode branch in branches)
        {
            node.Children.Add(Convert(branch, node.Key, "", objects));
        }

        return node;
    }

    private static RepoObjectNode Convert(BranchTreeNode node, string parentKey, string folderPath, RepoObjects objects)
    {
        string key = $"{parentKey}/{node.Name}";
        if (node.Branch is { } branch)
        {
            objects.AheadBehind.TryGetValue(branch.Name, out string? aheadBehind);
            return new RepoObjectNode(branch.IsRemote ? RepoObjectKind.RemoteBranch : RepoObjectKind.LocalBranch,
                node.Name, branch.IsRemote ? "BranchRemote" : "BranchLocal", branch)
            {
                Key = key,
                IsBold = branch.IsCurrent,
                AheadBehind = aheadBehind,
                RelatedBranch = objects.RelatedBranches?.GetValueOrDefault(branch.Name),
            };
        }

        string path = folderPath.Length == 0 ? node.Name : $"{folderPath}/{node.Name}";
        RepoObjectNode folder = new(RepoObjectKind.Folder, node.Name, "BranchFolder", path, node.IsExpanded) { Key = key };
        foreach (BranchTreeNode child in node.Children)
        {
            folder.Children.Add(Convert(child, key, path, objects));
        }

        return folder;
    }

    // Upstream's BaseRefTree: a name with '/' sits in folders.
    // Upstream's FillWorktreeTree (dd34edf6c): each worktree in its folders, a chain of folders that each hold only the
    // next one shown as one ("a/b/c"), as the Submodules tree does; the folders of the current worktree are expanded, as
    // upstream's PostFillTreeViewNode does on the first fill.
    private static void AddWorktrees(RepoObjectNode root, RepoObjects objects, Func<string, string> translate)
    {
        Dictionary<string, HashSet<string>> folderChildren = new(StringComparer.Ordinal);
        foreach (WorktreeInfo worktree in objects.Worktrees)
        {
            IReadOnlyList<string> folders = worktree.TreeFolders;
            string path = "";
            for (int i = 0; i < folders.Count; i++)
            {
                path = i == 0 ? folders[i] : $"{path}/{folders[i]}";
                if (!folderChildren.TryGetValue(path, out HashSet<string>? children))
                {
                    folderChildren.Add(path, children = new(StringComparer.Ordinal));
                }

                // A folder's entry ends with "/", which tells it from a worktree of the same name.
                children.Add(i < folders.Count - 1 ? $"{folders[i + 1]}/" : worktree.Path);
            }
        }

        Dictionary<string, RepoObjectNode> folderNodes = new(StringComparer.Ordinal);
        foreach (WorktreeInfo worktree in objects.Worktrees)
        {
            bool isCurrent = RecentRepositoryPaths.Same(worktree.Path, objects.RepositoryPath);
            IReadOnlyList<string> folders = worktree.TreeFolders;
            RepoObjectNode parent = root;
            string path = "";
            string name = "";
            for (int i = 0; i < folders.Count; i++)
            {
                path = i == 0 ? folders[i] : $"{path}/{folders[i]}";
                name = name.Length == 0 ? folders[i] : $"{name}/{folders[i]}";
                if (folderChildren[path] is { Count: 1 } children && children.First().EndsWith('/'))
                {
                    continue;
                }

                if (!folderNodes.TryGetValue(path, out RepoObjectNode? folder))
                {
                    // The folders are the last folders of the worktree's path.
                    string directory = AncestorDirectory(worktree.Path, levels: folders.Count - i);
                    folder = new RepoObjectNode(RepoObjectKind.WorktreeFolder, name, "BranchFolder",
                        new WorktreeFolderInfo(path, directory)) { Key = $"{root.Key}/{directory}/" };
                    folderNodes.Add(path, folder);
                    parent.Children.Add(folder);
                }

                folder.IsExpanded |= isCurrent;
                parent = folder;
                name = "";
            }

            parent.Children.Add(new RepoObjectNode(RepoObjectKind.Worktree, worktree.TreeText ?? worktree.Display,
                WorktreeImage(worktree), worktree)
            {
                Key = $"{root.Key}/{worktree.Path}",
                IsBold = isCurrent,
                IsDimmed = worktree.IsDeleted || worktree.IsPrunable,
                ToolTip = WorktreeToolTip(worktree, isCurrent, translate),
            });
        }

        static string AncestorDirectory(string path, int levels)
        {
            string directory = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            for (int i = 0; i < levels; i++)
            {
                directory = Path.GetDirectoryName(directory) ?? directory;
            }

            return directory;
        }
    }

    private static void AddInFolders(RepoObjectNode root, string name, object item, RepoObjectKind kind, string image)
    {
        string[] parts = name.Split('/');
        RepoObjectNode parent = root;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            string path = string.Join('/', parts[..(i + 1)]);
            RepoObjectNode? folder = parent.Children.FirstOrDefault(child => child.Kind == RepoObjectKind.Folder && child.Name == parts[i]);
            if (folder is null)
            {
                folder = new RepoObjectNode(RepoObjectKind.Folder, parts[i], "BranchFolder", path) { Key = $"{root.Key}/{path}/" };
                parent.Children.Add(folder);
            }

            parent = folder;
        }

        parent.Children.Add(new RepoObjectNode(kind, parts[^1], image, item) { Key = $"{root.Key}/{name}" });
    }
}
