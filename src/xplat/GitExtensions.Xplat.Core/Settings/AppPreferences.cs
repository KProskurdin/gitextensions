using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Avatars;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Repository;
using GitExtUtils.GitUI.Theming;
using GitUIPluginInterfaces;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  App preferences the new shell edits. Each one is an upstream setting, read and written under the upstream key, so
///  the WinForms app and the new shell share them (PLAN.md section 11.1: upstream keys are read as they are).
/// </summary>
public interface IAppPreferences
{
    /// <summary>
    ///  Upstream <c>closecommitdialogaftercommit</c>: the commit window closes after a successful commit.
    /// </summary>
    bool CloseCommitDialogAfterCommit { get; set; }

    /// <summary>
    ///  Upstream <c>stageinsuperprojectaftercommit</c>: a commit in a submodule stages the submodule in its superproject.
    /// </summary>
    bool StageInSuperprojectAfterCommit { get; set; }

    /// <summary>
    ///  Upstream <c>ShowEolMarkerAsGlyph</c>: the viewer's non-printing marks show a line's end as a glyph, not as "\r\n".
    /// </summary>
    bool ShowEolMarkerAsGlyph { get; set; }

    /// <summary>
    ///  Upstream <c>UseBrowseForFileHistory</c>: a file's history shows in a browse window filtered by the file, not in the
    ///  file history window.
    /// </summary>
    bool UseBrowseForFileHistory { get; set; }

    /// <summary>
    ///  Upstream <c>UseDiffViewerForBlame</c>: Blame in the Diff tab shows there, not in the File tree tab.
    /// </summary>
    bool UseDiffViewerForBlame { get; set; }

    /// <summary>
    ///  Upstream <c>opensubmodulediffinseparatewindow</c>: a double-click on a submodule in a file list opens it, where a file
    ///  opens its history.
    /// </summary>
    bool OpenSubmoduleDiffInSeparateWindow { get; set; }

    /// <summary>
    ///  Upstream <c>UseGitColoring</c>: the viewer shows a diff in git's colors, which show moved code and more.
    /// </summary>
    bool UseGitColoring { get; set; }

    /// <summary>
    ///  Upstream <c>ReverseGitColoring</c>: git's colors go on the background of the changes.
    /// </summary>
    bool ReverseGitColoring { get; set; }

    /// <summary>
    ///  Upstream <c>DiffDisplayAppearance</c>: patch, git word diff or Difftastic, for every viewer of this run.
    /// </summary>
    GitCommands.Settings.DiffDisplayAppearance DiffDisplayAppearance { get; set; }

    /// <summary>
    ///  Upstream <c>RememberDiffDisplayAppearance</c>: a new viewer keeps the appearance chosen in this run.
    /// </summary>
    bool RememberDiffDisplayAppearance { get; set; }

    /// <summary>
    ///  Upstream FileViewer's constructor: without <see cref="RememberDiffDisplayAppearance"/>, a new viewer starts from the
    ///  stored appearance.
    /// </summary>
    void ReloadDiffDisplayAppearance();

    /// <summary>
    ///  Upstream <c>closeprocessdialog</c>: the output window of a remote operation closes by itself when git succeeds.
    /// </summary>
    bool CloseProcessDialog { get; set; }

    /// <summary>
    ///  Upstream <c>ShowProcessDialogPasswordInput</c>: the output window of a remote operation shows its input box for git
    ///  from the start.
    /// </summary>
    bool ShowProcessDialogPasswordInput { get; set; }

    /// <summary>
    ///  The terminal the browse window's terminal button opens on Linux and macOS: a command line, the folder as
    ///  <c>{folder}</c>; empty for the system's terminal. The fork's own setting (upstream has shells on Windows only).
    /// </summary>
    string TerminalCommand { get; set; }

    /// <summary>
    ///  Upstream <c>showgitcommandline</c> ("Show console window when executing git process"): git started for the output
    ///  window gets a console window (Windows; elsewhere git has none).
    /// </summary>
    bool ShowGitCommandLine { get; set; }

    /// <summary>
    ///  Upstream <c>addnewlinetocommitmessagewhenmissing</c>: a commit message whose second line is text gets an empty line
    ///  after the subject (upstream's <c>CommitMessageManager.FormatCommitMessage</c>).
    /// </summary>
    bool EnsureCommitMessageSecondLineEmpty { get; set; }

    /// <summary>
    ///  Upstream's commit message settings (<c>CommitValidation*</c>): checks before a commit and formatting while typing.
    /// </summary>
    CommitValidationOptions CommitValidation { get; set; }

    /// <summary>
    ///  Upstream <c>CommitTemplates</c>: the user's commit templates, in upstream's JSON (<c>CommitTemplateItem</c>).
    /// </summary>
    string CommitTemplates { get; set; }

    /// <summary>
    ///  Upstream <c>RememberAmendCommitState</c>: the commit window keeps the Amend check box across closing and opening.
    /// </summary>
    bool RememberAmendCommitState { get; set; }

    /// <summary>
    ///  Upstream <c>lastCommitMessage</c>: the message of the last commit made from the commit window, in any repository.
    /// </summary>
    string LastCommitMessage { get; set; }

    /// <summary>
    ///  Upstream <c>commitDialogNumberOfPreviousMessages</c>: how many earlier messages the "Commit message" menu lists.
    /// </summary>
    int CommitDialogNumberOfPreviousMessages { get; set; }

    /// <summary>
    ///  Upstream <c>commitDialogShowOnlyMyMessages</c>: the "Commit message" menu lists only the user's own messages.
    /// </summary>
    bool CommitDialogShowOnlyMyMessages { get; set; }

    /// <summary>
    ///  Upstream <c>showerrorswhenstagingfiles</c>: off, git's line ending check (<c>core.safecrlf</c>) does not stop staging.
    /// </summary>
    bool ShowErrorsWhenStagingFiles { get; set; }

    /// <summary>
    ///  Upstream <c>showresetunstagedchanges</c>: the commit window shows "Reset Unstaged Changes".
    /// </summary>
    bool ShowResetWorkTreeChanges { get; set; }

    /// <summary>
    ///  Upstream <c>showresetallchanges</c>: the commit window shows "Reset All Changes".
    /// </summary>
    bool ShowResetAllChanges { get; set; }

    /// <summary>
    ///  Upstream <c>provideautocompletion</c>: the commit message box offers the words of the changed files.
    /// </summary>
    bool ProvideAutocompletion { get; set; }

    /// <summary>
    ///  Upstream's <c>markillformedlinesincommitmsg</c> (on by default): the commit message marks the text past upstream's
    ///  line lengths.
    /// </summary>
    bool MarkIllFormedLinesInCommitMsg { get; set; }

    /// <summary>
    ///  Upstream's <c>AppSettings.Dictionary</c>, the spelling dictionary of every repository that does not set its own
    ///  (Settings > Appearance): a <c>.dic</c> file's name without the extension, or "none".
    /// </summary>
    string Dictionary { get; set; }

    /// <summary>
    ///  Upstream's <c>OutputHistoryDepth</c> (20): how many outputs the browse window's output history keeps; 0 turns it off.
    ///  Read when the app starts.
    /// </summary>
    int OutputHistoryDepth { get; set; }

    /// <summary>
    ///  Upstream's <c>ShowOutputHistoryAsTab</c> (on): the output history is a tab of the browse window's lower pane, else a
    ///  panel below the left panel. Read when a browse window opens.
    /// </summary>
    bool ShowOutputHistoryAsTab { get; set; }

    /// <summary>
    ///  Upstream's <c>OutputHistoryPanelVisible</c> (off): the output history panel is shown.
    /// </summary>
    bool OutputHistoryPanelVisible { get; set; }

    /// <summary>
    ///  Upstream <c>UseFormCommitMessage</c>: the message is typed in the commit window; otherwise git asks for it in its
    ///  editor during the commit.
    /// </summary>
    bool UseFormCommitMessage { get; set; }

    /// <summary>
    ///  Upstream's avatar provider, fallback, custom template and cache days (Appearance > Author images).
    /// </summary>
    AvatarOptions Avatars { get; set; }

    /// <summary>
    ///  Upstream <c>showauthorgravatar</c>: the commit details show the author's avatar.
    /// </summary>
    bool ShowAuthorAvatarInCommitInfo { get; set; }

    /// <summary>
    ///  Upstream <c>showrevisiongridauthoravatarcolumn</c>: the revision grid shows the author's avatar.
    /// </summary>
    bool ShowAuthorAvatarColumn { get; set; }

    /// <summary>
    ///  Upstream <c>dashboardshowcurrentbranch</c>: the dashboard and the recent repositories menu show each repository's
    ///  checked out branch.
    /// </summary>
    bool ShowRepoCurrentBranch { get; set; }

    /// <summary>
    ///  Upstream <c>truncatepathmethod</c>: how file lists shorten a long path.
    /// </summary>
    TruncatePathMethod TruncatePathMethod { get; set; }

    /// <summary>
    ///  Upstream <c>Appearance.AvatarAuthorInitialsPalette</c> and <c>AvatarAuthorInitialsLuminanceThreshold</c>, set only
    ///  in the settings file.
    /// </summary>
    AuthorInitials AuthorInitials { get; }

    /// <summary>
    ///  Upstream <c>followrenamesinfilehistory</c> and <c>followrenamesinfilehistoryexactonly</c>: a file history includes
    ///  the commits made under the file's earlier names.
    /// </summary>
    FileHistoryOptions FileHistory { get; set; }

    /// <summary>
    ///  Upstream <c>showcommitandpush</c>: the commit window shows its Commit and push button.
    /// </summary>
    bool ShowCommitAndPush { get; set; }

    /// <summary>
    ///  Upstream <c>AlwaysShowCheckoutBranchDlg</c>: a checkout with local changes always asks what to do with them.
    /// </summary>
    bool AlwaysShowCheckoutBranchDlg { get; set; }

    /// <summary>
    ///  Upstream <c>UseDefaultCheckoutBranchAction</c>: a checkout with local changes does the last chosen action
    ///  (<see cref="CheckoutBranchAction"/>) without asking, unless <see cref="AlwaysShowCheckoutBranchDlg"/> is set.
    /// </summary>
    bool UseDefaultCheckoutBranchAction { get; set; }

    /// <summary>
    ///  Upstream <c>AutoNormaliseBranchName</c>: branch names are fixed up as upstream's normaliser does.
    /// </summary>
    bool AutoNormaliseBranchName { get; set; }

    /// <summary>
    ///  Upstream <c>AutoNormaliseSymbol</c>: what replaces a character git does not allow ("_", "-" or "").
    /// </summary>
    string AutoNormaliseSymbol { get; set; }

    /// <summary>
    ///  Upstream <c>CommitAndPushForcedWhenAmend</c>: Commit and push after an amend pushes with force-with-lease.
    /// </summary>
    bool CommitAndPushForcedWhenAmend { get; set; }

    /// <summary>
    ///  Upstream <c>relativedate</c>: the grid shows "3 days ago" instead of the full date.
    /// </summary>
    bool RelativeDate { get; set; }

    /// <summary>
    ///  Upstream <c>revisiongraphdrawnonrelativesgray</c> (on by default): graph lanes of commits that are not relatives of
    ///  the checked-out commit are gray.
    /// </summary>
    bool RevisionGraphDrawNonRelativesGray { get; set; }

    /// <summary>
    ///  Upstream <c>revisiongraphdrawnonrelativestextgray</c> (off by default): the grid's text of commits that are not
    ///  relatives of the checked-out commit is gray.
    /// </summary>
    bool RevisionGraphDrawNonRelativesTextGray { get; set; }

    /// <summary>
    ///  Upstream <c>multicolorbranches</c> (on by default), on its Colors page; upstream reads it nowhere else.
    /// </summary>
    bool MulticolorBranches { get; set; }

    /// <summary>
    ///  Upstream <c>revisiongraphshowworkingdirchanges</c> (on by default): the grid shows the working directory and index as
    ///  artificial commits above HEAD.
    /// </summary>
    bool RevisionGraphShowArtificialCommits { get; set; }

    /// <summary>
    ///  Upstream's <c>showStashes</c> (on by default): the grid shows the stashes as rows before the commits they were made
    ///  on.
    /// </summary>
    bool ShowStashes { get; set; }

    /// <summary>
    ///  Upstream's <c>showSessionRefs</c> ("Show agentic sessions", off by default): the grid's all-branches view lists
    ///  the commits of the refs coding agents keep (upstream's <c>SessionRefsFilters</c>, e.g. refs/agents, refs/sessions,
    ///  refs/*/checkpoints) too.
    /// </summary>
    bool ShowSessionRefs { get; set; }

    /// <summary>
    ///  Upstream's <c>showSuperprojectBranches</c> (on by default), <c>showSuperprojectRemoteBranches</c> and
    ///  <c>showSuperprojectTags</c>: in a submodule, the grid labels the commits the superproject's refs of each kind
    ///  record.
    /// </summary>
    bool ShowSuperprojectBranches { get; set; }

    /// <inheritdoc cref="ShowSuperprojectBranches"/>
    bool ShowSuperprojectRemoteBranches { get; set; }

    /// <inheritdoc cref="ShowSuperprojectBranches"/>
    bool ShowSuperprojectTags { get; set; }

