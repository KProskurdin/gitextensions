using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitCommands.Git;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Core.Scripts;
using GitExtensions.Xplat.Core.Settings;
using GitUI.ScriptsEngine;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  The answers to upstream's question when a commit has nothing staged.
/// </summary>
public enum NothingStagedChoice
{
    Cancel,
    StageAllAndCommit,
    MakeEmptyCommit,
}

/// <summary>
///  The answers to upstream's question before a commit while no branch is checked out.
/// </summary>
public enum NotOnBranchChoice
{
    Cancel,
    CheckoutBranch,
    CreateBranch,
    Continue,
}

/// <summary>
///  What <see cref="CommitViewModel"/> asks of its window and the app besides <see cref="IDialogHost"/>: the questions and
///  windows upstream's FormCommit opens, the scripts and the push.
/// </summary>
public sealed record CommitViewModelServices
{
    /// <summary>
    ///  Upstream's <c>MessageBoxes.ConfirmSuppressible</c>: the confirmation, its question and the caption; true at once when
    ///  the question is turned off.
    /// </summary>
    public required Func<Confirmation, string, string, Task<bool>> ConfirmSuppressible { get; init; }

    /// <summary>
    ///  A question of the commit message checks (Yes, No): the question and the caption.
    /// </summary>
    public required Func<string, string, Task<bool>> AskValidation { get; init; }

    /// <summary>
    ///  Upstream's <c>ConfirmAndStageAllUnstaged</c> question when nothing is staged: whether the unstaged list is
    ///  filtered, and whether it has files to stage.
    /// </summary>
    public required Func<bool, bool, Task<NothingStagedChoice>> AskNothingStaged { get; init; }

    /// <summary>
    ///  Upstream's question before a commit while no branch is checked out.
    /// </summary>
    public required Func<Task<NotOnBranchChoice>> AskNotOnBranch { get; init; }

    /// <summary>
    ///  Upstream's <c>StartCheckoutBranch</c> on the branches that contain the commit being fixed up, squashed or amended,
    ///  or on every branch when null; true once one is checked out.
    /// </summary>
    public required Func<string?, Task<bool>> CheckoutBranch { get; init; }

    /// <summary>
    ///  Runs the "before commit" or "after commit" scripts; false when one stopped the commit.
    /// </summary>
    public required Func<ScriptEvent, Task<bool>> RunScripts { get; init; }

    /// <summary>
    ///  Upstream's <c>StartPushDialog</c> with <c>pushOnShow</c>: pushes as the push dialog would, with force-with-lease or
    ///  not, and shows the dialog when that failed; true once pushed.
    /// </summary>
    public required Func<bool, Task<bool>> Push { get; init; }

    /// <summary>
    ///  Upstream's reset changes dialog: whether the files are existing ones and new ones; the choice.
    /// </summary>
    public required Func<bool, bool, Task<ResetChangesAction>> AskResetChanges { get; init; }

    /// <summary>
    ///  The create branch dialog at the commit given, or at HEAD when null; true once the branch is created.
    /// </summary>
    public required Func<string?, Task<bool>> CreateBranch { get; init; }

    /// <summary>
    ///  Shows an error with its caption (upstream's commit template errors).
    /// </summary>
    public required Action<string, string?> ShowError { get; init; }

    /// <summary>
    ///  Reads the module's dependent facts: whether the repository is a submodule and whether git can stash staged changes.
    /// </summary>
    public Func<Task<(bool InSubmodule, bool SupportsStashStaged)>>? ReadModule { get; init; }

    /// <summary>
    ///  Upstream's <c>DoCommit</c>: stages the submodule's new commit in its superproject.
    /// </summary>
    public Func<Task>? StageInSuperproject { get; init; }

    /// <summary>
    ///  Resolves a revision to a commit (for "Reset soft"); null when it names none.
    /// </summary>
    public Func<string, Task<string?>>? ResolveCommit { get; init; }

    /// <summary>
    ///  Upstream's <c>commitAuthorStatus</c> link: the Git config settings page, where user.name and user.email are set.
    /// </summary>
    public Func<Task>? ShowGitConfigSettings { get; init; }

    /// <summary>
    ///  Upstream's <c>remoteNameLabel</c> link: the remotes window on the pull behavior of the local branch given, or of
    ///  none.
    /// </summary>
    public Func<string?, Task>? ShowRemotes { get; init; }

    /// <summary>
    ///  Upstream's SolveMergeconflicts button: the conflicts window, without its offer to commit.
    /// </summary>
    public Func<Task>? ShowConflicts { get; init; }

    /// <summary>
    ///  Upstream's ignored files' editors: <c>.gitignore</c>, or the repository's own exclude file when true; true once
    ///  saved.
    /// </summary>
    public Func<bool, Task<bool>>? EditIgnoredFiles { get; init; }

    /// <summary>
    ///  The commit templates' settings window.
    /// </summary>
    public Func<Task>? EditTemplates { get; init; }

    /// <summary>
    ///  Opens a web page in the browser (the Conventional Commits documentation).
    /// </summary>
    public Func<Uri, Task>? OpenUrl { get; init; }

    /// <summary>
    ///  Reads the working directory's changes with the ignored, the assumed-unchanged and the skip-worktree files as asked
    ///  (in this order); null lists the repository's changes only.
    /// </summary>
    public Func<bool, bool, bool, Task<IReadOnlyList<FileChange>>>? ReadWorkTreeChanges { get; init; }

