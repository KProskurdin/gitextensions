using GitExtensions.Extensibility.Git;

namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  Reads the state of a repository: current branch, branches, changed files, stashes and tags. Implementations run the work off the calling thread.
/// </summary>
public interface IRepositoryService
{
    Task<RepositorySnapshot> GetSnapshotAsync(string repositoryPath);

    /// <summary>
    ///  The changed files alone, as <see cref="RepositorySnapshot.Changes"/> holds them; upstream's commit window reads only
    ///  these after staging. By default the whole snapshot is read.
    /// </summary>
    async Task<IReadOnlyList<FileChange>> GetChangesAsync(string repositoryPath)
        => (await GetSnapshotAsync(repositoryPath)).Changes;

    /// <summary>
    ///  The message of the commit at HEAD, as written, so an amend can start from it.
    /// </summary>
    Task<string> GetHeadMessageAsync(string repositoryPath);

    /// <summary>
    ///  The repository's worktrees, the main one first, as git lists them.
    /// </summary>
    Task<IReadOnlyList<WorktreeInfo>> GetWorktreesAsync(string repositoryPath);
}

/// <summary>
///  The state of a repository. <see cref="IsRebasing"/>, <see cref="IsMerging"/>, <see cref="IsApplyingPatch"/> and
///  <see cref="IsBisecting"/> follow upstream's <c>GitModule.InTheMiddleOf*</c> checks: a <c>git am</c> session is a patch,
///  not a rebase, although both keep their state in rebase-apply.
/// </summary>
/// <param name="AheadBehind">Upstream's left panel ahead and behind texts (<c>AheadBehindData.ToDisplay</c>) by branch
/// name: a local branch by its name, a remote branch tracked by one by its name with the remote ("origin/main").</param>
/// <param name="RemoteUrls">The fetch URL of each remote, by its name, the inactive ones included.</param>
/// <param name="UserEmail">The effective <c>user.email</c>, whose commits the grid highlights until one is selected.</param>
/// <param name="InactiveRemotes">The remotes upstream's <c>FormRemotes</c> deactivated (kept in .git/config, invisible to
/// git), which upstream's left panel lists apart.</param>
/// <param name="RemoteColors">The colors set on remotes in upstream's remotes window, by remote name, which the grid's
/// labels of their branches take (upstream's <c>GitModule.GetRemoteColors</c>).</param>
/// <param name="RelatedBranches">Upstream's <c>BaseBranchLeafNode.RelatedBranch</c>, by the branch names of
/// <paramref name="AheadBehind"/>: a local branch's upstream, a remote branch's local branch, as full ref names.</param>
/// <param name="IsBareRepository">The repository has no working tree (upstream's <c>GitModule.IsBareRepository</c>): it
/// has no status and no stashes, and upstream's browse window turns off the commands that need a working tree.</param>
public sealed record RepositorySnapshot(
    string? CurrentBranch,
    IReadOnlyList<BranchInfo> Branches,
    IReadOnlyList<FileChange> Changes,
    bool IsMerging,
    IReadOnlyList<StashInfo> Stashes,
    IReadOnlyList<string> Tags,
    bool IsRebasing,
    IReadOnlyList<string>? Remotes = null,
    SyncStatus? Sync = null,
    string? TrackingRemote = null,
    IReadOnlyList<SubmoduleInfo>? Submodules = null,
    bool IsApplyingPatch = false,
    bool IsBisecting = false,
    IReadOnlyDictionary<string, string>? AheadBehind = null,
    IReadOnlyList<WorktreeInfo>? Worktrees = null,
    IReadOnlyDictionary<string, string>? RemoteUrls = null,
    string? UserEmail = null,
    IReadOnlyList<string>? InactiveRemotes = null,
    IReadOnlyDictionary<string, System.Drawing.Color>? RemoteColors = null,
    IReadOnlyDictionary<string, string>? RelatedBranches = null,
    IReadOnlyList<BisectRef>? BisectRefs = null,
    bool IsBareRepository = false);

/// <summary>
///  Commits the current branch has that its upstream lacks (<see cref="Ahead"/>) and the reverse (<see cref="Behind"/>).
/// </summary>
public sealed record SyncStatus(int Ahead, int Behind);

public sealed record BranchInfo(string Name, bool IsRemote, bool IsCurrent)
{
    public string Display => IsCurrent ? $"* {Name}" : Name;
}

/// <summary>
///  A stash entry. <see cref="Name"/> is the reference git accepts, e.g. "stash@{0}".
/// </summary>
public sealed record StashInfo(string Name, string Message)
{
    private const string RefPrefix = "stash";

    public string Display => $"{Name}: {Message}";