    /// <summary>
    ///  Upstream's General page: <c>usepatiencediffalgorithm</c> (the histogram algorithm, despite the key's name),
    ///  <c>includeUntrackedFilesInAutoStash</c>, <c>updateSubmodulesOnCheckout</c> (null: ask), <c>showstashcount</c>,
    ///  <c>showaheadbehinddata</c>, <c>showgitstatusforartificialcommits</c>, <c>maxrevisiongraphcommits</c> (0: no limit),
    ///  <c>revisiongridquicksearchtimeout</c> (milliseconds), <c>DefaultPullAction</c> and
    ///  <c>checkforuncommittedchangesincheckoutbranch</c>.
    /// </summary>
    bool UseHistogramDiffAlgorithm { get; set; }

    bool IncludeUntrackedFilesInAutoStash { get; set; }

    /// <summary>
    ///  Upstream's <c>includeUntrackedFilesInManualStash</c>: a stash from the toolbar, menu or left panel takes untracked files too.
    /// </summary>
    bool IncludeUntrackedFilesInManualStash { get; set; }

    /// <summary>
    ///  Upstream's <c>StashKeepIndex</c>: the stash window's "Keep index", kept between its openings.
    /// </summary>
    bool StashKeepIndex { get; set; }

    /// <summary>
    ///  Upstream's <c>AutoPopStashAfterCheckoutBranch</c>: after a checkout that stashed, pop the stash (true), keep it (false),
    ///  or ask (null).
    /// </summary>
    bool? AutoPopStashAfterCheckoutBranch { get; set; }

    /// <summary>
    ///  Upstream's <c>AutoPopStashAfterPull</c>: after a pull that stashed, pop the stash (true), keep it (false), or ask
    ///  (null).
    /// </summary>
    bool? AutoPopStashAfterPull { get; set; }

    /// <summary>
    ///  Upstream's <c>dontConfirmUpdateSubmodulesOnCheckout</c>: after a pull, uninitialized submodules are initialized
    ///  (true) or not (false) when "Update submodules on checkout" is unset, or the app asks (null).
    /// </summary>
    bool? DontConfirmUpdateSubmodulesOnCheckout { get; set; }

    /// <summary>
    ///  Upstream's <c>CreateLocalBranchForRemote</c>: the checkout dialog proposes a local branch with a custom name for a
    ///  remote branch.
    /// </summary>
    bool CreateLocalBranchForRemote { get; set; }

    /// <summary>
    ///  Upstream's <c>DontCommitMerge</c>: the merge dialog's "Do not commit", kept between merges.
    /// </summary>
    bool DontCommitMerge { get; set; }

    /// <summary>
    ///  Upstream's <c>LastFormatPatchDir</c>: the format patch window's output folder.
    /// </summary>
    string LastFormatPatchDir { get; set; }

    /// <summary>
    ///  Upstream's <c>ApplyPatchIgnoreWhitespace</c> and <c>ApplyPatchSignOff</c>: the apply patch window's two options.
    /// </summary>
    bool ApplyPatchIgnoreWhitespace { get; set; }

    bool ApplyPatchSignOff { get; set; }

    /// <summary>
    ///  Upstream's <c>CommitAutomaticallyAfterCherryPick</c>: the cherry pick window's "Automatically create a commit".
    /// </summary>
    bool CommitAutomaticallyAfterCherryPick { get; set; }

    /// <summary>
    ///  Upstream's <c>CheckoutOtherBranchAfterReset</c>: the reset another branch window's "Checkout branch after reset".
    /// </summary>
    bool CheckoutOtherBranchAfterReset { get; set; }

    /// <summary>
    ///  Upstream's <c>AddCommitReferenceToCherryPick</c>: the cherry pick window's "Add commit reference to commit
    ///  message" (<c>-x</c>).
    /// </summary>
    bool AddCommitReferenceToCherryPick { get; set; }

    /// <summary>
    ///  Upstream's <c>RebaseAutoStash</c>: the rebase dialog's "Auto stash", kept between rebases.
    /// </summary>
    bool RebaseAutoStash { get; set; }

    bool? UpdateSubmodulesOnCheckout { get; set; }

    bool ShowStashCount { get; set; }

    bool ShowAheadBehindData { get; set; }

    bool ShowGitStatusForArtificialCommits { get; set; }

    int MaxRevisionGraphCommits { get; set; }

    int RevisionGridQuickSearchTimeout { get; set; }

    GitPullAction DefaultPullAction { get; set; }

    /// <summary>
    ///  Upstream's pull dialog: <c>autostash</c> (its "Auto stash" box) and <c>FormPullAction</c> (the action pulled with
    ///  last).
    /// </summary>
    bool AutoStash { get; set; }

    GitPullAction FormPullAction { get; set; }

    /// <summary>
    ///  Upstream's push dialog: <c>AlwaysShowAdvOpt</c> (its options show without "Show options") and
    ///  <c>RecursiveSubmodules</c> (0 none, 1 check, 2 on demand).
    /// </summary>
    bool AlwaysShowAdvOpt { get; set; }

    int RecursiveSubmodules { get; set; }

    /// <summary>
    ///  Upstream's <c>AutoPullOnPushRejectedAction</c>: what a rejected push does without asking (the push dialog's "Don't
    ///  show me this message again"), or null to ask.
    /// </summary>
    GitPullAction? AutoPullOnPushRejectedAction { get; set; }

    /// <summary>
    ///  Upstream's <c>DontShowHelpImages</c>: the help pictures of the pull, push and other dialogs are hidden.
    /// </summary>
    bool DontShowHelpImages { get; set; }

    /// <summary>
    ///  Upstream's <c>HelpIsExpanded</c> followed by the dialog's name: its help picture shows, not only the button that
    ///  shows it.
    /// </summary>
    bool IsHelpExpanded(string dialog);

    void SetHelpExpanded(string dialog, bool expanded);

    /// <summary>
    ///  Upstream's setting of whether a file list's toolbar shows the item of that name, on by default.
    /// </summary>
    bool IsFileListToolbarItemVisible(string itemName);

    /// <summary>
    ///  Stores <see cref="IsFileListToolbarItemVisible"/>; as upstream, only a hidden item is written.
    /// </summary>
    void SetFileListToolbarItemVisible(string itemName, bool visible);

    /// <summary>
    ///  Upstream's setting of whether the browse window's toolbars show the item, or the group of items, of that name.
    /// </summary>
    bool IsBrowseToolbarItemVisible(string itemName, bool byDefault);

    /// <summary>
    ///  Stores <see cref="IsBrowseToolbarItemVisible"/>; as upstream, only what is not the default is written.
    /// </summary>
    void SetBrowseToolbarItemVisible(string itemName, bool visible, bool byDefault);

    bool CheckForUncommittedChangesInCheckoutBranch { get; set; }

    /// <summary>
    ///  Upstream <c>translation</c>: the language of upstream's translations (a file name in the Translation folder, such as
    ///  "German"); empty or "English" for upstream's English texts.
    /// </summary>
    string Translation { get; set; }

    /// <summary>
    ///  Upstream <c>CheckSettings</c> (kept in the registry, on other systems in the file that stands in for it): the
    ///  Checklist runs at startup and the settings open when something is wrong; it turns itself off once all is right.
    /// </summary>
    bool CheckSettings { get; set; }

    /// <summary>
    ///  Upstream <c>CascadeShellMenuItems</c> (in the registry): a character per item of the Explorer shell extension's menu,
    ///  '0' at the top level, '1' in the cascaded menu, '2' not in the menu.
    /// </summary>
    string CascadeShellMenuItems { get; set; }

    /// <summary>
    ///  Upstream <c>AlwaysShowAllCommands</c> (in the registry): the shell extension's menu has every command.
    /// </summary>
    bool AlwaysShowAllCommands { get; set; }

    /// <summary>
    ///  Upstream <c>ShowCurrentBranchInVS</c> (in the registry), which the Visual Studio extension reads.
    /// </summary>
    bool ShowCurrentBranchInVisualStudio { get; set; }

    /// <summary>
    ///  Upstream <c>showbuildstatusiconcolumn</c>: the grid's build status column shows the status symbol.
    /// </summary>
    bool ShowBuildStatusIconColumn { get; set; }

    /// <summary>
    ///  Upstream <c>showbuildstatustextcolumn</c>: the grid's build status column shows the build's description.
    /// </summary>
    bool ShowBuildStatusTextColumn { get; set; }

    /// <summary>
    ///  Upstream <c>showauthordate</c>: the grid shows the author date instead of the commit date.
    /// </summary>
    bool ShowAuthorDate { get; set; }

    /// <summary>
    ///  Upstream <c>StartWithRecentWorkingDir</c>: started without a repository, the app opens the one used last.
    /// </summary>
    bool StartWithRecentWorkingDir { get; set; }

    /// <summary>
    ///  Upstream <c>RecentWorkingDir</c>: the repository opened last.
    /// </summary>
    string? RecentWorkingDir { get; set; }

    /// <summary>
    ///  Upstream <c>defaultclonedestinationpath</c>: the folder the clone window suggests for a new clone.
    /// </summary>
    string DefaultCloneDestinationPath { get; set; }

    /// <summary>
    ///  Upstream <c>showgitstatusinbrowsetoolbar</c>: the Commit button shows the number of changed files.
    /// </summary>
    bool ShowGitStatusInBrowseToolbar { get; set; }

    /// <summary>
    ///  Upstream <c>showsubmodulestatus</c> ("Show submodule status in browse menu"): the left panel's submodule tree shows
    ///  each submodule's status, read with the git status. Upstream offers it only when the git status is shown on the
    ///  commit button or the artificial commits.
    /// </summary>
    bool ShowSubmoduleStatus { get; set; }

    /// <summary>
    ///  Upstream <c>ShowRevisionGridTooltips</c>: the grid shows a tooltip on each column of a commit.
    /// </summary>
    bool ShowRevisionGridTooltips { get; set; }

    /// <summary>
    ///  Upstream <c>MergeGraphLanesHavingCommonParent</c>: lanes of commits with a common parent join before it.
    /// </summary>
    bool MergeGraphLanesHavingCommonParent { get; set; }

    /// <summary>
    ///  Upstream <c>RenderGraphWithDiagonals</c>: lanes change columns along diagonals instead of curves.
    /// </summary>
    bool RenderGraphWithDiagonals { get; set; }

    /// <summary>
    ///  Upstream <c>StraightenGraphDiagonals</c>: lanes are moved to avoid short diagonals.
    /// </summary>
    bool StraightenGraphDiagonals { get; set; }

    /// <summary>
    ///  Upstream's blame settings: <c>IgnoreWhitespaceOnBlame</c>, <c>DetectCopyInFileOnBlame</c>,
    ///  <c>DetectCopyInAllOnBlame</c> and the <c>Blame.*</c> display settings.
    /// </summary>
    BlameOptions BlameOptions { get; set; }

    /// <summary>
    ///  Upstream <c>rememberIgnoreWhiteSpacePreference</c>: a new diff view keeps the whitespace choice made in this run
    ///  instead of starting from the saved default.
    /// </summary>
    bool RememberIgnoreWhiteSpacePreference { get; set; }

    /// <summary>
    ///  Upstream <c>RememberShowEntireFilePreference</c>, as <see cref="RememberIgnoreWhiteSpacePreference"/> for "show entire
    ///  file".
    /// </summary>
    bool RememberShowEntireFilePreference { get; set; }

    /// <summary>
    ///  Upstream <c>RememberNumberOfContextLines</c>: the number of context lines is stored as it changes; otherwise each
    ///  diff view starts with 3.
    /// </summary>
    bool RememberNumberOfContextLines { get; set; }

    /// <summary>
    ///  Upstream <c>RememberShowNonPrintableCharsPreference</c>, as <see cref="RememberIgnoreWhiteSpacePreference"/> for
    ///  "show nonprinting characters".
    /// </summary>
    bool RememberShowNonPrintingCharsPreference { get; set; }

    /// <summary>
    ///  Upstream <c>RememberShowSyntaxHighlightingInDiff</c>, as <see cref="RememberIgnoreWhiteSpacePreference"/> for
    ///  "show syntax highlighting".
    /// </summary>
    bool RememberShowSyntaxHighlightingInDiff { get; set; }

    /// <summary>
    ///  Upstream <c>diffverticalrulerposition</c>: the column a line is drawn at in diffs; 0 draws none.
    /// </summary>
    int DiffVerticalRulerPosition { get; set; }

    /// <summary>
    ///  Upstream <c>maxdifffilesize</c> (6b4f8bd55): the largest file in MB the viewer shows without asking, 0 for no limit;
    ///  upstream keeps it within 0 to 100.
    /// </summary>
    int MaxDiffFileSizeMb { get; set; }

    /// <summary>
    ///  Upstream <c>difftools.showavailable</c>: "Open in diff tool" offers every diff tool git knows besides the default.
    /// </summary>
    bool ShowAvailableDiffTools { get; set; }

    /// <summary>
    ///  Upstream <c>showdiffforallparents</c> ("Show file differences for all parents in browse dialog"): the Diff tab
    ///  shows a merge's files against each parent and its combined diff, and several commits' files in upstream's groups.
    /// </summary>
    bool ShowDiffForAllParents { get; set; }