    /// <summary>
    ///  A git config value of the repository as git resolves it; null reads none.
    /// </summary>
    public Func<string, Task<string>>? ReadGitSetting { get; init; }

    /// <summary>
    ///  Reads the repository's spelling dictionary; null leaves spelling off.
    /// </summary>
    public Func<Task<string>>? LoadDictionary { get; init; }

    /// <summary>
    ///  Keeps the dictionary chosen in the message box's menu for the repository.
    /// </summary>
    public Func<string, Task>? SaveDictionary { get; init; }
}

/// <summary>
///  The view model of upstream's <c>FormCommit</c>: the message (the prepared one, the draft, the template, amend's), the
///  commit kind, the options, the buttons' states, committing and pushing, resetting and the status bar's texts, what the
///  file lists list and their commands (<c>CommitViewModel.FileLists.cs</c>), and the menus filled as they open
///  (<c>CommitViewModel.Menus.cs</c>). It works on the main window's repository state and operations, so a change made
///  here refreshes both windows. The lists' trees and filters, the diff, auto-completion and the spelling check are the
///  window's.
/// </summary>
public sealed partial class CommitViewModel : DialogViewModel
{
    // Upstream FormCommit and GitUI TranslatedStrings texts.
    public const string CommitMessageDisabledText = "Commit Message is requested during commit";
    public const string EnterMessageText = "Enter commit message";
    public const string MessageMissingText = "Please enter commit message";
    public const string MessageMissingCaption = "Commit message";
    public const string MergeConflictsText =
        "There are unresolved merge conflicts, solve merge conflicts before committing.";
    public const string MergeConflictsCaption = "Merge conflicts";
    public const string EmptyMergeCommitQuestion =
        "There are no files staged for this commit.\nAre you sure you want to commit?";
    public const string NoStagedChangesCaption = "There are no staged changes";
    public const string NothingStagedCaption = "Confirm commit";
    public const string NothingStagedHeading =
        "There aren't any changes in the staging area.\nHow do you want to proceed?";
    public const string StageAllAndCommitText = "Stage and commit all unstaged files";
    public const string StageFilteredAndCommitText = "Stage and commit the unstaged files that match your filter";
    public const string MakeEmptyCommitText = "Make an empty commit";
    public const string CommitText = "_Commit";
    public const string CommitAndPushText = "Commit & _push";
    public const string CommitAndForcePushText = "Commit & force _push";
    public const string PushText = "_Push";
    public const string AmendCommitCaption = "Amend commit";
    public const string AmendResetSoftQuestion =
        "You are about to rewrite history by Soft Reset to the previous commit.\nOnly use Amend / Reset if the commit has not been published yet!\n\nDo you want to continue?";

    public const string RebaseState = "A rebase is in progress: commit continues it only after the conflicts are staged.";
    public const string MergeState = "A merge is in progress: committing completes the merge.";
    public const string WorkingText = "Working...";

    // Upstream's GPG choices, by their index in the box.
    public const int GpgDefault = 0;
    public const int GpgNoSign = 1;
    public const int GpgSpecificKey = 3;

    private const string ResetSoftRevision = "HEAD~1";

    // Whether the commit being made leaves unstaged changes.
    private bool _unstagedLeft;

    /// <summary>
    ///  Upstream's <c>TranslatedStrings.ButtonCreateBranch</c>.
    /// </summary>
    public const string CreateBranchText = "Create branch";

    // Upstream refreshes on activation; here at most every 2 seconds, as the browse window does.
    private static readonly TimeSpan _activationRefreshInterval = TimeSpan.FromSeconds(2);

    private readonly string _repositoryPath;
    private readonly RepositoryViewModel _repository;
    private readonly RepositoryOperationsViewModel _actions;
    private readonly IRepositoryService _repositoryService;
    private readonly IAppPreferences _preferences;
    private readonly Func<Task> _refresh;
    private readonly ICommitMessageStore _messages;
    private readonly CommitViewModelServices _services;
    private string _messageBeforeAmend = "";

    // Upstream's _commitTemplate: git's commit.template the message started from; empty when it did not.
    private string _commitTemplate = "";

    // True while the remembered Amend state is put back; the draft is then the amend message already.
    private bool _restoringAmend;

    // True while Amend is turned off after a commit or a failed read, which puts back no message.
    private bool _clearingAmend;
    private DateTime _lastActivationRefresh;

    // Upstream's _editedCommit: the commit a fixup, squash or amend commit is for.
    private string? _editedCommit;

