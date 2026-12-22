using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  The questions upstream asks before an action, which the user can turn off (upstream's <c>ConfirmationsSettingsPage</c>).
///  Only those whose action the new shell has are listed.
/// </summary>
public enum Confirmation
{
    /// <summary>Upstream <c>DontConfirmAmend</c>: committing with Amend.</summary>
    Amend,

    /// <summary>Upstream <c>DontConfirmUndoLastCommit</c>: Commands > Undo last commit.</summary>
    UndoLastCommit,

    /// <summary>Upstream <c>DontConfirmCommitIfNoBranch</c>: committing while no branch is checked out.</summary>
    CommitWithoutBranch,

    /// <summary>Upstream <c>DontConfirmRebase</c>: rebasing on the selected commit from the grid.</summary>
    Rebase,

    /// <summary>Upstream <c>DontConfirmFetchAndPruneAll</c>: a fetch that prunes remote-tracking branches.</summary>
    FetchAndPrune,

    /// <summary>Upstream <c>DontConfirmPushNewBranch</c>: pushing a branch the remote does not have yet.</summary>
    PushNewBranch,

    /// <summary>Upstream <c>DontConfirmAddTrackingRef</c>: adding a tracking reference for a newly pushed branch.</summary>
    AddTrackingRef,

    /// <summary>Upstream <c>DontConfirmDeleteUnmergedBranch</c>: deleting a branch that is not merged.</summary>
    DeleteUnmergedBranch,

    /// <summary>Upstream <c>ConfirmBranchCheckout</c>: checking out a branch from the left panel. Off by default.</summary>
    BranchCheckout,

    /// <summary>Upstream <c>stashconfirmdropshow</c> (<c>DontConfirmStashDrop</c>): dropping a stash.</summary>
    StashDrop,

    /// <summary>
    ///  Upstream <c>AutoPopStashAfterCheckoutBranch</c>: popping the stash after a checkout that stashed. Three states.
    /// </summary>
    PopStashAfterCheckout,

    /// <summary>Upstream <c>AutoPopStashAfterPull</c>: popping the stash after a pull that stashed. Three states.</summary>
    PopStashAfterPull,

    /// <summary>
    ///  Upstream <c>dontConfirmUpdateSubmodulesOnCheckout</c>: initializing submodules after a pull. Three states.
    /// </summary>
    UpdateSubmodules,

    /// <summary>Upstream <c>DontConfirmSwitchWorktree</c>: opening another worktree in the window.</summary>
    SwitchWorktree,

    /// <summary>Upstream <c>DontConfirmResolveConflicts</c>: opening the conflicts window after a merge stopped on conflicts.</summary>
    ResolveConflicts,

    /// <summary>Upstream <c>DontConfirmCommitAfterConflictsResolved</c>: offering to commit once every conflict is resolved.</summary>
    CommitAfterConflictsResolved,

    /// <summary>Upstream <c>DontConfirmSecondAbortConfirmation</c>: the second question before the conflicts window resets hard.</summary>
    SecondAbortConfirmation,
}

/// <summary>
///  A check box of the Confirmations page: its group and upstream's label.
/// </summary>
/// <param name="IsThreeState">Upstream's three-state check boxes, whose in-between state means "ask".</param>
public sealed record ConfirmationOption(string Group, Confirmation Confirmation, string Label, bool IsThreeState = false);

/// <summary>
///  Upstream's texts for the confirmations: the page's labels in upstream's order, and the questions.
/// </summary>
public static class Confirmations
{
    /// <summary>
    ///  Upstream's "Don't show me this message again" check box.
    /// </summary>
    public const string DontShowAgain = "&Don't show me this message again";

    /// <summary>
    ///  The icon upstream's question of <paramref name="confirmation"/> has.
    /// </summary>
    public static MessageBoxIcon IconOf(Confirmation confirmation) => confirmation switch
    {
        Confirmation.BranchCheckout => MessageBoxIcon.Question,
        Confirmation.CommitWithoutBranch => MessageBoxIcon.Error,
        Confirmation.Amend or Confirmation.DeleteUnmergedBranch or Confirmation.SecondAbortConfirmation
            or Confirmation.UndoLastCommit => MessageBoxIcon.Warning,
        _ => MessageBoxIcon.Information,
    };

    /// <summary>
    ///  The heading upstream's question of <paramref name="confirmation"/> has, in English; null for none.
    /// </summary>
    public static string? HeadingOf(Confirmation confirmation) => confirmation switch
    {
        Confirmation.CommitWithoutBranch => NotOnBranchHeading,
        Confirmation.Rebase => RebaseHeading,
        Confirmation.StashDrop => StashDropHeading,
        _ => null,
    };

    /// <summary>
    ///  The footnote upstream's question of <paramref name="confirmation"/> has, in English; null for none.
    /// </summary>
    public static string? FootnoteOf(Confirmation confirmation)
        => confirmation == Confirmation.DeleteUnmergedBranch ? ReflogHint : null;

    /// <summary>
    ///  The page's check boxes, grouped and labeled as upstream's.
    /// </summary>
    public static IReadOnlyList<ConfirmationOption> Options { get; } =
    [
        new("Commits", Confirmation.Amend, "Amend last commit"),
        new("Commits", Confirmation.UndoLastCommit, "Undo last commit"),
        new("Commits", Confirmation.CommitWithoutBranch,
            "Commit when no branch is currently checked out (headless state)"),
        new("Commits", Confirmation.Rebase, "Rebase on top of selected commit"),
        new("Branches", Confirmation.FetchAndPrune, "Fetch and prune branches"),
        new("Branches", Confirmation.PushNewBranch, "Push a new branch for the remote"),
        new("Branches", Confirmation.AddTrackingRef, "Add a tracking reference for newly pushed branch"),
        new("Branches", Confirmation.DeleteUnmergedBranch, "Delete unmerged branches"),
        new("Branches", Confirmation.BranchCheckout, "Checkout branch using left panel"),
        new("Stash", Confirmation.PopStashAfterCheckout,
            "Apply stashed changes after successful checkout (else stash will be popped automatically)", IsThreeState: true),
        new("Stash", Confirmation.PopStashAfterPull,
            "Apply stashed changes after successful pull (else stash will be popped automatically)", IsThreeState: true),
        new("Stash", Confirmation.StashDrop, "Drop stash"),
        new("Rebase / conflict resolution", Confirmation.ResolveConflicts, "Resolve conflicts"),
        new("Rebase / conflict resolution", Confirmation.CommitAfterConflictsResolved,
            "Commit changes after conflicts have been resolved"),
        new("Rebase / conflict resolution", Confirmation.SecondAbortConfirmation,
            "Confirm for the second time to abort a merge"),
        new("Submodules", Confirmation.UpdateSubmodules, "Update submodules on checkout", IsThreeState: true),
        new("Worktrees", Confirmation.SwitchWorktree, "Switch worktree"),
    ];

    /// <summary>
    ///  The state of <paramref name="confirmation"/>'s check box: for a three-state one upstream's
    ///  <c>ToCheckboxStateInverted</c> (unset shows the in-between state, false checked, true unchecked), else whether the
    ///  app asks.
    /// </summary>
    public static bool? CheckState(IAppPreferences preferences, Confirmation confirmation) => confirmation switch
    {
        Confirmation.PopStashAfterCheckout => Inverted(preferences.AutoPopStashAfterCheckoutBranch),
        Confirmation.PopStashAfterPull => Inverted(preferences.AutoPopStashAfterPull),
        Confirmation.UpdateSubmodules => Inverted(preferences.DontConfirmUpdateSubmodulesOnCheckout),
        _ => preferences.Asks(confirmation),
    };

    /// <summary>
    ///  Stores a check box's state as <see cref="CheckState"/> reads it (upstream's <c>ToBooleanInverted</c>).
    /// </summary>
    public static void SetCheckState(IAppPreferences preferences, Confirmation confirmation, bool? state)
    {
        switch (confirmation)
        {
            case Confirmation.PopStashAfterCheckout:
                preferences.AutoPopStashAfterCheckoutBranch = Inverted(state);
                break;
            case Confirmation.PopStashAfterPull:
                preferences.AutoPopStashAfterPull = Inverted(state);
                break;
            case Confirmation.UpdateSubmodules:
                preferences.DontConfirmUpdateSubmodulesOnCheckout = Inverted(state);
                break;
            default:
                preferences.SetAsks(confirmation, state == true);
                break;
        }
    }

    private static bool? Inverted(bool? value) => value is null ? null : !value;

    /// <summary>
    ///  Upstream's <c>ConfirmResolveMergeConflicts</c> question and caption.
    /// </summary>
    public const string ResolveConflictsQuestion = "There are unresolved merge conflicts, solve conflicts now?";

    public const string ResolveConflictsCaption = "Merge conflicts";

    /// <summary>
    ///  Upstream's <c>MiddleOfRebase</c> question and caption, after conflicts were solved during a rebase.
    /// </summary>
    public const string MiddleOfRebaseQuestion = "You are in the middle of a rebase, continue rebase?";

    public const string MiddleOfRebaseCaption = "Rebase";

    /// <summary>
    ///  Upstream's <c>MiddleOfPatchApply</c> question and caption, after conflicts were solved during a patch.
    /// </summary>
    public const string MiddleOfPatchQuestion = "You are in the middle of a patch apply, continue patch apply?";

    public const string MiddleOfPatchCaption = "Patch apply";

    /// <summary>
    ///  Upstream FormCommit's amend question.
    /// </summary>
    public static string AmendQuestion { get; } =
        "You are about to rewrite history." + Environment.NewLine
        + "Only use Amend if the commit has not been published yet!" + Environment.NewLine
        + Environment.NewLine
        + "Do you want to continue?";

    /// <summary>
    ///  Upstream FormCommit's question when no branch is checked out, and its heading.
    /// </summary>
    public const string NotOnBranchHeading = "You are not working on a branch";

    public static string NotOnBranchQuestion { get; } =
        "This commit will be unreferenced when switching to another branch and can be lost."
        + Environment.NewLine + Environment.NewLine + "Do you want to continue?";

    /// <summary>
    ///  Upstream FormBrowse's undo last commit question and caption.
    /// </summary>
    public const string UndoLastCommitQuestion =
        "You will still be able to find all the commit's changes in the staging area\n\nDo you want to continue?";

    public const string UndoLastCommitCaption = "Undo last commit";

    public const string RebaseQuestion = "Are you sure you want to rebase? This action will rewrite commit history.";

    /// <summary>
    ///  Upstream's headings of the rebase question.
    /// </summary>
    public const string RebaseHeading = "Rebase branch.";

    public const string RebaseInteractiveHeading = "Rebase branch interactively.";

    public const string FetchAndPruneQuestion =
        "Warning! The fetch with prune will remove all the remote-tracking references which no longer exist on remotes. " +
        "Do you want to proceed?";

    /// <summary>
    ///  Upstream FormPush's question for a branch the remote does not know.
    /// </summary>
    public static string PushNewBranchQuestion { get; } =
        "The branch you are about to push seems to be a new branch for the remote." + Environment.NewLine
        + "Are you sure you want to push this branch?";

    /// <summary>
    ///  Upstream FormDeleteBranch's question, and its footnote.
    /// </summary>
    public static string DeleteUnmergedBranchQuestion { get; } =
        "The selected branch(es) have not been merged into HEAD." + Environment.NewLine + "Proceed?";

    public const string ReflogHint = "Did you know you can use reflog to restore deleted branches?";

    public const string BranchCheckoutQuestion = "Are you sure you want to check out branch \"{0}\"?";

    public const string StashDropHeading = "This action cannot be undone.";

    public const string StashDropQuestion = "Are you sure you want to drop the stash? This action cannot be undone.";

    public const string SwitchWorktreeQuestion = "Switch to worktree at {0}?";
}