    /// <summary>
    ///  Upstream <c>OmitUninterestingDiff</c>: a merge's combined diff is git's dense one (<c>--cc</c>), which leaves out the
    ///  hunks that take one parent's version, instead of <c>-c</c>. Upstream's <c>GetCombinedDiffContent</c> reads it.
    /// </summary>
    bool OmitUninterestingDiff { get; set; }

    /// <summary>
    ///  Upstream <c>AutomaticContinuousScroll</c> ("Enable automatic continuous scroll (without ALT button)"): scrolling past
    ///  the top or bottom of a diff moves to the previous or next file without Alt held.
    /// </summary>
    bool AutomaticContinuousScroll { get; set; }

    /// <summary>
    ///  Upstream <c>DiffViewer.AutomaticContinuousScrollDelay</c>: the milliseconds before the next such move.
    /// </summary>
    int AutomaticContinuousScrollDelay { get; }

    /// <summary>
    ///  The options a new diff view starts with, by upstream's rules (FileViewer's constructor).
    /// </summary>
    DiffOptions InitialDiffOptions();

    /// <summary>
    ///  Records a diff view's change, as upstream's FileViewer does for the next view in this run.
    /// </summary>
    void SetDiffOptions(DiffOptions options);

    /// <summary>
    ///  Upstream's "Save current view settings as default" (<c>RevisionGridMenuCommands.SaveCurrentViewSettingsAsDefault</c>):
    ///  every view choice upstream keeps for the session only (its runtime settings: the diff viewer's whitespace, entire
    ///  file, nonprinting characters, syntax highlighting and appearance, and the grid's sort order, reflog references,
    ///  current branch only and branch filter) becomes the saved default.
    /// </summary>
    void SaveDiffOptionsAsDefault();

    /// <summary>
    ///  Upstream <c>ShowCurrentBranchOnly</c>: the grid shows only the checked-out branch instead of every branch.
    /// </summary>
    bool ShowCurrentBranchOnly { get; set; }

    /// <summary>
    ///  Upstream <c>HideMergeCommits</c>: the grid hides merge commits (<c>--no-merges</c>), kept across sessions.
    /// </summary>
    bool HideMergeCommits { get; set; }

    /// <summary>
    ///  Upstream <c>ShowOnlyFirstParent</c>: the grid follows only the first parents (<c>--first-parent</c>).
    /// </summary>
    bool ShowOnlyFirstParent { get; set; }

    /// <summary>
    ///  Upstream <c>showsimplifybydecoration</c>: the grid shows only the commits refs point at
    ///  (<c>--simplify-by-decoration</c>).
    /// </summary>
    bool ShowSimplifyByDecoration { get; set; }

    /// <summary>
    ///  Upstream's <c>CommitInfoPosition</c>: the commit info as the first tab below the grid, or beside the grid.
    /// </summary>
    CommitInfoPosition CommitInfoPosition { get; set; }

    /// <summary>
    ///  Upstream's <c>ShowSplitViewLayout</c>: whether the tabs below the grid are shown.
    /// </summary>
    bool ShowSplitViewLayout { get; set; }

    /// <summary>
    ///  Upstream's <c>RevisionFilterDropdowns</c>: the texts the filter toolbar's "Filter:" box remembers, latest first.
    /// </summary>
    IReadOnlyList<string> RevisionFilterDropdowns { get; set; }

    /// <summary>
    ///  Upstream's <c>RepoObjectsTreeShow*</c> settings: whether the left panel shows the tree <paramref name="root"/>.
    /// </summary>
    bool ShowsRepoObjectsTree(RepoObjectKind root);

    void ShowRepoObjectsTree(RepoObjectKind root, bool show);

    /// <summary>
    ///  Upstream's <c>RepoObjectsTree*Index</c> settings: the left panel's trees in their order.
    /// </summary>
    IReadOnlyList<RepoObjectKind> RepoObjectsTreeOrder { get; set; }

    /// <summary>
    ///  Upstream's View menu choices for the grid's rows: <c>showtags</c>, <c>showRemoteBranches</c> and
    ///  <c>ShowCommitBodyInRevisionGrid</c>.
    /// </summary>
    GridViewOptions GridViewOptions { get; set; }

    /// <summary>
    ///  Upstream's View > Columns choices: <c>showrevisiongridgraphcolumn</c>, <c>showrevisiongridauthornamecolumn</c>,
    ///  <c>showrevisiongriddatecolumn</c> and <c>showids</c> (the avatar column is <see cref="ShowAuthorAvatarColumn"/>).
    /// </summary>
    GridColumns GridColumns { get; set; }

    /// <summary>
    ///  Upstream's <c>highlightauthoredrevisions</c>: rows by the selected commit's author get the AuthoredHighlight color.
    /// </summary>
    bool HighlightAuthoredRevisions { get; set; }

    /// <summary>
    ///  Upstream's <c>FillRefLabels</c>: ref labels filled with a light shade of their color instead of outlined.
    /// </summary>
    bool FillRefLabels { get; set; }

    /// <summary>
    ///  Upstream's <c>RevisionGraphDrawAlternateBackColor</c>: every other grid row slightly darker.
    /// </summary>
    bool RevisionGraphDrawAlternateBackColor { get; set; }

    /// <summary>
    ///  Upstream's commit info menu choices: <c>commitinfoshowcontainedinbrancheslocal</c>, <c>...remote</c>,
    ///  <c>...remoteifnolocal</c>, <c>commitinfoshowcontainedintags</c>, <c>showannotatedtagsmessages</c> and
    ///  <c>commitinfoshowtagthiscommitderivesfrom</c>.
    /// </summary>
    CommitInfoOptions CommitInfoOptions { get; set; }

    /// <summary>
    ///  Upstream's <c>ShowGpgInformation</c>: the GPG tab beside the commit info.
    /// </summary>
    bool ShowGpgInformation { get; set; }

    /// <summary>
    ///  Upstream's <c>ShowConEmuTab</c>: the Console tab beside the commit info (Windows only).
    /// </summary>
    bool ShowConsoleTab { get; set; }

    /// <summary>
    ///  Upstream's <c>ConsoleEmulatorName</c>: the terminal program of the Console tab.
    /// </summary>
    string ConsoleEmulatorName { get; set; }

    /// <summary>
    ///  Upstream's <c>UseConsoleEmulatorForCommands</c>: commands run in the terminal program too (Windows only).
    /// </summary>
    bool UseConsoleEmulatorForCommands { get; set; }

    /// <summary>
    ///  Upstream's <c>ConEmuStyle</c>: the Console tab's theme, or "Default".
    /// </summary>
    string ConsoleTheme { get; set; }

    /// <summary>
    ///  Upstream's <c>ConEmuTerminal</c>: the shell the Console tab runs.
    /// </summary>
    string ConsoleShellName { get; set; }

    /// <summary>
    ///  Upstream's <c>DiffListSortType</c>: how its file lists group their files (path, extension or status).
    /// </summary>
    DiffListSortType DiffListSorting { get; set; }

    /// <summary>
    ///  Upstream <c>FileStatusMergeSingleItemWithFolder</c> ("Dense tree"): a folder of a file list's tree that holds one
    ///  file shows the file in its place.
    /// </summary>
    bool FileStatusMergeSingleItemWithFolder { get; set; }

    /// <summary>
    ///  Upstream <c>FileStatusShowGroupNodesInFlatList</c>: a flat file list grouped by extension or status keeps its group
    ///  nodes.
    /// </summary>
    bool FileStatusShowGroupNodesInFlatList { get; set; }

    /// <summary>
    ///  Upstream <c>ShowFindInCommitFilesGitGrep</c>: the file lists show the "Find in commit files using git-grep" box.
    /// </summary>
    bool ShowFindInCommitFilesGitGrep { get; set; }

    /// <summary>
    ///  Upstream <c>FileStatusFindInFilesGitGrepTypeIndex</c>: what the file lists' git-grep button opens, 0 the window, 1
    ///  the box, 2 both.
    /// </summary>
    int FindInFilesGitGrepTypeIndex { get; set; }

    /// <summary>
    ///  Upstream <c>GitGrepIgnoreCase</c>, which upstream's git-grep commands read: git-grep ignores case.
    /// </summary>
    bool GitGrepIgnoreCase { get; set; }

    /// <summary>
    ///  Upstream <c>GitGrepMatchWholeWord</c>, which upstream's git-grep commands read: git-grep matches whole words.
    /// </summary>
    bool GitGrepMatchWholeWord { get; set; }

    /// <summary>
    ///  Upstream <c>GitGrepUserArguments</c>, which upstream's git-grep commands read: more git-grep options.
    /// </summary>
    string GitGrepUserArguments { get; set; }

    /// <summary>
    ///  Upstream's <c>closecommitdialogafterlastcommit</c>: the commit window closes after a commit that leaves no unstaged
    ///  changes.
    /// </summary>
    bool CloseCommitDialogAfterLastCommit { get; set; }

    /// <summary>
    ///  Upstream's <c>refreshcommitdialogonformfocus</c>: the commit window reads the status again when it is activated.
    /// </summary>
    bool RefreshCommitDialogOnFocus { get; set; }

    /// <summary>
    ///  Upstream's <c>CommitDialogSelectStagedOnEnterMessage</c>: entering the message box selects a staged file.
    /// </summary>
    bool CommitDialogSelectStagedOnEnterMessage { get; set; }

    /// <summary>
    ///  Upstream's <c>commitdialogselectionfilter</c>: the commit window shows its selection filter from the start. No page
    ///  of upstream's settings edits it.
    /// </summary>
    bool CommitDialogSelectionFilter { get; }

    /// <summary>
    ///  Whether the app asks before <paramref name="confirmation"/>'s action: upstream's <c>DontConfirm...</c> settings,
    ///  inverted, and <c>ConfirmBranchCheckout</c> as it is.
    /// </summary>
    bool Asks(Confirmation confirmation);

    void SetAsks(Confirmation confirmation, bool ask);

    /// <summary>
    ///  Upstream <c>checkoutbranchaction</c>: what a checkout does with local changes unless the user chooses otherwise.
    /// </summary>
    LocalChangesAction CheckoutBranchAction { get; set; }

    /// <summary>
    ///  Upstream <c>SerializedHotkeys</c>: the hotkeys users changed, as upstream's XML (see <see cref="UpstreamHotkeys"/>).
    /// </summary>
    string? SerializedHotkeys { get; set; }

    /// <summary>
    ///  Upstream <c>uitheme_v2</c> and <c>uithemeisbuiltin_v2</c>: a built-in or user CSS theme, or
    ///  <see cref="ThemeId.WindowsAppColorModeId"/> to follow the operating system (see <see cref="IAppThemeService"/>).
    /// </summary>
    ThemeId Theme { get; set; }

    /// <summary>
    ///  Upstream <c>uithemevariations</c>, e.g. <see cref="GitExtUtils.GitUI.Theming.ThemeVariations.Colorblind"/>.
    /// </summary>
    IReadOnlyList<string> ThemeVariations { get; set; }

    /// <summary>
    ///  Upstream <c>history size</c> setting: how many recent repositories are kept.
    /// </summary>
    int RecentRepositoriesHistorySize { get; set; }

    /// <summary>
    ///  Upstream's settings of the recent repositories menus (<c>FormRecentReposSettings</c>): <c>MaxMostRecentRepositories</c>,
    ///  <c>HideTopRepositoriesFromRecentList</c>, <c>ShorteningRecentRepoPathStrategy</c>, <c>SortMostRecentRepos</c>,
    ///  <c>SortLessRecentRepos</c> and <c>RecentReposComboMinWidth</c>.
    /// </summary>
    RecentRepositoryMenuSettings RecentRepositoryMenu { get; set; }

    /// <summary>
    ///  Upstream <c>gitcommand</c>: the git executable, or empty to look it up on PATH.
    /// </summary>
    string GitCommand { get; set; }

    /// <summary>
    ///  Upstream <c>LinuxToolsDir</c>: where Git for Windows' sh is, put on PATH for git (Windows only).
    /// </summary>
    string LinuxToolsDir { get; set; }

    /// <summary>
    ///  Upstream <c>customhomedir</c>: the HOME git gets, or empty for upstream's choice.
    /// </summary>
    string CustomHomeDir { get; set; }

    /// <summary>
    ///  Upstream <c>userprofilehomedir</c>: git gets <c>USERPROFILE</c> as HOME (Windows).
    /// </summary>
    bool UserProfileHomeDir { get; set; }

    /// <summary>
    ///  Upstream <c>gitssh</c>: the ssh program git uses (<c>GIT_SSH</c>), or empty for git's own.
    /// </summary>
    string SshPath { get; set; }

    /// <summary>
    ///  Upstream <c>plink</c>: PuTTY's plink.
    /// </summary>
    string Plink { get; set; }

    /// <summary>
    ///  Upstream <c>puttygen</c>: PuTTY's key generator.
    /// </summary>
    string Puttygen { get; set; }

    /// <summary>
    ///  Upstream <c>pageant</c>: PuTTY's authentication agent.
    /// </summary>
    string Pageant { get; set; }

    /// <summary>
    ///  Upstream <c>autostartpageant</c>: start Pageant when a remote has a PuTTY key.
    /// </summary>
    bool AutoStartPageant { get; set; }