    public CommitViewModel(IDialogHost host, string repositoryPath, RepositoryViewModel repository,
        RepositoryOperationsViewModel actions, IRepositoryService repositoryService, IAppPreferences preferences,
        Func<Task> refresh, ICommitMessageStore messages, CommitViewModelServices services)
        : base(host)
    {
        _repositoryPath = repositoryPath;
        _repository = repository;
        _actions = actions;
        _repositoryService = repositoryService;
        _preferences = preferences;
        _refresh = refresh;
        _messages = messages;
        _services = services;

        // Upstream's UseFormCommitMessage, read once per window as upstream does: off, git asks for the message in its
        // editor.
        UseFormCommitMessage = preferences.UseFormCommitMessage;
        MessagePlaceholder = host.Translate(UseFormCommitMessage ? EnterMessageText : CommitMessageDisabledText);
        ShowCommitAndPush = preferences.ShowCommitAndPush;
        ShowResetAll = preferences.ShowResetAllChanges;
        ShowResetUnstaged = preferences.ShowResetWorkTreeChanges;
        Title = repository.CurrentBranch.Length == 0 ? CommitStatusBar.TitleWithoutBranch
            : CommitStatusBar.Title(repository.CurrentBranch, repositoryPath);
        Grouping = new FileListGroupingViewModel(preferences);
        SelectionFilter = new SelectionFilterViewModel(preferences.CommitDialogSelectionFilter, () => _unstagedListed,
            host.Translate);
        _repository.PropertyChanged += OnRepositoryChanged;
        _actions.PropertyChanged += OnActionsChanged;
        ShowRepositoryState();
        StatusText = _actions.StatusMessage;
    }

    /// <summary>
    ///  Raised on git's thread as files are staged or unstaged: the number done since the last report. The window adds it
    ///  to <see cref="StageProgressValue"/> on its own thread.
    /// </summary>
    public event EventHandler<int>? ProgressReported;

    /// <summary>
    ///  Raised before files are staged (false) or unstaged (true), so that the window keeps the list's next file, as
    ///  upstream's <c>StoreNextItemToSelect</c>.
    /// </summary>
    public event EventHandler<bool>? FilesMoving;

    /// <summary>
    ///  Raised after the files were staged or unstaged: whether git moved them. The lists show the result when the
    ///  repository has been read again.
    /// </summary>
    public event EventHandler<bool>? FilesMoved;

    /// <summary>
    ///  Upstream's <c>Message.Focus()</c> after "Modify the commit message" and a soft reset: the window focuses the message.
    /// </summary>
    public event EventHandler? MessageFocusRequested;

    /// <summary>
    ///  Upstream FormCommit's <c>CommitCreated</c>: a commit has been made, before the after commit scripts run.
    /// </summary>
    public event EventHandler? CommitCreated;

    public bool UseFormCommitMessage { get; }

    public string MessagePlaceholder { get; }

    public bool ShowCommitAndPush { get; }

    public bool ShowResetAll { get; }

    public bool ShowResetUnstaged { get; }

    [ObservableProperty]
    public partial string Title { get; private set; }

    /// <summary>
    ///  The commit message; the window's text box binds it.
    /// </summary>
    [ObservableProperty]
    public partial string Message { get; set; } = "";

    /// <summary>
    ///  Upstream's <c>CommitKind</c>: a fixup, squash or amend commit started from the grid, until it is made.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChangeMessage), nameof(IsModifyMessageVisible))]
    public partial CommitKind Kind { get; private set; }

    /// <summary>
    ///  Upstream's CommitKind setter: a fixup or squash message is read only.
    /// </summary>
    public bool CanChangeMessage => UseFormCommitMessage && CommitKinds.MessageCanBeChanged(Kind);