    /// <summary>
    ///  Upstream's left panel text of a stash (<c>StashNode.DisplayName</c>): "@{0}: message".
    /// </summary>
    public string TreeText => Name.StartsWith(RefPrefix, StringComparison.Ordinal) ? Display[RefPrefix.Length..] : Display;
}

public enum ChangeKind
{
    Added,
    Modified,
    Deleted,
    Renamed,
    Untracked,
    Conflict
}

public sealed record FileChange(string Path, ChangeKind Kind, bool Staged)
{
    /// <summary>
    ///  Upstream's <c>GitItemStatus.OldName</c>: the name a renamed file had.
    /// </summary>
    public string? OldPath { get; init; }

    /// <summary>
    ///  The paths upstream's <c>BatchUnstageFiles</c> takes out of the index for this file: a rename is also the removal of its
    ///  old name, which would otherwise stay staged.
    /// </summary>
    public IEnumerable<string> IndexPaths => Kind == ChangeKind.Renamed && OldPath is { } oldPath ? [Path, oldPath] : [Path];

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsSkipWorktree</c>: git's skip-worktree flag of the file in the index.
    /// </summary>
    public bool IsSkipWorktree { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsAssumeUnchanged</c>: git's assume-unchanged flag of the file in the index.
    /// </summary>
    public bool IsAssumeUnchanged { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsSubmodule</c>: the entry is a submodule.
    /// </summary>
    public bool IsSubmodule { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsChanged</c> of a submodule: its commit changed.
    /// </summary>
    public bool IsSubmoduleChanged { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsDirty</c> of a submodule: it has changes of its own (modified or untracked files).
    /// </summary>
    public bool IsSubmoduleDirty { get; init; }

    /// <summary>
    ///  Whether a renamed file has other content too: upstream's <c>GetItemImageKey</c> shows it as a changed one.
    /// </summary>
    public bool IsRenamedAndChanged { get; init; }

    public string Display => $"{Kind}{(Staged ? " (staged)" : "")}: {Path}";

    /// <summary>
    ///  The entry in a list that already separates staged from unstaged changes, e.g. "Modified: a.txt".
    /// </summary>
    public string Label => $"{Kind}: {Path}";

    /// <summary>
    ///  The name of upstream's status image for the file (<see cref="FileStatusList.ImageFor"/>); a changed submodule has
    ///  the image upstream shows until it knows how far the submodule moved.
    /// </summary>
    public string Image => IsSubmodule && Kind is ChangeKind.Modified or ChangeKind.Renamed
        ? IsSubmoduleDirty ? "SubmoduleDirty" : "SubmodulesManage"
        : FileStatusList.ImageFor(IsRenamedAndChanged ? ChangeKind.Modified : Kind);
}

/// <summary>
///  A worktree of the repository. The main worktree (the first git lists) holds the repository and cannot be removed.
///  <see cref="HeadType"/>, <see cref="Branch"/> and <see cref="Sha1"/> are upstream's <c>GitWorktree</c> fields.
/// </summary>
public sealed record WorktreeInfo(string Path, string Display, bool IsMain, bool IsDeleted,
    GitWorktreeHeadType HeadType = GitWorktreeHeadType.Branch, string? Branch = null, string? Sha1 = null)
{
    /// <summary>
    ///  The left panel's text (upstream's <c>WorktreeNode.DisplayText</c>): the <see cref="WorktreeTreeNames"/> name and
    ///  the branch, such as "demo (master)"; <see cref="Display"/> when it is not set.
    /// </summary>
    public string? TreeText { get; init; }

    /// <summary>
    ///  Upstream's folders of the worktree in the left panel (dd34edf6c, <see cref="WorktreeTreeNames.Split"/>), outermost
    ///  first; none for a worktree at the top level.
    /// </summary>
    public IReadOnlyList<string> TreeFolders { get; init; } = [];

    /// <summary>
    ///  Upstream's <c>GitWorktree.IsLocked</c> with its <c>LockReason</c>: kept by <c>git worktree lock</c>.
    /// </summary>
    public bool IsLocked { get; init; }

    public string? LockReason { get; init; }

    /// <summary>
    ///  Upstream's <c>GitWorktree.IsPrunable</c> with its <c>PrunableReason</c>: <c>git worktree prune</c> would remove it.
    /// </summary>
    public bool IsPrunable { get; init; }

    public string? PrunableReason { get; init; }
}

/// <summary>
///  A submodule listed in .gitmodules (upstream's <c>GitModule.GetSubmodulesLocalPaths</c>). Its status is not read here:
///  <c>git submodule status</c> takes seconds in a repository with a few submodules, and the windows that show a status
///  read it themselves.
/// </summary>
public sealed record SubmoduleInfo(string Path);