    /// <summary>
    ///  Upstream <c>RevisionSortOrder</c>: the grid's commit order (git's default, author date, topology).
    /// </summary>
    RevisionSortOrder RevisionSortOrder { get; set; }

    /// <summary>
    ///  Upstream <c>RefsSortBy</c>: the key git sorts the branches by.
    /// </summary>
    GitRefsSortBy RefsSortBy { get; set; }

    /// <summary>
    ///  Upstream <c>RefsSortOrder</c>: ascending or descending branch order.
    /// </summary>
    GitRefsSortOrder RefsSortOrder { get; set; }

    /// <summary>
    ///  Upstream <c>PrioritizedBranchNames</c>: regular expressions, separated by ';', of branches listed first.
    /// </summary>
    string PrioritizedBranchNames { get; set; }

    /// <summary>
    ///  Upstream <c>PrioritizedRemoteNames</c>: regular expressions, separated by ';', of remotes listed first.
    /// </summary>
    string PrioritizedRemoteNames { get; set; }

    /// <summary>
    ///  Upstream's <c>font</c>, <c>commitfont</c>, <c>difffont</c> or <c>monospacefont</c>; null when not stored (the app's
    ///  default font) or unreadable.
    /// </summary>
    FontSetting? GetFont(AppFont font);

    /// <summary>
    ///  Stores a font under upstream's key; null removes it, so the default applies again.
    /// </summary>
    void SetFont(AppFont font, FontSetting? value);

    /// <summary>
    ///  Writes the preferences to their store. Changes are kept in memory until then.
    /// </summary>
    void Save();
}

/// <summary>
///  Reads and writes the preferences in the upstream settings file through <see cref="AppSettings"/>.
/// </summary>
public sealed class SettingsAppPreferences : IAppPreferences
{
    private const string HelpIsExpandedKey = "HelpIsExpanded";

    // Upstream's FileStatusList.UpdateToolbar builds this from its class and control names.
    private const string FileListToolbarVisibilityKey = "FileStatusList.Toolbar.Visibility.";

    // Upstream's FormBrowseMenus.
    private const string BrowseToolbarVisibilityKey = "formbrowse_toolbar_visibility_";

    // The fork's own key, named so an upstream key cannot collide with it.
    private const string TerminalCommandKey = "xplat.TerminalCommand";

    public bool CloseCommitDialogAfterCommit
    {
        get => AppSettings.CloseCommitDialogAfterCommit;
        set => AppSettings.CloseCommitDialogAfterCommit = value;
    }

    public bool StageInSuperprojectAfterCommit
    {
        get => AppSettings.StageInSuperprojectAfterCommit;
        set => AppSettings.StageInSuperprojectAfterCommit = value;
    }

    public bool ShowEolMarkerAsGlyph
    {
        get => AppSettings.ShowEolMarkerAsGlyph;
        set => AppSettings.ShowEolMarkerAsGlyph = value;
    }

    public bool UseBrowseForFileHistory
    {
        get => AppSettings.UseBrowseForFileHistory.Value;
        set => AppSettings.UseBrowseForFileHistory.Value = value;
    }

    public bool UseDiffViewerForBlame
    {
        get => AppSettings.UseDiffViewerForBlame.Value;
        set => AppSettings.UseDiffViewerForBlame.Value = value;
    }

    public bool OpenSubmoduleDiffInSeparateWindow
    {
        get => AppSettings.OpenSubmoduleDiffInSeparateWindow;
        set => AppSettings.OpenSubmoduleDiffInSeparateWindow = value;
    }

    public bool UseGitColoring
    {
        get => AppSettings.UseGitColoring.Value;
        set => AppSettings.UseGitColoring.Value = value;
    }

    public bool ReverseGitColoring
    {
        get => AppSettings.ReverseGitColoring.Value;
        set => AppSettings.ReverseGitColoring.Value = value;
    }

    public GitCommands.Settings.DiffDisplayAppearance DiffDisplayAppearance
    {
        get => AppSettings.DiffDisplayAppearance.Value;
        set => AppSettings.DiffDisplayAppearance.Value = value;
    }

    public bool RememberDiffDisplayAppearance
    {
        get => AppSettings.RememberDiffDisplayAppearance.Value;
        set => AppSettings.RememberDiffDisplayAppearance.Value = value;
    }

    public void ReloadDiffDisplayAppearance()
        => _ = AppSettings.DiffDisplayAppearance.GetValue(reload: !AppSettings.RememberDiffDisplayAppearance.Value);

    public bool CloseProcessDialog
    {
        get => AppSettings.CloseProcessDialog;
        set => AppSettings.CloseProcessDialog = value;
    }

    public bool ShowProcessDialogPasswordInput
    {
        get => AppSettings.ShowProcessDialogPasswordInput.Value;
        set => AppSettings.ShowProcessDialogPasswordInput.Value = value;
    }

    public string TerminalCommand
    {
        get => AppSettings.GetString(TerminalCommandKey, "") ?? "";
        set => AppSettings.SetString(TerminalCommandKey, value);
    }

    public bool ShowGitCommandLine
    {
        get => AppSettings.ShowGitCommandLine;
        set => AppSettings.ShowGitCommandLine = value;
    }

    public bool EnsureCommitMessageSecondLineEmpty
    {
        get => AppSettings.EnsureCommitMessageSecondLineEmpty;
        set => AppSettings.EnsureCommitMessageSecondLineEmpty = value;
    }

    public CommitValidationOptions CommitValidation
    {
        get => new(AppSettings.CommitValidationMaxCntCharsFirstLine, AppSettings.CommitValidationMaxCntCharsPerLine,
            AppSettings.CommitValidationSecondLineMustBeEmpty, AppSettings.CommitValidationIndentAfterFirstLine,
            AppSettings.CommitValidationAutoWrap, AppSettings.CommitValidationRegEx);
        set
        {
            AppSettings.CommitValidationMaxCntCharsFirstLine = value.MaxFirstLineLength;
            AppSettings.CommitValidationMaxCntCharsPerLine = value.MaxLineLength;
            AppSettings.CommitValidationSecondLineMustBeEmpty = value.SecondLineMustBeEmpty;
            AppSettings.CommitValidationIndentAfterFirstLine = value.IndentAfterFirstLine;
            AppSettings.CommitValidationAutoWrap = value.AutoWrap;
            AppSettings.CommitValidationRegEx = value.RegEx;
        }
    }

    public string CommitTemplates
    {
        get => AppSettings.CommitTemplates;
        set => AppSettings.CommitTemplates = value;
    }

    public bool RememberAmendCommitState
    {
        get => AppSettings.RememberAmendCommitState;
        set => AppSettings.RememberAmendCommitState = value;
    }

    public string LastCommitMessage
    {
        get => AppSettings.LastCommitMessage;
        set => AppSettings.LastCommitMessage = value;
    }

    public int CommitDialogNumberOfPreviousMessages
    {
        get => AppSettings.CommitDialogNumberOfPreviousMessages;
        set => AppSettings.CommitDialogNumberOfPreviousMessages = value;
    }

    public bool CommitDialogShowOnlyMyMessages
    {
        get => AppSettings.CommitDialogShowOnlyMyMessages;
        set => AppSettings.CommitDialogShowOnlyMyMessages = value;
    }

    public bool ShowErrorsWhenStagingFiles
    {
        get => AppSettings.ShowErrorsWhenStagingFiles;
        set => AppSettings.ShowErrorsWhenStagingFiles = value;
    }

    public bool ShowResetWorkTreeChanges
    {
        get => AppSettings.ShowResetWorkTreeChanges;
        set => AppSettings.ShowResetWorkTreeChanges = value;
    }

    public bool ShowResetAllChanges
    {
        get => AppSettings.ShowResetAllChanges;
        set => AppSettings.ShowResetAllChanges = value;
    }

    public bool ProvideAutocompletion
    {
        get => AppSettings.ProvideAutocompletion;
        set => AppSettings.ProvideAutocompletion = value;
    }

    public bool MarkIllFormedLinesInCommitMsg
    {
        get => AppSettings.MarkIllFormedLinesInCommitMsg;
        set => AppSettings.MarkIllFormedLinesInCommitMsg = value;
    }

    public string Dictionary
    {
        get => AppSettings.Dictionary;
        set => AppSettings.Dictionary = value;
    }

    public int OutputHistoryDepth
    {
        get => AppSettings.OutputHistoryDepth.Value;
        set => AppSettings.OutputHistoryDepth.Value = value;
    }

    public bool ShowOutputHistoryAsTab
    {
        get => AppSettings.ShowOutputHistoryAsTab.Value;
        set => AppSettings.ShowOutputHistoryAsTab.Value = value;
    }

    public bool OutputHistoryPanelVisible
    {
        get => AppSettings.OutputHistoryPanelVisible.Value;
        set => AppSettings.OutputHistoryPanelVisible.Value = value;
    }

    public bool UseFormCommitMessage
    {
        get => AppSettings.UseFormCommitMessage;
        set => AppSettings.UseFormCommitMessage = value;
    }

    public AvatarOptions Avatars
    {
        get => new(AppSettings.AvatarProvider, AppSettings.AvatarFallbackType, AppSettings.CustomAvatarTemplate,
            AppSettings.AvatarImageCacheDays);
        set
        {
            AppSettings.AvatarProvider = value.Provider;
            AppSettings.AvatarFallbackType = value.Fallback;
            AppSettings.CustomAvatarTemplate = value.CustomTemplate;
            AppSettings.AvatarImageCacheDays = value.CacheDays;
        }
    }

    public bool ShowAuthorAvatarInCommitInfo
    {
        get => AppSettings.ShowAuthorAvatarInCommitInfo;
        set => AppSettings.ShowAuthorAvatarInCommitInfo = value;
    }

    public bool ShowAuthorAvatarColumn
    {
        get => AppSettings.ShowAuthorAvatarColumn;
        set => AppSettings.ShowAuthorAvatarColumn = value;
    }

    public bool ShowRepoCurrentBranch
    {
        get => AppSettings.ShowRepoCurrentBranch;
        set => AppSettings.ShowRepoCurrentBranch = value;
    }

    public TruncatePathMethod TruncatePathMethod
    {
        get => AppSettings.TruncatePathMethod;
        set => AppSettings.TruncatePathMethod = value;
    }

    public AuthorInitials AuthorInitials
        => field ??= new(AppSettings.AvatarAuthorInitialsPalette, AppSettings.AvatarAuthorInitialsLuminanceThreshold);

    public FileHistoryOptions FileHistory
    {
        get => new(AppSettings.FollowRenamesInFileHistory, AppSettings.FollowRenamesInFileHistoryExactOnly,
            AppSettings.FullHistoryInFileHistory, AppSettings.SimplifyMergesInFileHistory, AppSettings.LoadFileHistoryOnShow,
            AppSettings.LoadBlameOnShow);
        set
        {
            AppSettings.FollowRenamesInFileHistory = value.FollowRenames;
            AppSettings.FollowRenamesInFileHistoryExactOnly = value.ExactRenamesOnly;
            AppSettings.FullHistoryInFileHistory = value.FullHistory;
            AppSettings.SimplifyMergesInFileHistory = value.SimplifyMerges;
            AppSettings.LoadFileHistoryOnShow = value.LoadHistoryOnShow;
            AppSettings.LoadBlameOnShow = value.LoadBlameOnShow;
        }
    }

    public bool ShowCommitAndPush
    {
        get => AppSettings.ShowCommitAndPush;
        set => AppSettings.ShowCommitAndPush = value;
    }

    public bool AlwaysShowCheckoutBranchDlg
    {
        get => AppSettings.AlwaysShowCheckoutBranchDlg;
        set => AppSettings.AlwaysShowCheckoutBranchDlg = value;
    }

    public bool UseDefaultCheckoutBranchAction
    {
        get => AppSettings.UseDefaultCheckoutBranchAction;
        set => AppSettings.UseDefaultCheckoutBranchAction = value;
    }

    public bool AutoNormaliseBranchName
    {
        get => AppSettings.AutoNormaliseBranchName.Value;
        set => AppSettings.AutoNormaliseBranchName.Value = value;
    }

    public string AutoNormaliseSymbol
    {
        get => AppSettings.AutoNormaliseSymbol;
        set => AppSettings.AutoNormaliseSymbol = value;
    }

    public bool CommitAndPushForcedWhenAmend
    {
        get => AppSettings.CommitAndPushForcedWhenAmend;
        set => AppSettings.CommitAndPushForcedWhenAmend = value;
    }

    public bool RelativeDate
    {
        get => AppSettings.RelativeDate;
        set => AppSettings.RelativeDate = value;
    }

    public bool RevisionGraphDrawNonRelativesGray
    {
        get => AppSettings.RevisionGraphDrawNonRelativesGray;
        set => AppSettings.RevisionGraphDrawNonRelativesGray = value;
    }

    public bool RevisionGraphDrawNonRelativesTextGray
    {
        get => AppSettings.RevisionGraphDrawNonRelativesTextGray;
        set => AppSettings.RevisionGraphDrawNonRelativesTextGray = value;
    }

    public bool MulticolorBranches
    {
        get => AppSettings.MulticolorBranches;
        set => AppSettings.MulticolorBranches = value;
    }