    /// <summary>
    ///  The button that makes a fixup or squash commit a normal one.
    /// </summary>
    public bool IsModifyMessageVisible => UseFormCommitMessage && !CommitKinds.MessageCanBeChanged(Kind);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommitAndPushContent), nameof(IsPushForced))]
    public partial bool Amend { get; set; }

    /// <summary>
    ///  False between "Reset soft" and the next commit, as upstream's Amend box: that commit already replaces the last one.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommitAndPushContent), nameof(IsPushForced))]
    public partial bool IsAmendEnabled { get; private set; } = true;

    /// <summary>
    ///  Upstream's PushForced: the commit replaces the pushed one, so "Commit and push" pushes with force-with-lease when
    ///  CommitAndPushForcedWhenAmend is on. The button has a warning color then.
    /// </summary>
    public bool IsPushForced => (Amend || !IsAmendEnabled) && _preferences.CommitAndPushForcedWhenAmend;

    /// <summary>
    ///  Upstream gives "Reset soft" the warning color when it does not ask first.
    /// </summary>
    public bool IsResetSoftUnconfirmed => !_preferences.Asks(Confirmation.Amend);

    [ObservableProperty]
    public partial bool ResetAuthor { get; set; }

    /// <summary>
    ///  Upstream's Amend_CheckedChanged: "Reset soft" works only while amending and when HEAD has a parent.
    /// </summary>
    [ObservableProperty]
    public partial bool CanResetSoft { get; private set; } = true;

    /// <summary>
    ///  The author the commit is made with; empty for git's.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAuthorSet))]
    public partial string Author { get; set; } = "";

    /// <summary>
    ///  Upstream's author label: set while an author is typed; clicking it clears the author.
    /// </summary>
    public bool IsAuthorSet => !string.IsNullOrEmpty(Author);

    [ObservableProperty]
    public partial bool SignOff { get; set; }

    [ObservableProperty]
    public partial bool NoVerify { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGpgKeyVisible), nameof(CommitIcon))]
    public partial int GpgSignIndex { get; set; }

    [ObservableProperty]
    public partial string GpgKey { get; set; } = "";

    public bool IsGpgKeyVisible => GpgSignIndex == GpgSpecificKey;

    /// <summary>
    ///  Upstream's gpgSignCommitChanged: the commit button shows a key while the commit is signed.
    /// </summary>
    public string CommitIcon => GpgSignIndex > GpgDefault ? "Key" : "RepoStateClean";

    /// <summary>
    ///  Upstream's UpdateButtonStates: the push button pushes with force after an amend (CommitAndPushForcedWhenAmend), and
    ///  only pushes when there is nothing to commit.
    /// </summary>
    public string CommitAndPushContent
        => IsPushForced ? CommitAndForcePushText
            : _repository.Changes.Count > 0 || Amend ? CommitAndPushText
            : PushText;

    [ObservableProperty]
    public partial bool IsStageInSuperprojectVisible { get; private set; }

    [ObservableProperty]
    public partial bool IsStashStagedVisible { get; private set; }

    public bool StageInSuperproject
    {
        get => _preferences.StageInSuperprojectAfterCommit;
        set => SavePreference(() => _preferences.StageInSuperprojectAfterCommit = value);
    }

    public bool CloseAfterEachCommit
    {
        get => _preferences.CloseCommitDialogAfterCommit;
        set => SavePreference(() => _preferences.CloseCommitDialogAfterCommit = value);
    }

    public bool CloseAfterAllCommitted
    {
        get => _preferences.CloseCommitDialogAfterLastCommit;
        set => SavePreference(() => _preferences.CloseCommitDialogAfterLastCommit = value);
    }

    public bool RefreshOnFocus
    {
        get => _preferences.RefreshCommitDialogOnFocus;
        set => SavePreference(() => _preferences.RefreshCommitDialogOnFocus = value);
    }

    public bool SelectStagedOnEnterMessage
    {
        get => _preferences.CommitDialogSelectStagedOnEnterMessage;
        set => SavePreference(() => _preferences.CommitDialogSelectStagedOnEnterMessage = value);
    }

    /// <summary>
    ///  The unstaged files selected in the window's list.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<FileChange> SelectedUnstaged { get; set; } = [];

    /// <summary>
    ///  The staged files selected in the window's list.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<FileChange> SelectedStaged { get; set; } = [];

    [ObservableProperty]
    public partial bool IsIdle { get; private set; }

    [ObservableProperty]
    public partial bool CanStage { get; private set; }

    [ObservableProperty]
    public partial bool CanStageAll { get; private set; }

    [ObservableProperty]
    public partial bool CanUnstage { get; private set; }

    [ObservableProperty]
    public partial bool CanUnstageAll { get; private set; }

    [ObservableProperty]
    public partial bool HasConflicts { get; private set; }

    [ObservableProperty]
    public partial bool HasChanges { get; private set; }

    /// <summary>
    ///  Upstream's <c>Unstaged.AllItems.Any()</c>, which "Reset unstaged changes" needs.
    /// </summary>
    [ObservableProperty]
    public partial bool HasUnstagedChanges { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStateVisible))]
    public partial string StateText { get; private set; } = "";

    public bool IsStateVisible => StateText.Length > 0;

    [ObservableProperty]
    public partial string? StatusText { get; private set; }

    [ObservableProperty]
    public partial string BranchText { get; private set; } = "";

    [ObservableProperty]
    public partial string PushToText { get; private set; } = "";

    [ObservableProperty]
    public partial string CommitterText { get; private set; } = "";

    [ObservableProperty]
    public partial string StagedCountText { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsStageProgressVisible { get; private set; }

    [ObservableProperty]
    public partial double StageProgressMaximum { get; private set; }

    [ObservableProperty]
    public partial double StageProgressValue { get; set; }

    /// <summary>
    ///  Whether the window keeps the typed message as the draft when it closes (not for a fixup or squash message).
    /// </summary>
    public bool KeepsDraft => CommitKinds.KeepsDraft(Kind);

    private bool PushOnly => !Amend && _repository.Changes.Count == 0;

    /// <summary>
    ///  Like upstream, the window starts from the prepared message: git's merge message while a merge is stopped, otherwise
    ///  the draft left last time (in this app or the WinForms one), otherwise git's commit.template. A message typed before
    ///  the read finished is kept. The changed files are read again, as the browse window's can be older. The window calls it
    ///  when it opens.
    /// </summary>
    public Task LoadAsync() => GuardAsync(async () =>
    {
        Run(() => _repository.RefreshChangesAsync(_repositoryPath));
        _ = ReadModuleAsync();
        Run(ReadShowUntrackedAsync);
        Run(LoadDictionaryAsync);
        string message = await _messages.LoadAsync(_repositoryPath);
        if (UseFormCommitMessage && string.IsNullOrEmpty(Message))
        {
            if (message.Length > 0)
            {
                Message = message.TrimEnd();
            }
            else
            {
                await LoadCommitTemplateAsync();
            }
        }

        // As upstream: Amend comes back checked, not while a merge is stopped, and the draft stays as it was left.
        if (Kind == CommitKind.Normal && _preferences.RememberAmendCommitState && !_repository.IsMerging &&
            await _messages.LoadAmendAsync(_repositoryPath))
        {
            _restoringAmend = true;
            Amend = true;
            _restoringAmend = false;
        }
    });

    /// <summary>
    ///  Upstream's <c>StartFixupCommitDialog</c>, <c>StartSquashCommitDialog</c> and <c>StartAmendCommitDialog</c>: the
    ///  window makes a <paramref name="kind"/> commit for <paramref name="editedCommit"/>, whose <paramref name="subject"/>
    ///  and <paramref name="fullMessage"/> are given, starting from upstream's message for it instead of the draft.
    /// </summary>
    public void StartSpecialCommit(CommitKind kind, string editedCommit, string subject, string fullMessage)
    {
        Kind = kind;
        _editedCommit = editedCommit;
        if (UseFormCommitMessage && CommitKinds.Message(kind, subject, fullMessage) is { Length: > 0 } message)
        {
            Message = message;
        }
    }

    /// <summary>
    ///  On close, as upstream's FormCommit: the draft and whether Amend was checked.
    /// </summary>
    public async Task SaveDraftAsync()
    {
        string message = Message;
        bool amend = Amend;
        await _messages.SaveAsync(_repositoryPath, message);
        await _messages.SaveAmendAsync(_repositoryPath, _preferences.RememberAmendCommitState && amend);
    }

    /// <summary>
    ///  Stops following the repository once the window is closed.
    /// </summary>
    public void Detach()
    {
        _repository.PropertyChanged -= OnRepositoryChanged;
        _actions.PropertyChanged -= OnActionsChanged;
    }

    /// <summary>
    ///  Reads the options again when their menu opens, since the settings may have changed them.
    /// </summary>
    public void RefreshOptions()
    {
        foreach (string name in new[]
                 {
                     nameof(CloseAfterEachCommit), nameof(CloseAfterAllCommitted), nameof(RefreshOnFocus),
                     nameof(SelectStagedOnEnterMessage), nameof(StageInSuperproject),
                 })
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>
    ///  Upstream's refreshDialogOnFormFocus (RefreshArtificialCommitOnApplicationActivated).
    /// </summary>
    public void RefreshOnActivation()
    {
        if (!_preferences.RefreshCommitDialogOnFocus || !IsIdle
            || DateTime.UtcNow - _lastActivationRefresh < _activationRefreshInterval)
        {
            return;
        }

        _lastActivationRefresh = DateTime.UtcNow;
        Run(_refresh);
    }

    /// <summary>
    ///  Upstream's StageAllAccordingToFilter and UnstageAllFiles: <paramref name="shown"/> are the files a filtered list
    ///  shows, or null for all.
    /// </summary>
    public Task StageAllAsync(bool staged, IEnumerable<FileChange>? shown)
        => StageChangesAsync(staged, shown ?? _repository.Changes.Where(change => change.Staged == staged));

    /// <summary>
    ///  Upstream's commitTemplatesToolStripMenuItem: a template replaces the message.
    /// </summary>
    public void ApplyTemplate(CommitTemplate template) => Message = CommitTemplates.Apply(template, _repository.CurrentBranch);

    /// <summary>
    ///  Upstream's CommitMessageToolStripMenuItemDropDownOpening: the previous messages, read each time the menu opens.
    /// </summary>
    public async Task<IReadOnlyList<string>> PreviousMessagesAsync()
    {
        int maxCount = _preferences.CommitDialogNumberOfPreviousMessages;
        return PreviousCommitMessages.Merge(
            await PreviousCommitMessages.ReadAsync(_repositoryPath, maxCount, _preferences.CommitDialogShowOnlyMyMessages),
            _preferences.LastCommitMessage, maxCount);
    }

    /// <summary>
    ///  Upstream's generateListOfChangesInSubmodulesChangesToolStripMenuItem_Click, for the staged changes; null when there
    ///  are none.
    /// </summary>
    public async Task<string?> SubmoduleChangesAsync()
    {
        List<string> staged = [.. _repository.Changes.Where(change => change.Staged).Select(change => change.Path)];
        string message = await PreviousCommitMessages.SubmoduleChangesAsync(_repositoryPath, staged);
        return message.Length > 0 ? message : null;
    }

    /// <summary>
    ///  Upstream's UpdateBranchNameDisplayAsync, which also sets the title.
    /// </summary>
    public Task ShowBranchAsync() => GuardAsync(async () =>
    {
        CommitBranchStatus status = await CommitStatusBar.BranchAsync(_repositoryPath);
        BranchText = status.BranchText;
        PushToText = status.PushTo ?? "";

        // Upstream keeps the form's own title when HEAD is on no branch, or on one without a commit yet.
        Title = status.PushTo is null ? CommitStatusBar.TitleWithoutBranch : CommitStatusBar.Title(status.Branch, _repositoryPath);
    });

    /// <summary>
    ///  Upstream reads the committer when the window opens and is activated, and when the author box is left.
    /// </summary>
    public Task ShowCommitterAsync()
        => GuardAsync(async () => CommitterText = await CommitStatusBar.CommitterAsync(_repositoryPath, Author));

    // Upstream's commitAuthorStatus_Click: the settings, then the committer read again.
    [RelayCommand]
    private async Task OpenCommitterSettingsAsync()
    {
        if (_services.ShowGitConfigSettings is { } show)
        {
            await GuardAsync(show);
            await ShowCommitterAsync();
        }
    }

    // Upstream's remoteNameLabel_Click: the remotes window on the branch's pull behavior, then the branch read again.
    [RelayCommand]
    private async Task OpenRemotesAsync()
    {
        if (_services.ShowRemotes is not { } show)
        {
            return;
        }

        await GuardAsync(async () =>
        {
            CommitBranchStatus status = await CommitStatusBar.BranchAsync(_repositoryPath);
            await show(status.Branch.Length > 0 ? status.Branch : null);
        });
        await ShowBranchAsync();
    }

    partial void OnSelectedUnstagedChanged(IReadOnlyList<FileChange> value) => ShowRepositoryState();

    partial void OnSelectedStagedChanged(IReadOnlyList<FileChange> value) => ShowRepositoryState();

    partial void OnAmendChanged(bool value)
    {
        Run(ToggleAmendAsync);
        Run(ShowResetSoftAsync);
    }

    [RelayCommand]
    private Task CommitAsync() => GuardAsync(async () =>
    {
        if (await CommitChangesAsync())
        {
            await StageInSuperprojectAsync();
            CloseAfterCommit();
        }
    });

    // Pushes the current branch only when the commit succeeded, as the push dialog would. As upstream, with nothing
    // to commit the button is "Push" and only pushes.
    [RelayCommand]
    private Task CommitAndPushAsync() => GuardAsync(async () =>
    {
        bool pushOnly = PushOnly;

        // Read before the commit, which clears Amend.
        bool forced = IsPushForced;

        // Without a branch the push says so itself, as upstream's.
        if (!pushOnly && !await CommitChangesAsync())
        {
            return;
        }

        bool pushed = await _services.Push(forced);
        if (pushOnly)
        {
            if (pushed && _preferences.CloseCommitDialogAfterCommit)
            {
                Host.Close(null);
            }

            return;
        }

        // As upstream: the superproject gets the new commit only once it is pushed, but the commit is done either way.
        if (pushed)
        {
            await StageInSuperprojectAsync();
        }

        CloseAfterCommit();
    });

    [RelayCommand]
    private Task StageAsync() => StageChangesAsync(staged: false, SelectedUnstaged);

    [RelayCommand]
    private Task UnstageAsync() => StageChangesAsync(staged: true, SelectedStaged);

    // Upstream's ResetChanges (GitUICommands.StartResetChangesDialog): the question is about the unstaged files in both
    // cases, as upstream passes them for "Reset all changes" too.
    [RelayCommand]
    private Task ResetChangesAsync(bool onlyWorkTree) => GuardAsync(async () =>
    {
        List<FileChange> unstaged = [.. _repository.Changes.Where(change => !change.Staged)];
        ResetChangesAction action = await _services.AskResetChanges(unstaged.Any(change => !IsNew(change)),
            unstaged.Any(IsNew));
        if (action != ResetChangesAction.Cancel)
        {
            await _actions.ResetAllChangesAsync(_repositoryPath, clean: action == ResetChangesAction.ResetAndDelete,
                onlyWorkTree);
        }

        return;

        static bool IsNew(FileChange change) => change.Kind is ChangeKind.Untracked or ChangeKind.Added;
    });

    // Upstream's ResetSoftClick: after the amend question, a soft reset to the previous commit; Amend is then unchecked and
    // disabled.
    [RelayCommand]
    private Task ResetSoftAsync() => GuardAsync(async () =>
    {
        if (!await _services.ConfirmSuppressible(Confirmation.Amend, Host.Translate(AmendResetSoftQuestion),
                Host.Translate(AmendCommitCaption)))
        {
            return;
        }

        if (await ResolveCommitAsync(ResetSoftRevision) is { } previous
            && await _actions.ResetAsync(_repositoryPath, previous, ResetMode.Soft))
        {
            IsAmendEnabled = false;
            Amend = false;
            MessageFocusRequested?.Invoke(this, EventArgs.Empty);
        }
    });

    [RelayCommand]
    private Task StashStagedAsync() => GuardAsync(() => _actions.StashStagedAsync(_repositoryPath));

    // Upstream's createBranchToolStripButton_Click: the create branch dialog at HEAD.
    [RelayCommand]
    private Task CreateBranchAsync() => GuardAsync(() => _services.CreateBranch(null));

    // Upstream's modifyCommitMessageButton: the fixup or squash commit becomes a normal one, and the message is next.
    [RelayCommand]
    private void ModifyMessage()
    {
        Kind = CommitKind.Normal;
        MessageFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ClearAuthor() => Author = "";

    // Upstream's constructor: the check box only in a submodule, and no "Stash staged" for a git without stash --staged.
    private async Task ReadModuleAsync()
    {
        if (_services.ReadModule is { } read)
        {
            (IsStageInSuperprojectVisible, IsStashStagedVisible) = await read();
        }
    }

    // Upstream's AssignCommitMessageFromTemplate, with its error messages.
    private async Task LoadCommitTemplateAsync()
    {
        CommitTemplateResult result = await GitCommitTemplate.LoadAsync(_repositoryPath);
        if (result.Error is { } error)
        {
            _services.ShowError(error, result.ErrorCaption);
        }

        if (result.Template is { Length: > 0 } template && string.IsNullOrEmpty(Message))
        {
            Message = template;
            _commitTemplate = template;
        }
    }

    // Upstream's Amend_CheckedChanged: "Reset soft" works only while amending and when HEAD has a parent.
    private async Task ShowResetSoftAsync()
    {
        if (!Amend)
        {
            ResetAuthor = false;
            return;
        }

        CanResetSoft = await ResolveCommitAsync(ResetSoftRevision) is not null;
    }

    // Amend starts from the HEAD message; unchecking puts back what was typed before.
    private async Task ToggleAmendAsync()
    {
        if (_clearingAmend)
        {
            return;
        }

        if (_restoringAmend)
        {
            _messageBeforeAmend = Message;
            return;
        }

        if (!Amend)
        {
            Message = _messageBeforeAmend;
            return;
        }

        _messageBeforeAmend = Message;
        try
        {
            Message = await _repositoryService.GetHeadMessageAsync(_repositoryPath);
        }
        catch (Exception ex)
        {
            ClearAmend();
            Host.ShowError(ex);
        }
    }

    private void ClearAmend()
    {
        _clearingAmend = true;
        Amend = false;
        _clearingAmend = false;
    }

    // As upstream's FormCommit: the "before commit" scripts can stop the commit; the "after commit" ones run once it is
    // done.
    private async Task<bool> CommitChangesAsync()
    {
        // Upstream's FormCommit questions: amend rewrites history, and a commit with no branch checked out (and no rebase
        // under way) can be lost.
        _unstagedLeft = _repository.Changes.Any(change => !change.Staged);
        bool allowEmpty = !_repository.Changes.Any(change => change.Staged);
        if (Amend)
        {
            if (!await _services.ConfirmSuppressible(Confirmation.Amend, Confirmations.AmendQuestion,
                    Host.Translate(AmendCommitCaption)))
            {
                return false;
            }
        }
        else if (allowEmpty)
        {
            // Upstream's ConfirmOrStageCommit: a merge may be committed without changes, after a question; otherwise the
            // user stages all files, makes an empty commit or cancels.
            NothingStagedChoice choice = _repository.IsMerging
                ? await Host.ConfirmAsync(Host.Translate(EmptyMergeCommitQuestion), Host.Translate(NoStagedChangesCaption))
                    ? NothingStagedChoice.MakeEmptyCommit
                    : NothingStagedChoice.Cancel
                : await _services.AskNothingStaged(_unstagedShown is not null, UnstagedToStage().Count > 0);
            if (choice == NothingStagedChoice.Cancel
                || (choice == NothingStagedChoice.StageAllAndCommit && !await StageAllForCommitAsync()))
            {
                return false;
            }

            allowEmpty = choice == NothingStagedChoice.MakeEmptyCommit;
        }

        if (_repository.Changes.Any(change => change.Kind == ChangeKind.Conflict))
        {
            await Host.ShowMessageAsync(Host.Translate(MergeConflictsText), Host.Translate(MergeConflictsCaption));
            return false;
        }

        if (UseFormCommitMessage && (Message.Length == 0 || Message == _commitTemplate))
        {
            await Host.ShowMessageAsync(Host.Translate(MessageMissingText), Host.Translate(MessageMissingCaption),
                MessageBoxIcon.Information);
            return false;
        }

        // Upstream's IsCommitMessageValid: each failed check of the commit message settings asks whether to go on.
        foreach (string question in UseFormCommitMessage
                     ? CommitMessageValidation.Questions(Message, _preferences.CommitValidation)
                     : [])
        {
            if (!await _services.AskValidation(question, CommitMessageValidation.Caption))
            {
                return false;
            }
        }

        bool detached = _repository.CurrentBranch.Length == 0 && !_repository.IsRebasing;
        if (detached && _preferences.Asks(Confirmation.CommitWithoutBranch)
            && !await GetOnBranchAsync())
        {
            return false;
        }

        if (!await _services.RunScripts(ScriptEvent.BeforeCommit))
        {
            return false;
        }

        CommitExtras extras = new(
            NoVerify: NoVerify,
            GpgSign: GpgSignIndex switch
            {
                GpgDefault => null,
                GpgNoSign => false,
                _ => true,
            },
            GpgKeyId: GpgSignIndex == GpgSpecificKey ? GpgKey : "",
            ResetAuthor: Amend && ResetAuthor,
            AllowEmpty: allowEmpty);
        bool committed;
        if (UseFormCommitMessage)
        {
            // As upstream: the typed message is kept in the settings, so the "Commit message" menu of any repository
            // offers it.
            _preferences.LastCommitMessage = Message;

            // As upstream: the template left as it was is no message, and its '#' lines are comments.
            string message = Message == _commitTemplate
                ? ""
                : CommitMessageFormat.Format(Message, _preferences.EnsureCommitMessageSecondLineEmpty,
                    usingCommitTemplate: _commitTemplate.Length > 0);
            committed = await _actions.CommitAsync(_repositoryPath, message, Amend, SignOff, Author, extras);
        }
        else
        {
            committed = await _actions.CommitWithEditorAsync(_repositoryPath, Amend, SignOff, Author, extras);
        }

        if (committed)
        {
            _messageBeforeAmend = "";
            Message = "";
            IsAmendEnabled = true;
            ClearAmend();
            NoVerify = false;
            Kind = CommitKind.Normal;
            _editedCommit = null;
            await _messages.ResetAsync(_repositoryPath);
            CommitCreated?.Invoke(this, EventArgs.Empty);
            await _services.RunScripts(ScriptEvent.AfterCommit);
        }

        return committed;
    }

    // Upstream's question before a commit that no branch has; true when the commit goes on, on a branch now or not.
    private async Task<bool> GetOnBranchAsync() => await _services.AskNotOnBranch() switch
    {
        NotOnBranchChoice.CheckoutBranch => await _services.CheckoutBranch(_editedCommit),
        NotOnBranchChoice.CreateBranch => await _services.CreateBranch(_editedCommit),
        NotOnBranchChoice.Continue => true,
        _ => false,
    };

    // The files upstream's StageAllAccordingToFilter takes: those a filtered unstaged list shows, or all.
    private IReadOnlyList<FileChange> UnstagedToStage()
        =>
        [
            .. (_unstagedShown ?? _repository.Changes.Where(change => !change.Staged))
                .Where(change => change.Kind != ChangeKind.Conflict)
        ];

    // Upstream's StageAllAccordingToFilter before a commit with nothing staged; false when nothing was staged.
    private async Task<bool> StageAllForCommitAsync()
    {
        IReadOnlyList<FileChange> files = UnstagedToStage();
        _unstagedLeft = files.Count < _repository.Changes.Count(change => !change.Staged);
        if (_unstagedShown is not null)
        {
            FilterClearRequested?.Invoke(this, false);
        }

        List<string> paths = [.. files.SelectMany(change => change.IndexPaths)];
        return paths.Count > 0 && await StageFilesAsync(staged: false, paths);
    }

    // Upstream's DoCommit: the window closes after each commit (CloseCommitDialogAfterCommit), or after the commit that
    // leaves no unstaged changes (CloseCommitDialogAfterLastCommit).
    private void CloseAfterCommit()
    {
        if (_preferences.CloseCommitDialogAfterCommit
            || (!_unstagedLeft && _preferences.CloseCommitDialogAfterLastCommit))
        {
            Host.Close(null);
        }
    }

    // Upstream's DoCommit: the submodule's new commit is staged in its superproject.
    private async Task StageInSuperprojectAsync()
    {
        if (_preferences.StageInSuperprojectAfterCommit && _services.StageInSuperproject is { } stage)
        {
            await stage();
        }
    }

    private Task StageChangesAsync(bool staged, IEnumerable<FileChange> changes)
    {
        List<string> paths =
        [
            .. changes
                .Where(change => change.Kind != ChangeKind.Conflict)
                .SelectMany(change => change.IndexPaths)
        ];
        return paths.Count > 0 ? GuardAsync(() => StageFilesAsync(staged, paths)) : Task.CompletedTask;
    }

    // Upstream's toolStripProgressBar1: shown while git runs, and full only at the end, since refreshing the lists follows.
    private async Task<bool> StageFilesAsync(bool staged, IReadOnlyList<string> paths)
    {
        StageProgressMaximum = paths.Count;
        StageProgressValue = 0;
        IsStageProgressVisible = true;
        FilesMoving?.Invoke(this, staged);
        bool moved = false;
        try
        {
            moved = await (staged
                ? _actions.UnstageAsync(_repositoryPath, paths, Processed)
                : _actions.StageAsync(_repositoryPath, paths, Processed));
        }
        finally
        {
            IsStageProgressVisible = false;
            FilesMoved?.Invoke(this, moved);
        }

        return moved;

        // Called on git's thread; the window posts it to its own.
        void Processed(int count) => ProgressReported?.Invoke(this, count);
    }

    private Task<string?> ResolveCommitAsync(string revision)
        => _services.ResolveCommit is { } resolve
            ? resolve(revision)
            : RepositoryScriptContext.ResolveCommitAsync(_repositoryPath, revision);

    private void SavePreference(Action change)
    {
        change();
        _preferences.Save();
    }

    private void OnRepositoryChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RepositoryViewModel.Changes):
                ShowRepositoryState();
                OnPropertyChanged(nameof(CommitAndPushContent));
                ReadListedChanges();
                break;
            case nameof(RepositoryViewModel.IsLoading):
            case nameof(RepositoryViewModel.IsMerging):
            case nameof(RepositoryViewModel.IsRebasing):
                ShowRepositoryState();
                break;
            case nameof(RepositoryViewModel.CurrentBranch):
                ShowRepositoryState();
                Run(ShowBranchAsync);
                break;
        }
    }

    private void OnActionsChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RepositoryOperationsViewModel.IsBusy):
                StatusText = _actions.IsBusy ? WorkingText : _actions.StatusMessage;
                ShowRepositoryState();
                break;
            case nameof(RepositoryOperationsViewModel.StatusMessage):
                StatusText = _actions.StatusMessage;
                break;
        }
    }

    // The window's UpdateState: the buttons as the repository, the operations and the selections allow.
    private void ShowRepositoryState()
    {
        bool idle = !_actions.IsBusy && !_repository.IsLoading;
        IReadOnlyList<FileChange> changes = _repository.Changes;
        IsIdle = idle;

        // As upstream's EnableStageButtons, all four also without files or a selection, when they do nothing.
        CanStage = idle && SelectedUnstaged.All(change => change.Kind != ChangeKind.Conflict);
        CanStageAll = idle;
        CanUnstage = idle;
        CanUnstageAll = idle;
        HasConflicts = changes.Any(change => change.Kind == ChangeKind.Conflict);
        HasChanges = changes.Count > 0;
        HasUnstagedChanges = changes.Any(change => !change.Staged);
        StateText = _repository.IsRebasing ? Host.Translate(RebaseState)
            : _repository.IsMerging ? Host.Translate(MergeState)
            : "";
        StagedCountText = CommitStatusBar.Staged(changes.Count(change => change.Staged), changes.Count);
    }
}
