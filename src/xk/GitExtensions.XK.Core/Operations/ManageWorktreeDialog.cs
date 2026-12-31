using GitExtensions.Extensibility.Git;
using GitExtensions.XK.Core.Platform;
using GitExtensions.XK.Core.Repository;

namespace GitExtensions.XK.Core.Operations;

/// <summary>
///  Upstream's <c>FormManageWorktree</c> without its window: which worktrees can be opened, deleted or pruned, and the
///  texts of upstream's <c>GitUICommands.WorktreeSwitch</c>, <c>WorktreeDelete</c> and the browse window's worktree
///  drop-down.
/// </summary>
public static class ManageWorktreeDialog
{
    // Upstream's TranslatedStrings.
    public const string SwitchCaption = "Open worktree";
    public const string DeleteQuestion = "Are you sure you want to delete the worktree at {0}?";
    public const string DeleteCaption = "Delete worktree";
    public const string CannotBeUndone = "This action cannot be undone.";
    public const string DeleteFailed = "Failed to delete worktree: {0}";
    public const string DeleteMainWorktreeRefused = "{0} is the main worktree of the repository.\n\nDeleting it would delete the repository itself, with all of its branches and stashes, so git refuses to remove it as well.";
    public const string DirectoryNotFound = "Worktree directory does not exist: {0}";
    public const string CreateWorktree = "Create worktree...";
    public const string PruneWorktrees = "Prune worktrees";
    public const string ManageWorktrees = "Manage worktrees...";
    public const string Error = "Error";

    /// <summary>
    ///  Upstream enables "Prune deleted worktrees" only when a worktree other than the main one has lost its folder
    ///  or git itself finds one to prune.
    /// </summary>
    public static bool CanPrune(IReadOnlyList<WorktreeInfo> worktrees)
        => worktrees.Skip(1).Any(worktree => worktree.IsDeleted || worktree.IsPrunable);

    /// <summary>
    ///  Upstream's <c>CanActOnSelectedWorkspace</c>: the <paramref name="selected"/> worktree when it is another one than
    ///  the one open and its folder still exists, and the repository has more than one of <paramref name="worktrees"/>.
    /// </summary>
    public static bool CanOpen(IReadOnlyList<WorktreeInfo> worktrees, WorktreeInfo? selected, string workingDirectory)
        => worktrees.Count > 1 && selected is { IsDeleted: false } && !IsCurrent(selected, workingDirectory);

    /// <summary>
    ///  Upstream's <c>CanDeleteSelectedWorkspace</c>: as <see cref="CanOpen"/>, but never the main worktree, the first one,
    ///  which holds the repository; it is told by the worktree, not its row, which the filter moves (3bc4dfdf9).
    /// </summary>
    public static bool CanDelete(IReadOnlyList<WorktreeInfo> worktrees, WorktreeInfo? selected, string workingDirectory)
        => CanOpen(worktrees, selected, workingDirectory) && !ReferenceEquals(selected, worktrees[0]);

    /// <summary>
    ///  Upstream's <c>MatchesFilter</c> (3bc4dfdf9): the filter's text in the worktree's path or branch, case ignored.
    /// </summary>
    public static bool Matches(WorktreeInfo worktree, string filter)
        => worktree.Path.Contains(filter, StringComparison.OrdinalIgnoreCase)
           || worktree.Branch?.Contains(filter, StringComparison.OrdinalIgnoreCase) is true;

    /// <summary>
    ///  Upstream's <c>ShowWorktrees</c> (3bc4dfdf9): the row to select among the <paramref name="shown"/> worktrees, that
    ///  of <paramref name="selected"/> while it is shown, else the open worktree's, else the first; -1 for none. A reload
    ///  reads new worktrees, so it selects the open one again, as upstream does.
    /// </summary>
    public static int RowToSelect(IReadOnlyList<WorktreeInfo> shown, WorktreeInfo? selected, string workingDirectory)
    {
        int row = shown.ToList().FindIndex(worktree => ReferenceEquals(worktree, selected));
        if (row < 0)
        {
            row = shown.ToList().FindIndex(worktree => IsCurrent(worktree, workingDirectory));
        }

        return row < 0 && shown.Count > 0 ? 0 : row;
    }

    /// <summary>
    ///  Upstream's guard in <c>WorktreeDelete</c> (065da3680): only the main worktree keeps the repository in a ".git"
    ///  folder, a linked one has a ".git" file. It compares no paths, so it holds where the open worktree is not
    ///  recognised, e.g. a repository opened through a link.
    /// </summary>
    public static bool IsMainWorktreeFolder(string worktreePath) => Directory.Exists(Path.Combine(worktreePath, ".git"));

    /// <summary>
    ///  Upstream's <c>IsCurrentlyOpenedWorktree</c>; the trailing separator trimmed is the OS's, where upstream trims '\'.
    ///  Links are followed: git prints the real folder, and a repository opened through a link must still count as open,
    ///  or <see cref="CanDelete"/> would offer to delete it.
    /// </summary>
    public static bool IsCurrent(WorktreeInfo worktree, string workingDirectory)
        => string.Equals(FullPath(worktree.Path), FullPath(workingDirectory),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>
    ///  The browse window's drop-down item: the folder's name with upstream's <c>GitWorktree.GetDisplayName</c>.
    /// </summary>
    public static string MenuText(WorktreeInfo worktree)
        => new GitWorktree(worktree.Path, worktree.HeadType, worktree.Sha1, worktree.Branch, worktree.IsDeleted)
            .GetDisplayName(Path.GetFileName(Path.TrimEndingDirectorySeparator(worktree.Path)));

    /// <summary>
    ///  Whether the browse window's drop-down shows the same for both lists, so an open menu need not be filled again.
    /// </summary>
    public static bool HasSameMenu(IEnumerable<WorktreeInfo> first, IEnumerable<WorktreeInfo> second)
    {
        return first.Select(MenuItem).SequenceEqual(second.Select(MenuItem));

        static (string Text, string Path, bool IsDeleted) MenuItem(WorktreeInfo worktree)
            => (MenuText(worktree), worktree.Path, worktree.IsDeleted);
    }

    /// <summary>
    ///  Where upstream's create starts: the main worktree's folder, or the open repository's when there is none.
    /// </summary>
    public static string MainWorktreePath(IReadOnlyList<WorktreeInfo> worktrees, string workingDirectory)
        => worktrees.Count > 0 ? worktrees[0].Path : workingDirectory;

    private static string FullPath(string path) => Path.TrimEndingDirectorySeparator(RealPath.Resolve(path));
}