    public bool RevisionGraphShowArtificialCommits
    {
        get => AppSettings.RevisionGraphShowArtificialCommits;
        set => AppSettings.RevisionGraphShowArtificialCommits = value;
    }

    public bool ShowStashes
    {
        get => AppSettings.ShowStashes;
        set => AppSettings.ShowStashes = value;
    }

    public bool ShowSessionRefs
    {
        get => AppSettings.ShowSessionRefs;
        set => AppSettings.ShowSessionRefs = value;
    }

    public bool ShowSuperprojectBranches
    {
        get => AppSettings.ShowSuperprojectBranches;
        set => AppSettings.ShowSuperprojectBranches = value;
    }

    public bool ShowSuperprojectRemoteBranches
    {
        get => AppSettings.ShowSuperprojectRemoteBranches;
        set => AppSettings.ShowSuperprojectRemoteBranches = value;
    }

    public bool ShowSuperprojectTags
    {
        get => AppSettings.ShowSuperprojectTags;
        set => AppSettings.ShowSuperprojectTags = value;
    }

    public bool UseHistogramDiffAlgorithm
    {
        get => AppSettings.UseHistogramDiffAlgorithm;
        set => AppSettings.UseHistogramDiffAlgorithm = value;
    }

    public bool IncludeUntrackedFilesInAutoStash
    {
        get => AppSettings.IncludeUntrackedFilesInAutoStash;
        set => AppSettings.IncludeUntrackedFilesInAutoStash = value;
    }

    public bool IncludeUntrackedFilesInManualStash
    {
        get => AppSettings.IncludeUntrackedFilesInManualStash;
        set => AppSettings.IncludeUntrackedFilesInManualStash = value;
    }

    public bool StashKeepIndex
    {
        get => AppSettings.StashKeepIndex;
        set => AppSettings.StashKeepIndex = value;
    }

    public bool? AutoPopStashAfterCheckoutBranch
    {
        get => AppSettings.AutoPopStashAfterCheckoutBranch;
        set => AppSettings.AutoPopStashAfterCheckoutBranch = value;
    }

    public bool? AutoPopStashAfterPull
    {
        get => AppSettings.AutoPopStashAfterPull;
        set => AppSettings.AutoPopStashAfterPull = value;
    }

    public bool? DontConfirmUpdateSubmodulesOnCheckout
    {
        get => AppSettings.DontConfirmUpdateSubmodulesOnCheckout.Value;
        set => AppSettings.DontConfirmUpdateSubmodulesOnCheckout.Value = value;
    }

    public bool CreateLocalBranchForRemote
    {
        get => AppSettings.CreateLocalBranchForRemote;
        set => AppSettings.CreateLocalBranchForRemote = value;
    }

    public bool DontCommitMerge
    {
        get => AppSettings.DontCommitMerge;
        set => AppSettings.DontCommitMerge = value;
    }

    public string LastFormatPatchDir
    {
        get => AppSettings.LastFormatPatchDir;
        set => AppSettings.LastFormatPatchDir = value;
    }

    public bool ApplyPatchIgnoreWhitespace
    {
        get => AppSettings.ApplyPatchIgnoreWhitespace;
        set => AppSettings.ApplyPatchIgnoreWhitespace = value;
    }

    public bool ApplyPatchSignOff
    {
        get => AppSettings.ApplyPatchSignOff;
        set => AppSettings.ApplyPatchSignOff = value;
    }

    public bool CheckoutOtherBranchAfterReset
    {
        get => AppSettings.CheckoutOtherBranchAfterReset.Value;
        set => AppSettings.CheckoutOtherBranchAfterReset.Value = value;
    }

    public bool CommitAutomaticallyAfterCherryPick
    {
        get => AppSettings.CommitAutomaticallyAfterCherryPick;
        set => AppSettings.CommitAutomaticallyAfterCherryPick = value;
    }

    public bool AddCommitReferenceToCherryPick
    {
        get => AppSettings.AddCommitReferenceToCherryPick;
        set => AppSettings.AddCommitReferenceToCherryPick = value;
    }

    public bool RebaseAutoStash
    {
        get => AppSettings.RebaseAutoStash;
        set => AppSettings.RebaseAutoStash = value;
    }

    public bool? UpdateSubmodulesOnCheckout
    {
        get => AppSettings.UpdateSubmodulesOnCheckout;
        set => AppSettings.UpdateSubmodulesOnCheckout = value;
    }

    public bool ShowStashCount
    {
        get => AppSettings.ShowStashCount;
        set => AppSettings.ShowStashCount = value;
    }

    public bool ShowAheadBehindData
    {
        get => AppSettings.ShowAheadBehindData;
        set => AppSettings.ShowAheadBehindData = value;
    }

    public bool ShowGitStatusForArtificialCommits
    {
        get => AppSettings.ShowGitStatusForArtificialCommits;
        set => AppSettings.ShowGitStatusForArtificialCommits = value;
    }

    public int MaxRevisionGraphCommits
    {
        get => AppSettings.MaxRevisionGraphCommits;
        set => AppSettings.MaxRevisionGraphCommits = value;
    }

    public int RevisionGridQuickSearchTimeout
    {
        get => AppSettings.RevisionGridQuickSearchTimeout;
        set => AppSettings.RevisionGridQuickSearchTimeout = value;
    }

    public GitPullAction DefaultPullAction
    {
        get => AppSettings.DefaultPullAction;
        set => AppSettings.DefaultPullAction = value;
    }

    public bool AutoStash
    {
        get => AppSettings.AutoStash;
        set => AppSettings.AutoStash = value;
    }

    public GitPullAction FormPullAction
    {
        get => AppSettings.FormPullAction;
        set => AppSettings.FormPullAction = value;
    }

    public bool AlwaysShowAdvOpt
    {
        get => AppSettings.AlwaysShowAdvOpt;
        set => AppSettings.AlwaysShowAdvOpt = value;
    }

    public int RecursiveSubmodules
    {
        get => AppSettings.RecursiveSubmodules;
        set => AppSettings.RecursiveSubmodules = value;
    }

    public GitPullAction? AutoPullOnPushRejectedAction
    {
        get => AppSettings.AutoPullOnPushRejectedAction;
        set => AppSettings.AutoPullOnPushRejectedAction = value;
    }

    public bool DontShowHelpImages
    {
        get => AppSettings.DontShowHelpImages;
        set => AppSettings.DontShowHelpImages = value;
    }

    // Upstream's HelpImageDisplayUserControl: shown unless hidden once.
    public bool IsHelpExpanded(string dialog) => AppSettings.GetBool(HelpIsExpandedKey + dialog, true);

    public void SetHelpExpanded(string dialog, bool expanded) =>
        AppSettings.SetBool(HelpIsExpandedKey + dialog, expanded);

    public bool IsFileListToolbarItemVisible(string itemName) => AppSettings.GetBool(FileListToolbarVisibilityKey + itemName, true);

    public void SetFileListToolbarItemVisible(string itemName, bool visible) =>
        AppSettings.SetBool(FileListToolbarVisibilityKey + itemName, visible ? null : false);

    public bool IsBrowseToolbarItemVisible(string itemName, bool byDefault)
        => AppSettings.GetBool(BrowseToolbarVisibilityKey + itemName, byDefault);

    public void SetBrowseToolbarItemVisible(string itemName, bool visible, bool byDefault)
        => AppSettings.SetBool(BrowseToolbarVisibilityKey + itemName, visible == byDefault ? null : visible);

    public bool CheckForUncommittedChangesInCheckoutBranch
    {
        get => AppSettings.CheckForUncommittedChangesInCheckoutBranch;
        set => AppSettings.CheckForUncommittedChangesInCheckoutBranch = value;
    }

    public string Translation
    {
        get => AppSettings.Translation;
        set => AppSettings.Translation = value;
    }

    public bool CheckSettings
    {
        get => AppSettings.CheckSettings;
        set => AppSettings.CheckSettings = value;
    }

    public string CascadeShellMenuItems
    {
        get => AppSettings.CascadeShellMenuItems;
        set => AppSettings.CascadeShellMenuItems = value;
    }

    public bool AlwaysShowAllCommands
    {
        get => AppSettings.AlwaysShowAllCommands;
        set => AppSettings.AlwaysShowAllCommands = value;
    }

    public bool ShowCurrentBranchInVisualStudio
    {
        get => AppSettings.ShowCurrentBranchInVisualStudio;
        set => AppSettings.ShowCurrentBranchInVisualStudio = value;
    }

    public bool ShowBuildStatusIconColumn
    {
        get => AppSettings.ShowBuildStatusIconColumn;
        set => AppSettings.ShowBuildStatusIconColumn = value;
    }

    public bool ShowBuildStatusTextColumn
    {
        get => AppSettings.ShowBuildStatusTextColumn;
        set => AppSettings.ShowBuildStatusTextColumn = value;
    }

    public bool ShowAuthorDate
    {
        get => AppSettings.ShowAuthorDate;
        set => AppSettings.ShowAuthorDate = value;
    }

    public bool StartWithRecentWorkingDir
    {
        get => AppSettings.StartWithRecentWorkingDir;
        set => AppSettings.StartWithRecentWorkingDir = value;
    }

    public string? RecentWorkingDir
    {
        get => AppSettings.RecentWorkingDir;
        set => AppSettings.RecentWorkingDir = value ?? "";
    }

    public string DefaultCloneDestinationPath
    {
        get => AppSettings.DefaultCloneDestinationPath;
        set => AppSettings.DefaultCloneDestinationPath = value;
    }

    public bool ShowGitStatusInBrowseToolbar
    {
        get => AppSettings.ShowGitStatusInBrowseToolbar;
        set => AppSettings.ShowGitStatusInBrowseToolbar = value;
    }

    public bool ShowSubmoduleStatus
    {
        get => AppSettings.ShowSubmoduleStatus;
        set => AppSettings.ShowSubmoduleStatus = value;
    }

    public bool ShowRevisionGridTooltips
    {
        get => AppSettings.ShowRevisionGridTooltips.Value;
        set => AppSettings.ShowRevisionGridTooltips.Value = value;
    }

    public bool MergeGraphLanesHavingCommonParent
    {
        get => AppSettings.MergeGraphLanesHavingCommonParent.Value;
        set => AppSettings.MergeGraphLanesHavingCommonParent.Value = value;
    }

    public bool RenderGraphWithDiagonals
    {
        get => AppSettings.RenderGraphWithDiagonals.Value;
        set => AppSettings.RenderGraphWithDiagonals.Value = value;
    }

    public bool StraightenGraphDiagonals
    {
        get => AppSettings.StraightenGraphDiagonals.Value;
        set => AppSettings.StraightenGraphDiagonals.Value = value;
    }

    public BlameOptions BlameOptions
    {
        get => new(AppSettings.IgnoreWhitespaceOnBlame, AppSettings.DetectCopyInFileOnBlame,
            AppSettings.DetectCopyInAllOnBlame, AppSettings.BlameDisplayAuthorFirst, AppSettings.BlameShowAuthor,
            AppSettings.BlameShowAuthorDate, AppSettings.BlameShowAuthorTime, AppSettings.BlameShowLineNumbers,
            AppSettings.BlameShowOriginalFilePath, AppSettings.BlameShowAuthorAvatar);
        set
        {
            AppSettings.IgnoreWhitespaceOnBlame = value.IgnoreWhitespace;
            AppSettings.DetectCopyInFileOnBlame = value.DetectMoveInFile;
            AppSettings.DetectCopyInAllOnBlame = value.DetectMoveInAllFiles;
            AppSettings.BlameDisplayAuthorFirst = value.DisplayAuthorFirst;
            AppSettings.BlameShowAuthor = value.ShowAuthor;
            AppSettings.BlameShowAuthorDate = value.ShowAuthorDate;
            AppSettings.BlameShowAuthorTime = value.ShowAuthorTime;
            AppSettings.BlameShowLineNumbers = value.ShowLineNumbers;
            AppSettings.BlameShowOriginalFilePath = value.ShowOriginalFilePath;
            AppSettings.BlameShowAuthorAvatar = value.ShowAuthorAvatar;
        }
    }

    public bool RememberIgnoreWhiteSpacePreference
    {
        get => AppSettings.RememberIgnoreWhiteSpacePreference;
        set => AppSettings.RememberIgnoreWhiteSpacePreference = value;
    }

    public bool RememberShowEntireFilePreference
    {
        get => AppSettings.RememberShowEntireFilePreference;
        set => AppSettings.RememberShowEntireFilePreference = value;
    }

    public bool RememberNumberOfContextLines
    {
        get => AppSettings.RememberNumberOfContextLines;
        set => AppSettings.RememberNumberOfContextLines = value;
    }

    public bool RememberShowNonPrintingCharsPreference
    {
        get => AppSettings.RememberShowNonPrintingCharsPreference;
        set => AppSettings.RememberShowNonPrintingCharsPreference = value;
    }

    public bool RememberShowSyntaxHighlightingInDiff
    {
        get => AppSettings.RememberShowSyntaxHighlightingInDiff;
        set => AppSettings.RememberShowSyntaxHighlightingInDiff = value;
    }

