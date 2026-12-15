namespace GitExtensions.Xplat.Core.Operations;

/// <summary>
///  What a failed git command left to solve, as upstream's <c>FormPull.CheckMergeConflictsOnError</c> and
///  <c>MergeConflictHandler</c> tell it.
/// </summary>
public enum ConflictStop
{
    /// <summary>Nothing: the command failed for another reason.</summary>
    None,

    /// <summary>A rebase that stopped, which upstream continues in its rebase dialog.</summary>
    Rebase,

    /// <summary>Unresolved files, which upstream offers to solve.</summary>
    Conflicts,
}

/// <summary>
///  How a pull ended.
/// </summary>
public enum PullOutcome
{
    /// <summary>The pull failed, was cancelled or did not run.</summary>
    Failed,

    /// <summary>The pull went through.</summary>
    Pulled,

    /// <summary>
    ///  The pull stopped on conflicts and the user was asked about them. As upstream, the scripts after a pull run, but
    ///  the pull does not count as completed, whether or not the conflicts are solved by now.
    /// </summary>
    StoppedOnConflicts,
}

/// <summary>
///  The windows upstream shows when a pull or a stash stopped on conflicts, which the app supplies.
/// </summary>
public interface IConflictPrompts
{
    /// <summary>
    ///  Upstream's <c>StartTheContinueRebaseDialog</c>: the rebase window on the stopped rebase; completes when it closes.
    /// </summary>
    Task ContinueRebaseAsync(string repositoryPath);

    /// <summary>
    ///  Upstream's <c>MergeConflictHandler.HandleMergeConflicts</c>: the question, then the conflicts window; completes
    ///  when they are closed.
    /// </summary>
    /// <param name="offerCommit">Whether the conflicts window offers to commit once everything is solved.</param>
    Task OfferToResolveConflictsAsync(string repositoryPath, bool offerCommit);
}