    public int DiffVerticalRulerPosition
    {
        get => AppSettings.DiffVerticalRulerPosition;
        set => AppSettings.DiffVerticalRulerPosition = value;
    }

    public int MaxDiffFileSizeMb
    {
        get => AppSettings.MaxDiffFileSizeMb;
        set => AppSettings.MaxDiffFileSizeMb = value;
    }

    public bool ShowAvailableDiffTools
    {
        get => AppSettings.ShowAvailableDiffTools;
        set => AppSettings.ShowAvailableDiffTools = value;
    }

    public bool ShowDiffForAllParents
    {
        get => AppSettings.ShowDiffForAllParents;
        set => AppSettings.ShowDiffForAllParents = value;
    }

    public bool OmitUninterestingDiff
    {
        get => AppSettings.OmitUninterestingDiff;
        set => AppSettings.OmitUninterestingDiff = value;
    }

    public bool AutomaticContinuousScroll
    {
        get => AppSettings.AutomaticContinuousScroll;
        set => AppSettings.AutomaticContinuousScroll = value;
    }

    public int AutomaticContinuousScrollDelay => AppSettings.AutomaticContinuousScrollDelay;

    // Upstream's runtime settings: the value of this run, read back from the saved default unless remembered.
    public DiffOptions InitialDiffOptions()
        => new(AppSettings.IgnoreWhitespaceKind.GetValue(reload: !AppSettings.RememberIgnoreWhiteSpacePreference),
            AppSettings.NumberOfContextLines,
            AppSettings.ShowEntireFile.GetValue(reload: !AppSettings.RememberShowEntireFilePreference),
            ShowNonPrintingChars: AppSettings.ShowNonPrintingChars.GetValue(
                reload: !AppSettings.RememberShowNonPrintingCharsPreference),
            ShowSyntaxHighlighting: AppSettings.ShowSyntaxHighlightingInDiff.GetValue(
                reload: !AppSettings.RememberShowSyntaxHighlightingInDiff));

    public void SetDiffOptions(DiffOptions options)
    {
        AppSettings.IgnoreWhitespaceKind.Value = options.IgnoreWhitespace;
        AppSettings.ShowEntireFile.Value = options.ShowEntireFile;
        AppSettings.ShowNonPrintingChars.Value = options.ShowNonPrintingChars;
        AppSettings.ShowSyntaxHighlightingInDiff.Value = options.ShowSyntaxHighlighting;

        // Stored only when remembered (upstream's setter decides).
        AppSettings.NumberOfContextLines = options.ContextLines;
    }

    public void SaveDiffOptionsAsDefault()
    {
        // Upstream's loop over AppSettings' static fields (the properties' backing fields), so a runtime setting upstream
        // adds is saved too.
        foreach (System.Reflection.FieldInfo field in typeof(AppSettings).GetFields(System.Reflection.BindingFlags.Public
                     | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
        {
            (field.GetValue(null) as GitCommands.Settings.IRuntimeSetting)?.Save();
        }

        AppSettings.SaveSettings();
    }

    public bool ShowCurrentBranchOnly
    {
        get => AppSettings.ShowCurrentBranchOnly.Value;
        set => AppSettings.ShowCurrentBranchOnly.Value = value;
    }

    public bool HideMergeCommits
    {
        get => AppSettings.HideMergeCommits;
        set => AppSettings.HideMergeCommits = value;
    }

    public bool ShowOnlyFirstParent
    {
        get => AppSettings.ShowOnlyFirstParent;
        set => AppSettings.ShowOnlyFirstParent = value;
    }

    public bool ShowSimplifyByDecoration
    {
        get => AppSettings.ShowSimplifyByDecoration;
        set => AppSettings.ShowSimplifyByDecoration = value;
    }

    public CommitInfoPosition CommitInfoPosition
    {
        get => AppSettings.CommitInfoPosition.Value;
        set => AppSettings.CommitInfoPosition.Value = value;
    }

    public bool ShowSplitViewLayout
    {
        get => AppSettings.ShowSplitViewLayout.Value;
        set => AppSettings.ShowSplitViewLayout.Value = value;
    }

    public IReadOnlyList<string> RevisionFilterDropdowns
    {
        get => AppSettings.RevisionFilterDropdowns;
        set => AppSettings.RevisionFilterDropdowns = [.. value];
    }

    public bool ShowsRepoObjectsTree(RepoObjectKind root) => root switch
    {
        RepoObjectKind.BranchesRoot => AppSettings.RepoObjectsTreeShowBranches,
        RepoObjectKind.RemotesRoot => AppSettings.RepoObjectsTreeShowRemotes,
        RepoObjectKind.WorktreesRoot => AppSettings.RepoObjectsTreeShowWorktrees,
        RepoObjectKind.TagsRoot => AppSettings.RepoObjectsTreeShowTags,
        RepoObjectKind.SubmodulesRoot => AppSettings.RepoObjectsTreeShowSubmodules,
        RepoObjectKind.StashesRoot => AppSettings.RepoObjectsTreeShowStashes,
        _ => false,
    };

    public void ShowRepoObjectsTree(RepoObjectKind root, bool show)
    {
        switch (root)
        {
            case RepoObjectKind.BranchesRoot:
                AppSettings.RepoObjectsTreeShowBranches = show;
                break;
            case RepoObjectKind.RemotesRoot:
                AppSettings.RepoObjectsTreeShowRemotes = show;
                break;
            case RepoObjectKind.WorktreesRoot:
                AppSettings.RepoObjectsTreeShowWorktrees = show;
                break;
            case RepoObjectKind.TagsRoot:
                AppSettings.RepoObjectsTreeShowTags = show;
                break;
            case RepoObjectKind.SubmodulesRoot:
                AppSettings.RepoObjectsTreeShowSubmodules = show;
                break;
            case RepoObjectKind.StashesRoot:
                AppSettings.RepoObjectsTreeShowStashes = show;
                break;
        }
    }

    public IReadOnlyList<RepoObjectKind> RepoObjectsTreeOrder
    {
        get =>
        [
            .. RepoObjectsTree.Roots.OrderBy(root => root switch
            {
                RepoObjectKind.BranchesRoot => AppSettings.RepoObjectsTreeBranchesIndex,
                RepoObjectKind.RemotesRoot => AppSettings.RepoObjectsTreeRemotesIndex,
                RepoObjectKind.WorktreesRoot => AppSettings.RepoObjectsTreeWorktreesIndex,
                RepoObjectKind.TagsRoot => AppSettings.RepoObjectsTreeTagsIndex,
                RepoObjectKind.SubmodulesRoot => AppSettings.RepoObjectsTreeSubmodulesIndex,
                _ => AppSettings.RepoObjectsTreeStashesIndex,
            })
        ];
        set
        {
            List<RepoObjectKind> order = [.. value];
            AppSettings.RepoObjectsTreeBranchesIndex = order.IndexOf(RepoObjectKind.BranchesRoot);
            AppSettings.RepoObjectsTreeRemotesIndex = order.IndexOf(RepoObjectKind.RemotesRoot);
            AppSettings.RepoObjectsTreeWorktreesIndex = order.IndexOf(RepoObjectKind.WorktreesRoot);
            AppSettings.RepoObjectsTreeTagsIndex = order.IndexOf(RepoObjectKind.TagsRoot);
            AppSettings.RepoObjectsTreeSubmodulesIndex = order.IndexOf(RepoObjectKind.SubmodulesRoot);
            AppSettings.RepoObjectsTreeStashesIndex = order.IndexOf(RepoObjectKind.StashesRoot);
        }
    }

    public GridViewOptions GridViewOptions
    {
        get => new(AppSettings.ShowTags, AppSettings.ShowRemoteBranches, AppSettings.ShowCommitBodyInRevisionGrid,
            AppSettings.ShowGitNotes, AppSettings.ShowGitNotesColumn.Value, AppSettings.ShowAnnotatedTagsMessages);
        set
        {
            AppSettings.ShowTags = value.ShowTags;
            AppSettings.ShowRemoteBranches = value.ShowRemoteBranches;
            AppSettings.ShowCommitBodyInRevisionGrid = value.ShowCommitBody;
            AppSettings.ShowGitNotes = value.ShowGitNotes;
            AppSettings.ShowGitNotesColumn.Value = value.NotesInSeparateColumn;
        }
    }

    public GridColumns GridColumns
    {
        get => new(AppSettings.ShowRevisionGridGraphColumn, AppSettings.ShowAuthorNameColumn,
            AppSettings.ShowDateColumn,
            AppSettings.ShowObjectIdColumn);
        set
        {
            AppSettings.ShowRevisionGridGraphColumn = value.Graph;
            AppSettings.ShowAuthorNameColumn = value.AuthorName;
            AppSettings.ShowDateColumn = value.Date;
            AppSettings.ShowObjectIdColumn = value.ObjectId;
        }
    }

    public bool HighlightAuthoredRevisions
    {
        get => AppSettings.HighlightAuthoredRevisions;
        set => AppSettings.HighlightAuthoredRevisions = value;
    }

    public bool FillRefLabels
    {
        get => AppSettings.FillRefLabels;
        set => AppSettings.FillRefLabels = value;
    }

    public bool RevisionGraphDrawAlternateBackColor
    {
        get => AppSettings.RevisionGraphDrawAlternateBackColor;
        set => AppSettings.RevisionGraphDrawAlternateBackColor = value;
    }

    public CommitInfoOptions CommitInfoOptions
    {
        get => new(AppSettings.CommitInfoShowContainedInBranchesLocal,
            AppSettings.CommitInfoShowContainedInBranchesRemote,
            AppSettings.CommitInfoShowContainedInBranchesRemoteIfNoLocal, AppSettings.CommitInfoShowContainedInTags,
            AppSettings.ShowAnnotatedTagsMessages, AppSettings.CommitInfoShowTagThisCommitDerivesFrom);
        set
        {
            AppSettings.CommitInfoShowContainedInBranchesLocal = value.BranchesLocal;
            AppSettings.CommitInfoShowContainedInBranchesRemote = value.BranchesRemote;
            AppSettings.CommitInfoShowContainedInBranchesRemoteIfNoLocal = value.BranchesRemoteIfNoLocal;
            AppSettings.CommitInfoShowContainedInTags = value.Tags;
            AppSettings.ShowAnnotatedTagsMessages = value.AnnotatedTagsMessages;
            AppSettings.CommitInfoShowTagThisCommitDerivesFrom = value.DerivesFromTag;
        }
    }

    public bool ShowGpgInformation
    {
        get => AppSettings.ShowGpgInformation.Value;
        set => AppSettings.ShowGpgInformation.Value = value;
    }

    public bool ShowConsoleTab
    {
        get => AppSettings.ShowConEmuTab.Value;
        set => AppSettings.ShowConEmuTab.Value = value;
    }

    public bool UseConsoleEmulatorForCommands
    {
        get => AppSettings.UseConsoleEmulatorForCommands.Value;
        set => AppSettings.UseConsoleEmulatorForCommands.Value = value;
    }

    public string ConsoleEmulatorName
    {
        get => AppSettings.ConsoleEmulatorName.Value;
        set => AppSettings.ConsoleEmulatorName.Value = value;
    }

    public string ConsoleTheme
    {
        get => AppSettings.ConEmuStyle.Value;
        set => AppSettings.ConEmuStyle.Value = value;
    }

    public string ConsoleShellName
    {
        get => AppSettings.ConEmuTerminal.Value;
        set => AppSettings.ConEmuTerminal.Value = value;
    }

    public DiffListSortType DiffListSorting
    {
        get => AppSettings.DiffListSorting;
        set => AppSettings.DiffListSorting = value;
    }

    public bool FileStatusMergeSingleItemWithFolder
    {
        get => AppSettings.FileStatusMergeSingleItemWithFolder.Value;
        set => AppSettings.FileStatusMergeSingleItemWithFolder.Value = value;
    }

    public bool FileStatusShowGroupNodesInFlatList
    {
        get => AppSettings.FileStatusShowGroupNodesInFlatList.Value;
        set => AppSettings.FileStatusShowGroupNodesInFlatList.Value = value;
    }

    public bool ShowFindInCommitFilesGitGrep
    {
        get => AppSettings.ShowFindInCommitFilesGitGrep.Value;
        set => AppSettings.ShowFindInCommitFilesGitGrep.Value = value;
    }

    public int FindInFilesGitGrepTypeIndex
    {
        get => AppSettings.FileStatusFindInFilesGitGrepTypeIndex.Value;
        set => AppSettings.FileStatusFindInFilesGitGrepTypeIndex.Value = value;
    }

    public bool GitGrepIgnoreCase
    {
        get => AppSettings.GitGrepIgnoreCase.Value;
        set => AppSettings.GitGrepIgnoreCase.Value = value;
    }

    public bool GitGrepMatchWholeWord
    {
        get => AppSettings.GitGrepMatchWholeWord.Value;
        set => AppSettings.GitGrepMatchWholeWord.Value = value;
    }

    public string GitGrepUserArguments
    {
        get => AppSettings.GitGrepUserArguments.Value;
        set => AppSettings.GitGrepUserArguments.Value = value;
    }

    public bool CloseCommitDialogAfterLastCommit
    {
        get => AppSettings.CloseCommitDialogAfterLastCommit;
        set => AppSettings.CloseCommitDialogAfterLastCommit = value;
    }

    public bool RefreshCommitDialogOnFocus
    {
        get => AppSettings.RefreshArtificialCommitOnApplicationActivated;
        set => AppSettings.RefreshArtificialCommitOnApplicationActivated = value;
    }

    public bool CommitDialogSelectStagedOnEnterMessage
    {
        get => AppSettings.CommitDialogSelectStagedOnEnterMessage.Value;
        set => AppSettings.CommitDialogSelectStagedOnEnterMessage.Value = value;
    }

    public bool CommitDialogSelectionFilter => AppSettings.CommitDialogSelectionFilter;

    public bool Asks(Confirmation confirmation) => confirmation switch
    {
        Confirmation.Amend => !AppSettings.DontConfirmAmend.Value,
        Confirmation.UndoLastCommit => !AppSettings.DontConfirmUndoLastCommit.Value,
        Confirmation.CommitWithoutBranch => !AppSettings.DontConfirmCommitIfNoBranch.Value,
        Confirmation.Rebase => !AppSettings.DontConfirmRebase.Value,
        Confirmation.FetchAndPrune => !AppSettings.DontConfirmFetchAndPruneAll.Value,
        Confirmation.PushNewBranch => !AppSettings.DontConfirmPushNewBranch.Value,
        Confirmation.AddTrackingRef => !AppSettings.DontConfirmAddTrackingRef.Value,
        Confirmation.DeleteUnmergedBranch => !AppSettings.DontConfirmDeleteUnmergedBranch.Value,
        Confirmation.BranchCheckout => AppSettings.ConfirmBranchCheckout.Value,
        Confirmation.StashDrop => !AppSettings.DontConfirmStashDrop.Value,
        Confirmation.SwitchWorktree => !AppSettings.DontConfirmSwitchWorktree.Value,
        Confirmation.ResolveConflicts => !AppSettings.DontConfirmResolveConflicts.Value,
        Confirmation.CommitAfterConflictsResolved => !AppSettings.DontConfirmCommitAfterConflictsResolved.Value,
        Confirmation.SecondAbortConfirmation => !AppSettings.DontConfirmSecondAbortConfirmation.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(confirmation)),
    };

    public void SetAsks(Confirmation confirmation, bool ask)
    {
        switch (confirmation)
        {
            case Confirmation.Amend:
                AppSettings.DontConfirmAmend.Value = !ask;
                break;
            case Confirmation.UndoLastCommit:
                AppSettings.DontConfirmUndoLastCommit.Value = !ask;
                break;
            case Confirmation.CommitWithoutBranch:
                AppSettings.DontConfirmCommitIfNoBranch.Value = !ask;
                break;
            case Confirmation.Rebase:
                AppSettings.DontConfirmRebase.Value = !ask;
                break;
            case Confirmation.FetchAndPrune:
                AppSettings.DontConfirmFetchAndPruneAll.Value = !ask;
                break;
            case Confirmation.PushNewBranch:
                AppSettings.DontConfirmPushNewBranch.Value = !ask;
                break;
            case Confirmation.AddTrackingRef:
                AppSettings.DontConfirmAddTrackingRef.Value = !ask;
                break;
            case Confirmation.DeleteUnmergedBranch:
                AppSettings.DontConfirmDeleteUnmergedBranch.Value = !ask;
                break;
            case Confirmation.BranchCheckout:
                AppSettings.ConfirmBranchCheckout.Value = ask;
                break;
            case Confirmation.StashDrop:
                AppSettings.DontConfirmStashDrop.Value = !ask;
                break;
            case Confirmation.SwitchWorktree:
                AppSettings.DontConfirmSwitchWorktree.Value = !ask;
                break;
            case Confirmation.ResolveConflicts:
                AppSettings.DontConfirmResolveConflicts.Value = !ask;
                break;
            case Confirmation.CommitAfterConflictsResolved:
                AppSettings.DontConfirmCommitAfterConflictsResolved.Value = !ask;
                break;
            case Confirmation.SecondAbortConfirmation:
                AppSettings.DontConfirmSecondAbortConfirmation.Value = !ask;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(confirmation));
        }
    }

    public LocalChangesAction CheckoutBranchAction
    {
        get => AppSettings.CheckoutBranchAction;
        set => AppSettings.CheckoutBranchAction = value;
    }

    public string? SerializedHotkeys
    {
        get => AppSettings.SerializedHotkeys;
        set => AppSettings.SerializedHotkeys = value ?? "";
    }

    public ThemeId Theme
    {
        get => AppSettings.ThemeId;
        set => AppSettings.ThemeId = value;
    }

    public IReadOnlyList<string> ThemeVariations
    {
        get => AppSettings.ThemeVariations;
        set => AppSettings.ThemeVariations = [.. value];
    }

    public int RecentRepositoriesHistorySize
    {
        get => AppSettings.RecentRepositoriesHistorySize;
        set => AppSettings.RecentRepositoriesHistorySize = value;
    }

    public RecentRepositoryMenuSettings RecentRepositoryMenu
    {
        get => new(AppSettings.MaxTopRepositories, AppSettings.HideTopRepositoriesFromRecentList.Value,
            AppSettings.ShorteningRecentRepoPathStrategy, AppSettings.SortTopRepos, AppSettings.SortRecentRepos,
            AppSettings.RecentReposComboMinWidth);
        set
        {
            AppSettings.MaxTopRepositories = value.MaxTopRepositories;
            AppSettings.HideTopRepositoriesFromRecentList.Value = value.HideTopRepositoriesFromRecentList;
            AppSettings.ShorteningRecentRepoPathStrategy = value.Shortening;
            AppSettings.SortTopRepos = value.SortTopRepos;
            AppSettings.SortRecentRepos = value.SortRecentRepos;
            AppSettings.RecentReposComboMinWidth = value.ComboMinWidth;
        }
    }

    public string GitCommand
    {
        get => AppSettings.GitCommandValue;
        set => AppSettings.GitCommandValue = value;
    }

    public string LinuxToolsDir
    {
        get => AppSettings.LinuxToolsDir;
        set => AppSettings.LinuxToolsDir = value;
    }

    public string CustomHomeDir
    {
        get => AppSettings.CustomHomeDir;
        set => AppSettings.CustomHomeDir = value;
    }

    public bool UserProfileHomeDir
    {
        get => AppSettings.UserProfileHomeDir;
        set => AppSettings.UserProfileHomeDir = value;
    }

    public string SshPath
    {
        get => AppSettings.SshPath;
        set => AppSettings.SshPath = value;
    }

    public string Plink
    {
        get => AppSettings.Plink;
        set => AppSettings.Plink = value;
    }

    public string Puttygen
    {
        get => AppSettings.Puttygen;
        set => AppSettings.Puttygen = value;
    }

    public string Pageant
    {
        get => AppSettings.Pageant;
        set => AppSettings.Pageant = value;
    }

    public bool AutoStartPageant
    {
        get => AppSettings.AutoStartPageant;
        set => AppSettings.AutoStartPageant = value;
    }

    // A runtime setting upstream's page sets and saves at once.
    public RevisionSortOrder RevisionSortOrder
    {
        get => AppSettings.RevisionSortOrder.Value;
        set
        {
            AppSettings.RevisionSortOrder.Value = value;
            AppSettings.RevisionSortOrder.Save();
        }
    }

    public GitRefsSortBy RefsSortBy
    {
        get => AppSettings.RefsSortBy;
        set => AppSettings.RefsSortBy = value;
    }

    public GitRefsSortOrder RefsSortOrder
    {
        get => AppSettings.RefsSortOrder;
        set => AppSettings.RefsSortOrder = value;
    }

    public string PrioritizedBranchNames
    {
        get => AppSettings.PrioritizedBranchNames;
        set => AppSettings.PrioritizedBranchNames = value;
    }

    public string PrioritizedRemoteNames
    {
        get => AppSettings.PrioritizedRemoteNames;
        set => AppSettings.PrioritizedRemoteNames = value;
    }

    public FontSetting? GetFont(AppFont font) =>
        FontSetting.Parse(AppSettings.GetString(FontSetting.KeyOf(font), null));

    public void SetFont(AppFont font, FontSetting? value)
        => AppSettings.SettingsContainer.SetString(FontSetting.KeyOf(font), value?.ToSettingString());

    public void Save() => AppSettings.SaveSettings();
}

/// <summary>
///  Keeps the preferences for the life of the process. Tests use it so they never write the user's settings file.
/// </summary>
public sealed class InMemoryAppPreferences : IAppPreferences
{
    public bool CloseCommitDialogAfterCommit { get; set; } = true;

    public bool StageInSuperprojectAfterCommit { get; set; } = true;

    public bool ShowEolMarkerAsGlyph { get; set; }

    public bool UseBrowseForFileHistory { get; set; } = true;

    public bool UseDiffViewerForBlame { get; set; }

    public bool OpenSubmoduleDiffInSeparateWindow { get; set; }

    // Off here, where upstream's default is on: the tests of the viewer's own colors would otherwise need git's.
    public bool UseGitColoring { get; set; }

    public bool ReverseGitColoring { get; set; } = true;

    public GitCommands.Settings.DiffDisplayAppearance DiffDisplayAppearance { get; set; }

    public bool RememberDiffDisplayAppearance { get; set; }

    public void ReloadDiffDisplayAppearance()
    {
        if (!RememberDiffDisplayAppearance)
        {
            DiffDisplayAppearance = GitCommands.Settings.DiffDisplayAppearance.Patch;
        }
    }

    public bool CloseProcessDialog { get; set; }

    public bool ShowProcessDialogPasswordInput { get; set; }

    public string TerminalCommand { get; set; } = "";

    public bool ShowGitCommandLine { get; set; }

    // Upstream's defaults.
    public bool EnsureCommitMessageSecondLineEmpty { get; set; } = true;

    public CommitValidationOptions CommitValidation { get; set; } = new();

    public string CommitTemplates { get; set; } = "";

    public bool RememberAmendCommitState { get; set; } = true;

    public string LastCommitMessage { get; set; } = "";

    public int CommitDialogNumberOfPreviousMessages { get; set; } = 6;

    public bool CommitDialogShowOnlyMyMessages { get; set; }

    public bool ShowErrorsWhenStagingFiles { get; set; } = true;

    public bool ShowResetWorkTreeChanges { get; set; } = true;

    public bool ShowResetAllChanges { get; set; } = true;

    public bool ProvideAutocompletion { get; set; } = true;

    public bool MarkIllFormedLinesInCommitMsg { get; set; } = true;

    public string Dictionary { get; set; } = "en-US";

    public int OutputHistoryDepth { get; set; } = 20;

    public bool ShowOutputHistoryAsTab { get; set; } = true;

    public bool OutputHistoryPanelVisible { get; set; }

    public bool UseFormCommitMessage { get; set; } = true;

    public AvatarOptions Avatars { get; set; } = new();

    public bool ShowAuthorAvatarInCommitInfo { get; set; } = true;

    public bool ShowAuthorAvatarColumn { get; set; } = true;

    public bool ShowRepoCurrentBranch { get; set; } = true;

    public TruncatePathMethod TruncatePathMethod { get; set; }

    // Upstream's default palette and threshold.
    public AuthorInitials AuthorInitials { get; } = new("SlateGray,RoyalBlue,Purple,OrangeRed,Teal,OliveDrab", 0.5f);

    public FileHistoryOptions FileHistory { get; set; } = new();

    public bool ShowCommitAndPush { get; set; } = true;

    public bool AlwaysShowCheckoutBranchDlg { get; set; }

    public bool UseDefaultCheckoutBranchAction { get; set; }

    public bool AutoNormaliseBranchName { get; set; } = true;

    public string AutoNormaliseSymbol { get; set; } = "_";

    public bool CommitAndPushForcedWhenAmend { get; set; }

    public bool RelativeDate { get; set; } = true;

    public bool RevisionGraphDrawNonRelativesGray { get; set; } = true;

    public bool RevisionGraphDrawNonRelativesTextGray { get; set; }

    public bool MulticolorBranches { get; set; } = true;

    // Off, unlike upstream: the tests count the commits git lists; the ones about the artificial rows turn it on.
    public bool RevisionGraphShowArtificialCommits { get; set; }

    // Off, unlike upstream, for the same reason; the tests about the stash rows turn it on.
    public bool ShowStashes { get; set; }

    public bool ShowSessionRefs { get; set; }

    public bool ShowSuperprojectBranches { get; set; } = true;

    public bool ShowSuperprojectRemoteBranches { get; set; }

    public bool ShowSuperprojectTags { get; set; }

    // Upstream's defaults of the General page.
    public bool UseHistogramDiffAlgorithm { get; set; }

    public bool IncludeUntrackedFilesInAutoStash { get; set; }

    public bool IncludeUntrackedFilesInManualStash { get; set; }

    public bool StashKeepIndex { get; set; }

    public bool? AutoPopStashAfterCheckoutBranch { get; set; }

    public bool? AutoPopStashAfterPull { get; set; }

    public bool? DontConfirmUpdateSubmodulesOnCheckout { get; set; }

    public bool CreateLocalBranchForRemote { get; set; }

    public bool DontCommitMerge { get; set; }

    public string LastFormatPatchDir { get; set; } = "";

    public bool ApplyPatchIgnoreWhitespace { get; set; }

    public bool ApplyPatchSignOff { get; set; }

    public bool CommitAutomaticallyAfterCherryPick { get; set; }

    public bool CheckoutOtherBranchAfterReset { get; set; } = true;

    public bool AddCommitReferenceToCherryPick { get; set; }

    public bool RebaseAutoStash { get; set; }

    public bool? UpdateSubmodulesOnCheckout { get; set; }

    public bool ShowStashCount { get; set; }

    public bool ShowAheadBehindData { get; set; } = true;

    public bool ShowGitStatusForArtificialCommits { get; set; } = true;

    public int MaxRevisionGraphCommits { get; set; } = 100000;

    public int RevisionGridQuickSearchTimeout { get; set; } = 4000;

    public GitPullAction DefaultPullAction { get; set; } = GitPullAction.Merge;

    public bool AutoStash { get; set; }

    public GitPullAction FormPullAction { get; set; } = GitPullAction.Merge;

    public bool AlwaysShowAdvOpt { get; set; }

    public int RecursiveSubmodules { get; set; } = 1;

    public GitPullAction? AutoPullOnPushRejectedAction { get; set; }

    public bool DontShowHelpImages { get; set; }

    private readonly Dictionary<string, bool> _helpExpanded = [];
    private readonly HashSet<string> _hiddenFileListToolbarItems = [];
    private readonly Dictionary<string, bool> _browseToolbarItems = [];

    public bool IsHelpExpanded(string dialog) => _helpExpanded.GetValueOrDefault(dialog, true);

    public void SetHelpExpanded(string dialog, bool expanded) => _helpExpanded[dialog] = expanded;

    public bool IsFileListToolbarItemVisible(string itemName) => !_hiddenFileListToolbarItems.Contains(itemName);

    public void SetFileListToolbarItemVisible(string itemName, bool visible)
    {
        if (visible)
        {
            _hiddenFileListToolbarItems.Remove(itemName);
        }
        else
        {
            _hiddenFileListToolbarItems.Add(itemName);
        }
    }

    public bool IsBrowseToolbarItemVisible(string itemName, bool byDefault)
        => _browseToolbarItems.GetValueOrDefault(itemName, byDefault);

    public void SetBrowseToolbarItemVisible(string itemName, bool visible, bool byDefault)
        => _browseToolbarItems[itemName] = visible;

    public bool CheckForUncommittedChangesInCheckoutBranch { get; set; } = true;

    public string Translation { get; set; } = "";

    public bool CheckSettings { get; set; } = true;

    // Upstream's defaults.
    public string CascadeShellMenuItems { get; set; } = "110111000111111111";

    public bool AlwaysShowAllCommands { get; set; }

    public bool ShowCurrentBranchInVisualStudio { get; set; } = true;

    public bool ShowBuildStatusIconColumn { get; set; } = true;

    public bool ShowBuildStatusTextColumn { get; set; }

    public bool ShowAuthorDate { get; set; } = true;

    public bool StartWithRecentWorkingDir { get; set; }

    public string? RecentWorkingDir { get; set; }

    public string DefaultCloneDestinationPath { get; set; } = "";

    public bool ShowGitStatusInBrowseToolbar { get; set; } = true;

    public bool ShowSubmoduleStatus { get; set; }

    public bool ShowRevisionGridTooltips { get; set; } = true;

    public bool MergeGraphLanesHavingCommonParent { get; set; } = true;

    public bool RenderGraphWithDiagonals { get; set; } = true;

    public bool StraightenGraphDiagonals { get; set; } = true;

    public BlameOptions BlameOptions { get; set; } = new();

    public bool RememberIgnoreWhiteSpacePreference { get; set; } = true;

    public bool RememberShowEntireFilePreference { get; set; }

    public bool RememberNumberOfContextLines { get; set; }

    public bool RememberShowNonPrintingCharsPreference { get; set; }

    public bool RememberShowSyntaxHighlightingInDiff { get; set; } = true;

    public int DiffVerticalRulerPosition { get; set; }

    public int MaxDiffFileSizeMb { get; set; } = Diff.FileContent.DefaultMaxFileSizeMb;

    public bool ShowAvailableDiffTools { get; set; } = true;

    public bool ShowDiffForAllParents { get; set; } = true;

    public bool OmitUninterestingDiff { get; set; }

    public bool AutomaticContinuousScroll { get; set; }

    public int AutomaticContinuousScrollDelay { get; set; } = 600;

    // The values of this run and the saved defaults, as upstream's runtime settings keep them.
    private DiffOptions _diffOptions = new();
    private DiffOptions _savedDiffOptions = new();

    public DiffOptions InitialDiffOptions()
    {
        _diffOptions = _diffOptions with
        {
            IgnoreWhitespace = RememberIgnoreWhiteSpacePreference
                ? _diffOptions.IgnoreWhitespace
                : _savedDiffOptions.IgnoreWhitespace,
            ShowEntireFile = RememberShowEntireFilePreference
                ? _diffOptions.ShowEntireFile
                : _savedDiffOptions.ShowEntireFile,
            ShowNonPrintingChars = RememberShowNonPrintingCharsPreference
                ? _diffOptions.ShowNonPrintingChars
                : _savedDiffOptions.ShowNonPrintingChars,
            ShowSyntaxHighlighting = RememberShowSyntaxHighlightingInDiff
                ? _diffOptions.ShowSyntaxHighlighting
                : _savedDiffOptions.ShowSyntaxHighlighting,
        };
        return _diffOptions with
        {
            ContextLines = RememberNumberOfContextLines
                ? _savedDiffOptions.ContextLines
                : DiffOptions.DefaultContextLines,
        };
    }

    public void SetDiffOptions(DiffOptions options)
    {
        _diffOptions = options;
        if (RememberNumberOfContextLines)
        {
            _savedDiffOptions = _savedDiffOptions with { ContextLines = options.ContextLines };
        }
    }

    public void SaveDiffOptionsAsDefault()
        => _savedDiffOptions = _savedDiffOptions with
        {
            IgnoreWhitespace = _diffOptions.IgnoreWhitespace,
            ShowEntireFile = _diffOptions.ShowEntireFile,
            ShowNonPrintingChars = _diffOptions.ShowNonPrintingChars,
            ShowSyntaxHighlighting = _diffOptions.ShowSyntaxHighlighting,
        };

    /// <summary>
    ///  Puts the diff view options back to upstream's defaults.
    /// </summary>
    public void ResetDiffOptions()
    {
        RememberIgnoreWhiteSpacePreference = true;
        RememberShowEntireFilePreference = false;
        RememberNumberOfContextLines = false;
        RememberShowNonPrintingCharsPreference = false;
        RememberShowSyntaxHighlightingInDiff = true;
        OmitUninterestingDiff = false;
        _diffOptions = new DiffOptions();
        _savedDiffOptions = new DiffOptions();
    }

    public bool ShowCurrentBranchOnly { get; set; }

    public bool HideMergeCommits { get; set; }

    public bool ShowOnlyFirstParent { get; set; }

    public bool ShowSimplifyByDecoration { get; set; }

    public CommitInfoPosition CommitInfoPosition { get; set; }

    public bool ShowSplitViewLayout { get; set; } = true;

    public IReadOnlyList<string> RevisionFilterDropdowns { get; set; } = [];

    private readonly HashSet<RepoObjectKind> _hiddenTrees = [];

    public bool ShowsRepoObjectsTree(RepoObjectKind root) => !_hiddenTrees.Contains(root);

    public void ShowRepoObjectsTree(RepoObjectKind root, bool show)
    {
        if (show)
        {
            _hiddenTrees.Remove(root);
        }
        else
        {
            _hiddenTrees.Add(root);
        }
    }

    public IReadOnlyList<RepoObjectKind> RepoObjectsTreeOrder { get; set; } = RepoObjectsTree.Roots;

    public GridViewOptions GridViewOptions { get; set; } = new();

    public GridColumns GridColumns { get; set; } = new();

    public bool HighlightAuthoredRevisions { get; set; } = true;

    public bool FillRefLabels { get; set; }

    public bool RevisionGraphDrawAlternateBackColor { get; set; } = true;

    public CommitInfoOptions CommitInfoOptions { get; set; } = new();

    public bool ShowGpgInformation { get; set; } = true;

    public bool ShowConsoleTab { get; set; } = true;

    public string ConsoleEmulatorName { get; set; } = "ConEmu";

    public bool UseConsoleEmulatorForCommands { get; set; } = true;

    public string ConsoleTheme { get; set; } = "Default";

    public string ConsoleShellName { get; set; } = "bash";

    public DiffListSortType DiffListSorting { get; set; } = DiffListSortType.FilePath;

    public bool FileStatusMergeSingleItemWithFolder { get; set; }

    public bool FileStatusShowGroupNodesInFlatList { get; set; }

    public bool ShowFindInCommitFilesGitGrep { get; set; }

    public int FindInFilesGitGrepTypeIndex { get; set; } = 1;

    public bool GitGrepIgnoreCase { get; set; }

    public bool GitGrepMatchWholeWord { get; set; }

    public string GitGrepUserArguments { get; set; } = "";

    public bool CloseCommitDialogAfterLastCommit { get; set; } = true;

    public bool RefreshCommitDialogOnFocus { get; set; }

    public bool CommitDialogSelectStagedOnEnterMessage { get; set; } = true;

    public bool CommitDialogSelectionFilter { get; set; }

    private readonly Dictionary<Confirmation, bool> _asks = [];

    // Upstream's defaults: every question is asked except the left panel checkout.
    public bool Asks(Confirmation confirmation)
        => _asks.GetValueOrDefault(confirmation, confirmation != Confirmation.BranchCheckout);

    public void SetAsks(Confirmation confirmation, bool ask) => _asks[confirmation] = ask;

    /// <summary>
    ///  Puts every confirmation back to upstream's default.
    /// </summary>
    public void ResetConfirmations()
    {
        _asks.Clear();
        AutoPopStashAfterCheckoutBranch = null;
        AutoPopStashAfterPull = null;
        DontConfirmUpdateSubmodulesOnCheckout = null;
    }

    public LocalChangesAction CheckoutBranchAction { get; set; }

    public string? SerializedHotkeys { get; set; }

    public ThemeId Theme { get; set; } = ThemeId.DefaultLight;

    public IReadOnlyList<string> ThemeVariations { get; set; } = [];

    public int RecentRepositoriesHistorySize { get; set; } = 30;

    public RecentRepositoryMenuSettings RecentRepositoryMenu { get; set; } = new();

    public string GitCommand { get; set; } = "";

    public string LinuxToolsDir { get; set; } = "";

    public string CustomHomeDir { get; set; } = "";

    public bool UserProfileHomeDir { get; set; }

    public string SshPath { get; set; } = "";

    public string Plink { get; set; } = "";

    public string Puttygen { get; set; } = "";

    public string Pageant { get; set; } = "";

    public bool AutoStartPageant { get; set; } = true;

    public RevisionSortOrder RevisionSortOrder { get; set; }

    public GitRefsSortBy RefsSortBy { get; set; }

    public GitRefsSortOrder RefsSortOrder { get; set; } = GitRefsSortOrder.Descending;

    public string PrioritizedBranchNames { get; set; } = DefaultPrioritizedBranchNames;

    public string PrioritizedRemoteNames { get; set; } = DefaultPrioritizedRemoteNames;

    private readonly Dictionary<AppFont, FontSetting> _fonts = [];

    public FontSetting? GetFont(AppFont font) => _fonts.GetValueOrDefault(font);

    public void SetFont(AppFont font, FontSetting? value)
    {
        if (value is null)
        {
            _fonts.Remove(font);
        }
        else
        {
            _fonts[font] = value;
        }
    }

    /// <summary>
    ///  Removes every stored font, so the defaults apply.
    /// </summary>
    public void ResetFonts() => _fonts.Clear();

    /// <summary>
    ///  Upstream's default <c>PrioritizedBranchNames</c>.
    /// </summary>
    public const string DefaultPrioritizedBranchNames = "main[^/]*|master[^/]*|release/.*";

    /// <summary>
    ///  Upstream's default <c>PrioritizedRemoteNames</c>.
    /// </summary>
    public const string DefaultPrioritizedRemoteNames = "origin|upstream";

    public int SaveCount { get; private set; }

    public void Save() => SaveCount++;
}

/// <summary>
///  Upstream's View > Columns choices of the revision grid.
/// </summary>
public sealed record GridColumns(bool Graph = true, bool AuthorName = true, bool Date = true, bool ObjectId = true);

/// <summary>
///  Upstream's commit info menu choices: which branches and tags containing the commit are listed, the messages of its
///  annotated tags, and the most recent tag it derives from.
/// </summary>
public sealed record CommitInfoOptions(
    bool BranchesLocal = true,
    bool BranchesRemote = false,
    bool BranchesRemoteIfNoLocal = false,
    bool Tags = true,
    bool AnnotatedTagsMessages = true,
    bool DerivesFromTag = true)
{
    /// <summary>
    ///  Upstream's <c>CommitInfoShowContainedInBranches</c>: whether any branches are listed.
    /// </summary>
    public bool Branches => BranchesLocal || BranchesRemote || BranchesRemoteIfNoLocal;
}
