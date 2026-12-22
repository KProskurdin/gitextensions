using System.Diagnostics;
using System.Runtime.ExceptionServices;
using CommunityToolkit.Mvvm.ComponentModel;
using GitCommands;
using GitCommands.Config;
using GitCommands.Git;
using GitExtensions.Extensibility;
using GitExtensions.Extensibility.Git;
using GitExtensions.Extensibility.Settings;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using GitExtensions.Xplat.Core.Repository;
using GitExtUtils;

namespace GitExtensions.Xplat.Core.Operations;

/// <summary>
///  Runs user-initiated operations and reports their outcome. Holds no UI types. Create and use it on the UI thread.
///  Every operation that changes the repository raises <see cref="RepositoryChanged"/> so a view can reload it.
/// </summary>
public sealed class RepositoryOperationsViewModel : ObservableObject
{
    private const string NoEditorMessage = "No editor is available for the rebase todo list.";

    private readonly IGitOperations _operations;
    private readonly List<GitOutputLine> _output = [];
    private readonly Lock _outputLock = new();
    private readonly Lock _inputLock = new();

    /// <summary>
    ///  The title of the window that shows why files were not staged (upstream's <c>_stageDetails</c>).
    /// </summary>
    public const string StageDetailsTitle = "Stage Details";

    // The running git's standard input, while a remote operation's git runs.
    private TextWriter? _input;
    private bool _isBusy;
    private string _statusMessage = "";
    private string? _errorMessage;
    private IReadOnlyList<string> _outputLines = [];
    private string? _outputProgress;
    private string _outputTitle = "";
    private string? _outputCaption;
    private string? _outputDirectory;
    private RemoteOperationState _remoteState;
    private bool _keepOutputOpen;
    private CancellationTokenSource? _cancellation;

    public RepositoryOperationsViewModel(IGitOperations operations)
    {
        _operations = operations;
    }

    /// <summary>
    ///  Upstream's pull dialog check before a rebase; see <see cref="IGitOperations.RebasesMergeCommitAsync"/>.
    /// </summary>
    public Task<bool> RebasesMergeCommitAsync(string repositoryPath, string remote, string remoteBranch,
        string currentBranch)
        => _operations.RebasesMergeCommitAsync(repositoryPath, remote, remoteBranch, currentBranch);

    /// <summary>
    ///  The command git runs to edit a rebase todo list or a reworded message (see <see cref="GitEditorCommand"/>); set by the
    ///  app. Without it, interactive rebase is refused and a resumed rebase keeps each message.
    /// </summary>
    public string? EditorCommand { get; set; }

    /// <summary>
    ///  Upstream FormRemoteProcess's windows after a plink failure (the app's); without them a failure is only shown.
    /// </summary>
    public IPuttyPrompts? PuttyPrompts { get; set; }

    /// <summary>
    ///  Upstream's windows for a pull or a stash that stopped on conflicts (the app's); without them it is shown as any
    ///  other failure.
    /// </summary>
    public IConflictPrompts? ConflictPrompts { get; set; }

    /// <summary>
    ///  Upstream's <c>InTheMiddleOfRebase</c> for a repository, read when a pull fails; tests replace it.
    /// </summary>
    public Func<string, bool> IsRebasing { get; set; } = path => GitModules.Open(path).InTheMiddleOfRebase();

    /// <summary>
    ///  Upstream's <c>InTheMiddleOfConflictedMerge</c> for a repository, read when a pull or a stash fails; tests replace
    ///  it.
    /// </summary>
    public Func<string, bool> HasConflicts { get; set; } = path => GitModules.Open(path).InTheMiddleOfConflictedMerge();

    /// <summary>
    ///  Upstream's <c>ShowErrorsWhenStagingFiles</c>, read when staging fails.
    /// </summary>
    public Func<bool> ShowsStagingErrors { get; set; } = () => AppSettings.ShowErrorsWhenStagingFiles.Value;

    /// <summary>
    ///  Whether git uses PuTTY's plink (upstream's <c>GitSshHelpers.IsPlink</c>), read when an operation fails.
    /// </summary>
    public Func<bool> UsesPlink { get; set; } = () => GitSshHelpers.IsPlink;

    /// <summary>
    ///  Reads a repository's git setting (a remote's URL or PuTTY key); tests replace it.
    /// </summary>
    public Func<string, string, string> ReadGitSetting { get; set; } = (path, key) => GitModules.Open(path).GetSetting(key);

    /// <summary>
    ///  Writes a repository's git setting (a remote's PuTTY key); tests replace it.
    /// </summary>
    public Action<string, string, string> WriteGitSetting { get; set; }
        = (path, key, value) => GitModules.Open(path).SetSetting(key, value);

    /// <summary>
    ///  Upstream's <c>UnlockIndex</c> after Abort, for a lock the ended git left behind; tests replace it.
    /// </summary>
    public Action<string> UnlockIndex { get; set; } = path =>
    {
        if (Directory.Exists(path))
        {
            GitModules.Open(path).UnlockIndex(includeSubmodules: true);
        }
    };

    /// <summary>
    ///  The terminal of the window that shows the output; the commands then run in it. Null for plain output.
    /// </summary>
    public ICommandTerminal? Terminal { get; set; }

    public event EventHandler<RepositoryChangedEventArgs>? RepositoryChanged;

    /// <summary>
    ///  Raised when a remote operation (fetch, pull, push, clone) starts, so a view can show its output as it arrives.
    /// </summary>
    public event EventHandler? RemoteOperationStarted;

    /// <summary>
    ///  Raised when git writes text without ending the line and waits (a question), so the output window can offer its
    ///  input box, as upstream's process dialog does.
    /// </summary>
    public event EventHandler? InputRequested;

    /// <summary>
    ///  Upstream's <c>PasswordInput_PasswordEntered</c>: writes a line to the running git's standard input; nothing while
    ///  no git of a remote operation runs.
    /// </summary>
    public void SendInput(string text)
    {
        lock (_inputLock)
        {
            try
            {
                _input?.Write(text + "\n");
                _input?.Flush();
            }
            catch (IOException)
            {
                // git has just exited and closed its input.
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    /// <summary>
    ///  Describes the last successful operation, e.g. "Committed".
    /// </summary>
    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    /// <summary>
    ///  Set when an operation fails or its input is invalid. A view shows it and then calls <see cref="ClearError"/>.
    /// </summary>
    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    /// <summary>
    ///  The failure behind <see cref="ErrorMessage"/>, for upstream's details of a failed command; null for invalid input.
    /// </summary>
    public Exception? Error { get; private set; }

    /// <summary>
    ///  Whether <see cref="ErrorMessage"/> ended a run whose output and state a view shows (<see cref="RemoteState"/>),
    ///  where upstream's process dialog is all that tells of the failure.
    /// </summary>
    public bool IsErrorInOutput { get; private set; }

    /// <summary>
    ///  Whether the last remote operation has started a command.
    /// </summary>
    public bool HasRunCommand
    {
        get
        {
            lock (_outputLock)
            {
                return _output.Any(line => line.IsCommand);
            }
        }
    }

    public void ClearError()
    {
        Error = null;
        IsErrorInOutput = false;
        ErrorMessage = null;
    }

    /// <summary>
    ///  The output of the last remote operation, as a console shows it: a progress line is replaced by the line after it.
    /// </summary>
    public IReadOnlyList<string> OutputLines
    {
        get => _outputLines;
        private set => SetProperty(ref _outputLines, value);
    }

    /// <summary>
    ///  The last progress line of the running operation ("Receiving objects:  45%"), which upstream's
    ///  <c>FormStatus.SetProgressAsync</c> shows in its process dialog's title; null before the first one.
    /// </summary>
    public string? OutputProgress
    {
        get => _outputProgress;
        private set => SetProperty(ref _outputProgress, value);
    }

    /// <summary>
    ///  Upstream's output history recorder (<c>FormStatus.Done</c> records every process dialog's run); null records nothing.
    /// </summary>
    public OutputHistory? History { get; set; }

    /// <summary>
    ///  What the last remote operation does, e.g. "Push to origin".
    /// </summary>
    public string OutputTitle
    {
        get => _outputTitle;
        private set => SetProperty(ref _outputTitle, value);
    }

    /// <summary>
    ///  What the window with the output is called until git tells its progress, where upstream names the run itself (its
    ///  push and prune); null for "Process" and the folder.
    /// </summary>
    public string? OutputCaption
    {
        get => _outputCaption;
        private set => SetProperty(ref _outputCaption, value);
    }

    /// <summary>
    ///  The folder the last remote operation runs in, which the window's title names as upstream's does; null for output
    ///  that is of no command.
    /// </summary>
    public string? OutputDirectory
    {
        get => _outputDirectory;
        private set => SetProperty(ref _outputDirectory, value);
    }

    /// <summary>
    ///  Completes when the view has closed the window with the output (at once when it shows none); the app sets it.
    /// </summary>
    public Func<Task> OutputClosed { get; set; } = () => Task.CompletedTask;

    public RemoteOperationState RemoteState
    {
        get => _remoteState;
        private set
        {
            if (SetProperty(ref _remoteState, value))
            {
                OnPropertyChanged(nameof(CanCancel));
            }
        }
    }

    /// <summary>
    ///  True while a remote operation runs; <see cref="Cancel"/> then stops git.
    /// </summary>
    /// <summary>
    ///  True when the output of the last remote operation is its result, e.g. the next commit a bisect checked out, so its
    ///  window stays open after success whatever the close setting says (upstream's <c>useDialogSettings: false</c>).
    /// </summary>
    public bool KeepOutputOpen
    {
        get => _keepOutputOpen;
        private set => SetProperty(ref _keepOutputOpen, value);
    }

    public bool CanCancel => _remoteState == RemoteOperationState.Running;

    public void Cancel() => _cancellation?.Cancel();

    public Task<bool> StageAsync(string repositoryPath, IReadOnlyList<string> paths, Action<int>? processed = null)
        => RunAsync("Staged", repositoryPath, () => _operations.StageAsync(repositoryPath, paths, processed),
            onlyFileStatus: true, reportFailure: ex => ShowStageDetails(ex, paths.Count));

    public Task<bool> UnstageAsync(string repositoryPath, IReadOnlyList<string> paths, Action<int>? processed = null)
        => RunAsync("Unstaged", repositoryPath, () => _operations.UnstageAsync(repositoryPath, paths, processed),
            onlyFileStatus: true);

    /// <summary>
    ///  Stages or unstages the lines selected in a file's diff (see <see cref="IGitOperations.StageLinesAsync"/>).
    /// </summary>
    public Task<bool> StageLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength,
        bool unstage, bool isNewFile = false)
        => RunAsync(unstage ? "Unstaged selected lines" : "Staged selected lines", repositoryPath,
            () => _operations.StageLinesAsync(repositoryPath, diffText, selectionStart, selectionLength, unstage,
                isNewFile), onlyFileStatus: true);

    /// <summary>
    ///  Undoes the lines selected in a working directory or index diff (see <see cref="IGitOperations.ResetLinesAsync"/>).
    /// </summary>
    public Task<bool> ResetLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength,
        bool staged)
        => RunAsync("Reset selected lines", repositoryPath,
            () => _operations.ResetLinesAsync(repositoryPath, diffText, selectionStart, selectionLength, staged),
            onlyFileStatus: true);

    /// <summary>
    ///  Applies or undoes the lines selected in a commit's diff (see <see cref="IGitOperations.ApplyLinesAsync"/>).
    /// </summary>
    public Task<bool> ApplyLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength,
        bool reverse, bool isNewFile = false, bool isRenamed = false)
        => RunAsync(reverse ? "Reverted selected lines" : "Cherry picked selected lines", repositoryPath,
            () => _operations.ApplyLinesAsync(repositoryPath, diffText, selectionStart, selectionLength, reverse,
                isNewFile, isRenamed));

    public Task<bool> CommitAsync(string repositoryPath, string message, bool amend, bool signOff, string author,
        CommitExtras? extras = null)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return RejectAsync("Enter a commit message.");
        }

        return RunInWindowAsync("Commit", amend ? "Amended" : "Committed", repositoryPath,
            git => git.CommitAsync(repositoryPath, message, amend, signOff, author.Trim(), extras));
    }

    /// <summary>
    ///  Commits with the message typed in git's editor (<see cref="EditorCommand"/>), for upstream's
    ///  <c>UseFormCommitMessage</c> turned off.
    /// </summary>
    public Task<bool> CommitWithEditorAsync(string repositoryPath, bool amend, bool signOff, string author,
        CommitExtras? extras = null)
        => EditorCommand is { } editor
            ? RunInWindowAsync("Commit", amend ? "Amended" : "Committed", repositoryPath,
                git => git.CommitWithEditorAsync(repositoryPath, amend, signOff, author.Trim(), editor, extras))
            : RejectAsync("No editor is available for the commit message.");

    /// <summary>
    ///  Upstream's "Add notes" (<c>FormBrowse.AddNotes</c>): the commit's notes in git's editor (<see cref="EditorCommand"/>);
    ///  the repository is read again, so the commit info shows them.
    /// </summary>
    public Task<bool> EditNotesAsync(string repositoryPath, string commit)
        => EditorCommand is { } editor
            ? RunAsync("Edited notes", repositoryPath, () => _operations.EditNotesAsync(repositoryPath, commit, editor))
            : RejectAsync("No editor is available for the notes.");

    public Task<bool> CreateBranchAsync(string repositoryPath, string name, bool checkout, string? startPoint = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return RejectAsync("Enter a branch name.");
        }

        return RunInWindowAsync("Create branch", $"Created {name.Trim()}", repositoryPath,
            git => git.CreateBranchAsync(repositoryPath, name.Trim(), checkout, startPoint));
    }

    /// <summary>
    ///  Upstream's <c>FormCheckoutBranch</c>: runs the checkout command the dialog built.
    /// </summary>
    public Task<bool> CheckoutBranchAsync(string repositoryPath, string branch, ArgumentString arguments)
        => RunInWindowAsync($"Checkout {branch}", $"Checked out {branch}", repositoryPath,
            git => git.RunCommandsAsync(repositoryPath, [arguments]));

    /// <summary>
    ///  Upstream's <c>FormCreateBranch</c>: creates the branch the dialog describes.
    /// </summary>
    public Task<bool> CreateBranchAsync(string repositoryPath, CreateBranchDialog dialog)
        => RunInWindowAsync("Create branch", $"Created {dialog.BranchName.Trim()}", repositoryPath,
            git => git.RunCommandsAsync(repositoryPath, dialog.Commands()));

    public Task<bool> CheckoutAsync(string repositoryPath, string branch,
        GitCommands.LocalChangesAction localChanges = GitCommands.LocalChangesAction.DontChange)
        => RunInWindowAsync($"Checkout {branch}", $"Checked out {branch}", repositoryPath,
            git => git.CheckoutAsync(repositoryPath, branch, localChanges));

    /// <summary>
    ///  Checks out <paramref name="remoteBranch"/> as a local tracking branch with the same name after the remote.
    /// </summary>
    public Task<bool> CheckoutRemoteAsync(string repositoryPath, string remoteBranch)
        => RunInWindowAsync($"Checkout {remoteBranch}", $"Checked out {remoteBranch}", repositoryPath,
            git => git.CheckoutRemoteAsync(repositoryPath, remoteBranch));

    /// <summary>
    ///  Upstream FormDeleteBranch's command: the local branches deleted at once, merged or not
    ///  (<c>Commands.DeleteBranch</c> with <c>force</c>, whose refs the new shell has only the names of).
    /// </summary>
    public Task<bool> DeleteBranchesAsync(string repositoryPath, IReadOnlyList<string> branches)
        => RunInWindowAsync("Delete branches", $"Deleted {string.Join(", ", branches)}", repositoryPath,
            git => git.RunCommandsAsync(repositoryPath,
                [new GitArgumentBuilder("branch") { "--delete", "--force", branches.Select(branch => branch.Quote()) }]));

    /// <summary>
    ///  Upstream FormDeleteRemoteBranch's push: the branches deleted on <paramref name="remote"/> at once
    ///  (<c>Commands.DeleteRemoteBranches</c>).
    /// </summary>
    public Task<bool> DeleteRemoteBranchesAsync(string repositoryPath, string remote, IReadOnlyList<string> branches)
        => RunInWindowAsync($"Delete branches on {remote}", $"Deleted {branches.Count} branch(es) on {remote}", repositoryPath,
            git => git.RunCommandsAsync(repositoryPath,
                [Commands.DeleteRemoteBranches(remote, branches).Arguments]),
            new PuttyTarget(repositoryPath, remote));

    public Task<bool> RenameBranchAsync(string repositoryPath, string branch, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
        {
            return RejectAsync("Enter a new branch name.");
        }

        return RunInWindowAsync("Rename branch", $"Renamed {branch} to {newName.Trim()}", repositoryPath,
            git => git.RenameBranchAsync(repositoryPath, branch, newName.Trim()));
    }

    public Task<bool> FetchAsync(string repositoryPath, string remote, bool prune)
        => RunRemoteAsync($"Fetch from {remote}", "Fetched", repositoryPath,
            (output, cancellation) => _operations.FetchAsync(repositoryPath, remote, prune, output, cancellation),
            putty: new PuttyTarget(repositoryPath, remote));

    public Task<bool> PushTagsAsync(string repositoryPath, string remote)
        => RunRemoteAsync($"Push tags to {remote}", "Pushed tags", repositoryPath,
            (output, cancellation) => _operations.PushTagsAsync(repositoryPath, remote, output, cancellation),
            putty: new PuttyTarget(repositoryPath, remote));

    public Task<bool> PullAsync(string repositoryPath, string remote, string branch, bool rebase)
        => RunRemoteAsync($"Pull {branch} from {remote}", "Pulled", repositoryPath,
            (output, cancellation) =>
                _operations.PullAsync(repositoryPath, remote, branch, rebase, output, cancellation),
            putty: new PuttyTarget(repositoryPath, remote));

    public Task<bool> PushAsync(string repositoryPath, string remote, string branch)
        => RunRemoteAsync($"Push {branch} to {remote}", "Pushed", repositoryPath,
            (output, cancellation) => _operations.PushAsync(repositoryPath, remote, branch, output, cancellation),
            putty: new PuttyTarget(repositoryPath, remote));

    /// <param name="isHandled">Whether the caller handles the failed push (a rejected one, read from
    ///  <see cref="OutputLines"/>), so it is not shown as an error; the output window keeps git's output.</param>
    /// <param name="caption">The output window's title (<see cref="OutputCaption"/>).</param>
    public Task<bool> PushAsync(string repositoryPath, PushRequest request, Func<bool>? isHandled = null,
        string? caption = null)
    {
        // Only a branch push names a branch; the others push tags, every branch or the rows of several branches.
        if (string.IsNullOrWhiteSpace(request.Remote) ||
            (request.Kind == PushKind.Branch && string.IsNullOrWhiteSpace(request.LocalBranch)))
        {
            return RejectAsync("Choose a remote and a branch to push.");
        }

        string what = request.Kind switch
        {
            PushKind.Tag => $"tag {request.Tag}",
            PushKind.AllTags => "tags",
            PushKind.AllBranches => "all branches",
            PushKind.Multiple => "branches",
            _ => request.LocalBranch,
        };
        return RunRemoteAsync($"Push {what} to {request.Remote}", "Pushed", repositoryPath,
            (output, cancellation) => _operations.PushAsync(repositoryPath, request, output, cancellation),
            putty: new PuttyTarget(repositoryPath, request.Remote),
            isHandled: isHandled is null ? null : () => Task.FromResult(isHandled()), caption: caption);
    }

    /// <summary>
    ///  Runs <paramref name="request"/>. As upstream's <c>FormPull.CheckMergeConflictsOnError</c>, a pull that stopped on
    ///  conflicts shows no error but <see cref="ConflictPrompts"/>'s windows, and completes when they are closed.
    /// </summary>
    public async Task<PullOutcome> PullAsync(string repositoryPath, PullRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Remote))
        {
            await RejectAsync("Choose a remote to pull from.");
            return PullOutcome.Failed;
        }

        bool fetchOnly = request.Action == PullAction.FetchOnly;
        string what = request.RemoteBranch.Length == 0 ? request.Remote : $"{request.Remote}/{request.RemoteBranch}";
        ConflictStop stop = ConflictStop.None;
        bool done = await RunRemoteAsync(fetchOnly ? $"Fetch {what}" : $"Pull {what}", fetchOnly ? "Fetched" : "Pulled",
            repositoryPath,
            (output, cancellation) => _operations.PullAsync(repositoryPath, request, output, cancellation),
            putty: new PuttyTarget(repositoryPath, request.Remote),
            isHandled: async () =>
            {
                stop = fetchOnly
                    ? ConflictStop.None
                    : await ReadConflictStopAsync(repositoryPath, rebase: request.Action == PullAction.Rebase);
                return stop != ConflictStop.None;
            },
            reloadsOnFailure: true);
        if (done)
        {
            return PullOutcome.Pulled;
        }

        if (stop == ConflictStop.None)
        {
            return PullOutcome.Failed;
        }

        await ShowConflictStopAsync(repositoryPath, stop, offerCommit: true);
        return PullOutcome.StoppedOnConflicts;
    }

    public Task<bool> StashAsync(string repositoryPath, string message, bool includeUntracked, bool keepIndex,
        IReadOnlyList<string>? paths = null)
        => RunInWindowAsync("Stash", "Stashed", repositoryPath,
            git => git.StashAsync(repositoryPath, message.Trim(), includeUntracked, keepIndex, paths));

    public Task<bool> StashStagedAsync(string repositoryPath)
        => RunInWindowAsync("Stash staged", "Stashed staged changes", repositoryPath, git => git.StashStagedAsync(repositoryPath));

    /// <summary>
    ///  Applies a stash with git's output shown; one that stopped on conflicts offers to solve them, as upstream's
    ///  <c>StashApply</c>.
    /// </summary>
    public Task<bool> ApplyStashAsync(string repositoryPath, string stashName)
        => RunStashAsync($"Stash apply {stashName}", "Stash applied", repositoryPath,
            (output, cancellation) => _operations.ApplyStashAsync(repositoryPath, stashName, output, cancellation));

    /// <summary>
    ///  Pops a stash with git's output shown; one that stopped on conflicts stays in the list and offers to solve them,
    ///  as upstream's <c>StashPop</c>.
    /// </summary>
    public Task<bool> PopStashAsync(string repositoryPath, string stashName)
        => RunStashAsync($"Stash pop {stashName}", "Stash popped", repositoryPath,
            (output, cancellation) => _operations.PopStashAsync(repositoryPath, stashName, output, cancellation));

    public Task<bool> DropStashAsync(string repositoryPath, string stashName)
        => RunInWindowAsync($"Stash drop {stashName}", "Stash dropped", repositoryPath, git => git.DropStashAsync(repositoryPath, stashName));

    public Task<bool> RenameRemoteAsync(string repositoryPath, string name, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
        {
            return RejectAsync("Enter the new name of the remote.");
        }

        return RunAsync($"Renamed remote {name} to {newName.Trim()}", repositoryPath,
            () => _operations.RenameRemoteAsync(repositoryPath, name, newName.Trim()));
    }

    public Task<bool> SetRemoteUrlAsync(string repositoryPath, string name, string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return RejectAsync("Enter the URL or path of the remote.");
        }

        return RunAsync($"Changed the URL of {name}", repositoryPath,
            () => _operations.SetRemoteUrlAsync(repositoryPath, name, url.Trim()));
    }

    public Task<bool> DeleteRemoteTagAsync(string repositoryPath, string remote, string name)
        => RunRemoteAsync($"Delete tag {name} on {remote}", $"Deleted tag {name} on {remote}", repositoryPath,
            (output, cancellation) =>
                _operations.DeleteRemoteTagAsync(repositoryPath, remote, name, output, cancellation),
            putty: new PuttyTarget(repositoryPath, remote));

    /// <summary>
    ///  Upstream's <c>FormCreateWorktree</c>: runs the command the dialog built for the worktree at
    ///  <paramref name="directory"/>.
    /// </summary>
    public Task<bool> CreateWorktreeAsync(string repositoryPath, string directory, ArgumentString arguments)
        => RunInWindowAsync("Create worktree", $"Added worktree {directory}", repositoryPath,
            git => git.RunCommandsAsync(repositoryPath, [arguments]));

    public Task<bool> PruneWorktreesAsync(string repositoryPath)
        => RunInWindowAsync("Prune worktrees", "Pruned worktrees", repositoryPath, git => git.PruneWorktreesAsync(repositoryPath));

    /// <summary>
    ///  Removes the worktree at <paramref name="worktreePath"/> (<see cref="IGitOperations.RemoveWorktreeAsync"/>) and
    ///  reports the repository as changed, as a failure may have removed part of it. Null when removed, otherwise the error
    ///  for the caller's message.
    /// </summary>
    public async Task<string?> RemoveWorktreeAsync(string repositoryPath, string worktreePath)
    {
        string? error = await _operations.RemoveWorktreeAsync(repositoryPath, worktreePath);
        StatusMessage = error is null ? $"Removed worktree {worktreePath}" : "";
        RepositoryChanged?.Invoke(this, new RepositoryChangedEventArgs(repositoryPath, onlyFileStatus: false));
        return error;
    }

    public Task<bool> UpdateSubmodulesAsync(string repositoryPath, string? path)
        => RunRemoteAsync(path is null ? "Update submodules" : $"Update submodule {path}", "Submodules updated",
            repositoryPath,
            (output, cancellation) => _operations.UpdateSubmodulesAsync(repositoryPath, path, output, cancellation));

    public Task<bool> SyncSubmodulesAsync(string repositoryPath, string? path)
        => RunInWindowAsync("Synchronize submodules", "Submodules synchronized", repositoryPath,
            git => git.SyncSubmodulesAsync(repositoryPath, path));

    public Task<bool> CreateTagAsync(string repositoryPath, string name, string commit, string message)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return RejectAsync("Enter a tag name.");
        }

        return RunInWindowAsync("Create tag", $"Created tag {name.Trim()}", repositoryPath,
            git => git.CreateTagAsync(repositoryPath, name.Trim(), commit, message.Trim()));
    }

    public Task<bool> DeleteTagAsync(string repositoryPath, string name)
        => RunAsync($"Deleted tag {name}", repositoryPath, () => _operations.DeleteTagAsync(repositoryPath, name));

    public Task<bool> CherryPickAsync(string repositoryPath, string commit)
        => RunInWindowAsync($"Cherry pick {ShortHash(commit)}", $"Cherry-picked {ShortHash(commit)}", repositoryPath,
            git => git.CherryPickAsync(repositoryPath, commit));

    /// <summary>
    ///  Upstream FormCherryPick's command (<c>Commands.CherryPick</c> with the window's options).
    /// </summary>
    public Task<bool> CherryPickAsync(string repositoryPath, string commit, ArgumentString arguments)
        => RunInWindowAsync($"Cherry pick {ShortHash(commit)}", $"Cherry-picked {ShortHash(commit)}", repositoryPath,
            git => git.RunCommandsAsync(repositoryPath, [arguments]));

    /// <summary>
    ///  Upstream's <c>FormResetCurrentBranch</c>: the reset with git's output shown.
    /// </summary>
    public Task<bool> ResetCurrentBranchAsync(string repositoryPath, string commit, ResetMode mode)
        => RunInWindowAsync($"Reset to {ShortHash(commit)}", $"Reset to {ShortHash(commit)}", repositoryPath,
            git => git.ResetAsync(repositoryPath, commit, mode));

    /// <summary>
    ///  A reset upstream runs without its process dialog: undoing a commit, or aborting the conflicts.
    /// </summary>
    public Task<bool> ResetAsync(string repositoryPath, string commit, ResetMode mode)
        => RunAsync($"Reset to {ShortHash(commit)}", repositoryPath,
            () => _operations.ResetAsync(repositoryPath, commit, mode));

    public Task<bool> RevertAsync(string repositoryPath, string commit)
        => RunInWindowAsync($"Revert {ShortHash(commit)}", $"Reverted {ShortHash(commit)}", repositoryPath,
            git => git.RevertAsync(repositoryPath, commit));

    public Task<bool> RebaseAsync(string repositoryPath, string branch)
        => RunInWindowAsync($"Rebase onto {branch}", $"Rebased onto {branch}", repositoryPath, git => git.RebaseAsync(repositoryPath, branch));

    /// <summary>
    ///  Upstream's <c>FormRebase</c>: runs the rebase command the dialog built, showing git's output as a remote operation
    ///  does. An interactive rebase needs <see cref="EditorCommand"/>.
    /// </summary>
    public Task<bool> RebaseAsync(string repositoryPath, string onto, ArgumentString arguments, bool interactive)
    {
        if (interactive && EditorCommand is null)
        {
            return RejectAsync(NoEditorMessage);
        }

        string? editor = EditorCommand;
        return RunRemoteAsync($"Rebase onto {(ObjectId.TryParse(onto, out _) ? ShortHash(onto) : onto)}", "Rebased", repositoryPath,
            (output, cancellation) => _operations.RunRebaseAsync(repositoryPath, arguments, editor, output, cancellation));
    }

    /// <summary>
    ///  Upstream's grid <c>LaunchRebase</c>: <paramref name="arguments"/> (a <see cref="RewriteCommit.Arguments"/>) with the
    ///  todo list's first pick turned into <paramref name="command"/> (<see cref="RewriteCommit.Edit"/> or
    ///  <see cref="RewriteCommit.Reword"/>), showing git's output. A reword opens <see cref="EditorCommand"/> for the
    ///  message; without one git keeps it.
    /// </summary>
    public Task<bool> RewriteCommitAsync(string repositoryPath, ArgumentString arguments, string command)
    {
        string? editor = EditorCommand;
        string sequenceEditor = RewriteCommit.SequenceEditor(command, OperatingSystem.IsMacOS());
        return RunRemoteAsync("git rebase", "Rebased", repositoryPath,
            (output, cancellation) =>
                _operations.RunRebaseAsync(repositoryPath, arguments, editor, output, cancellation, sequenceEditor));
    }

    /// <summary>
    ///  An interactive rebase with git's output shown, its todo list in the configured editor (upstream's
    ///  <c>FormProcess</c> on a rebase command).
    /// </summary>
    public Task<bool> RebaseWithOutputAsync(string repositoryPath, ArgumentString arguments)
    {
        string? editor = EditorCommand;
        return RunRemoteAsync("git rebase", "Rebased", repositoryPath,
            (output, cancellation) => _operations.RunRebaseAsync(repositoryPath, arguments, editor, output, cancellation));
    }

    public Task<bool> AbortRebaseAsync(string repositoryPath)
        => RunInWindowAsync("Abort rebase", "Rebase aborted", repositoryPath, git => git.AbortRebaseAsync(repositoryPath));

    public Task<bool> ContinueRebaseAsync(string repositoryPath)
        => RunInWindowAsync("Continue rebase", "Rebase continued", repositoryPath,
            git => git.ContinueRebaseAsync(repositoryPath, EditorCommand));

    /// <summary>
    ///  Upstream's <c>FormRebase.ResolvedClick</c>: continues the rebase showing git's output, which tells whether git reused
    ///  a recorded resolution (<see cref="RebaseDialog.CanContinue"/>).
    /// </summary>
    public Task<bool> ContinueRebaseShowingOutputAsync(string repositoryPath)
    {
        string? editor = EditorCommand;
        return RunRemoteAsync("Continue rebase", "Rebase continued", repositoryPath,
            (output, cancellation) =>
                _operations.RunRebaseAsync(repositoryPath, Commands.ContinueRebase(), editor, output, cancellation));
    }

    public Task<bool> SkipRebaseAsync(string repositoryPath)
        => RunInWindowAsync("Skip commit", "Commit skipped", repositoryPath, git => git.SkipRebaseAsync(repositoryPath, EditorCommand));

    /// <summary>
    ///  Rebases the checked-out branch onto <paramref name="onto"/> interactively, showing git's output as a remote operation
    ///  does. Needs <see cref="EditorCommand"/>.
    /// </summary>
    public Task<bool> RebaseInteractiveAsync(string repositoryPath, string onto)
    {
        if (EditorCommand is not { } editor)
        {
            return RejectAsync(NoEditorMessage);
        }

        return RunRemoteAsync($"Rebase interactively onto {ShortHash(onto)}", "Rebased", repositoryPath,
            (output, cancellation) =>
                _operations.RebaseInteractiveAsync(repositoryPath, onto, editor, output, cancellation));
    }

    /// <summary>
    ///  Runs a program (a user script) with its output shown as a remote operation's is, as upstream's FormProcess runs a
    ///  script; the repository is reloaded after it, as upstream notifies a change.
    /// </summary>
    /// <param name="keepOutputOpen">Whether the output stays on screen whatever "Keep dialog open" says (upstream's
    ///  <c>useDialogSettings: false</c>).</param>
    public Task<bool> RunProgramAsync(string title, string program, string arguments, string workingDirectory,
        bool keepOutputOpen = false, string? caption = null)
        => RunRemoteAsync(title, $"{title} finished", workingDirectory,
            (output, cancellation) => Task.Run(
                () => GitOutputRunner.RunAsync(workingDirectory, arguments, output, cancellation, program: program),
                cancellation), keepOutputOpen, caption: caption);

    public Task<bool> EditRebaseTodoAsync(string repositoryPath)
        => EditorCommand is { } editor
            ? RunInWindowAsync("Edit todo list", "Todo list edited", repositoryPath,
                git => git.EditRebaseTodoAsync(repositoryPath, editor))
            : RejectAsync(NoEditorMessage);

    public Task<bool> ContinueMergeAsync(string repositoryPath)
        => RunInWindowAsync("Continue merge", "Merge continued", repositoryPath,
            git => git.ContinueMergeAsync(repositoryPath, EditorCommand));

    public Task<bool> ContinuePatchAsync(string repositoryPath)
        => RunInWindowAsync("Continue patch", "Patch applied", repositoryPath, git => git.ContinuePatchAsync(repositoryPath));

    public Task<bool> AbortPatchAsync(string repositoryPath)
        => RunInWindowAsync("Abort patch", "Patch aborted", repositoryPath, git => git.AbortPatchAsync(repositoryPath));

    /// <summary>
    ///  Starts a bisect with git's output shown as a remote operation's is, as upstream's FormBisect runs it in a process
    ///  dialog.
    /// </summary>
    public Task<bool> StartBisectAsync(string repositoryPath)
        => RunRemoteAsync("Bisect start", "Bisect started", repositoryPath,
            (output, cancellation) => _operations.StartBisectAsync(repositoryPath, output, cancellation));

    /// <summary>
    ///  Marks <paramref name="commit"/> (the checked-out commit when null) and shows which commit git checks out next, or the
    ///  first bad commit; that output stays on screen (<see cref="KeepOutputOpen"/>) unless
    ///  <paramref name="keepOutputOpen"/> is false, as for the marks of upstream's <c>BisectRange</c>.
    /// </summary>
    public Task<bool> MarkBisectAsync(string repositoryPath, GitBisectOption option, string? commit = null,
        bool keepOutputOpen = true)
    {
        string mark = option switch
        {
            GitBisectOption.Good => "good",
            GitBisectOption.Bad => "bad",
            _ => "skipped",
        };
        string what = commit is null ? "current revision" : ShortHash(commit);
        return RunRemoteAsync($"Bisect: mark {what} {mark}", $"Marked {what} {mark}", repositoryPath,
            (output, cancellation) => _operations.MarkBisectAsync(repositoryPath, option, commit, output, cancellation),
            keepOutputOpen);
    }

    public Task<bool> StopBisectAsync(string repositoryPath)
        => RunRemoteAsync("Bisect reset", "Bisect stopped", repositoryPath,
            (output, cancellation) => _operations.StopBisectAsync(repositoryPath, output, cancellation),
            keepOutputOpen: true);

    private static string ShortHash(string commit) => commit.Length > 8 ? commit[..8] : commit;

    public Task<bool> MergeAsync(string repositoryPath, string branch)
        => RunInWindowAsync($"Merge {branch}", $"Merged {branch}", repositoryPath, git => git.MergeAsync(repositoryPath, branch));

    /// <summary>
    ///  Upstream's <c>FormMergeBranch</c>: runs the merge command the dialog built.
    /// </summary>
    public Task<bool> MergeBranchAsync(string repositoryPath, string branch, ArgumentString arguments)
        => RunInWindowAsync($"Merge {branch}", $"Merged {branch}", repositoryPath, git => git.RunCommandsAsync(repositoryPath, [arguments]));

    public Task<bool> AbortMergeAsync(string repositoryPath)
        => RunInWindowAsync("Abort merge", "Merge aborted", repositoryPath, git => git.AbortMergeAsync(repositoryPath));

    public Task<bool> DeleteUntrackedAsync(string repositoryPath, IReadOnlyList<string> paths)
        => RunAsync($"Deleted {paths.Count} untracked file(s)", repositoryPath,
            () => _operations.DeleteUntrackedAsync(repositoryPath, paths));

    public Task<bool> ResetAllChangesAsync(string repositoryPath, bool clean, bool onlyWorkTree)
        => RunAsync(onlyWorkTree ? "Unstaged changes reset" : "All changes reset", repositoryPath,
            () => _operations.ResetAllChangesAsync(repositoryPath, clean, onlyWorkTree));

    public Task<bool> AddRemoteAsync(string repositoryPath, string name, string url)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return RejectAsync("Enter a remote name.");
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            return RejectAsync("Enter a remote URL or path.");
        }

        return RunAsync($"Added remote {name.Trim()}", repositoryPath,
            () => _operations.AddRemoteAsync(repositoryPath, name.Trim(), url.Trim()));
    }

    public Task<bool> RemoveRemoteAsync(string repositoryPath, string name)
        => RunAsync($"Removed remote {name}", repositoryPath,
            () => _operations.RemoveRemoteAsync(repositoryPath, name));

    public Task<bool> DiscardChangesAsync(string repositoryPath, IReadOnlyList<string> paths)
        => RunAsync($"Discarded changes to {paths.Count} file(s)", repositoryPath,
            () => _operations.DiscardChangesAsync(repositoryPath, paths));

    public Task<bool> ResetFilesToAsync(string repositoryPath, string revision, IReadOnlyList<string> paths)
        => RunAsync($"Reset {paths.Count} file(s) to {revision}", repositoryPath,
            () => _operations.ResetFilesToAsync(repositoryPath, revision, paths));

    public Task<bool> StopTrackingAsync(string repositoryPath, string path)
        => RunAsync($"Stopped tracking {path}", repositoryPath,
            () => _operations.StopTrackingAsync(repositoryPath, path));

    public Task<bool> ResolveConflictsAsync(string repositoryPath, IReadOnlyList<string> paths, bool ours)
        => RunAsync($"Kept {(ours ? "ours" : "theirs")} for {paths.Count} file(s)", repositoryPath,
            () => _operations.ResolveConflictsAsync(repositoryPath, paths, ours));

    /// <summary>
    ///  Runs the merge tool on <paramref name="path"/>. The repository is reloaded afterwards, since the tool usually stages
    ///  the resolved file.
    /// </summary>
    public Task<bool> RunMergeToolAsync(string repositoryPath, string path, string? tool = null)
        => RunAsync($"Merge tool closed for {path}", repositoryPath,
            () => _operations.RunMergeToolAsync(repositoryPath, path, tool));

    /// <summary>
    ///  Opens a file in the configured diff tool. Nothing is reloaded: the tool only shows the change.
    /// </summary>
    public async Task<bool> RunDiffToolAsync(string repositoryPath, string path, string? commit, bool staged,
        string? tool = null)
    {
        ClearError();
        try
        {
            await _operations.RunDiffToolAsync(repositoryPath, path, commit, staged, tool);
            StatusMessage = $"Diff tool started for {path}";
            return true;
        }
        catch (Exception ex)
        {
            Error = ex;
            ErrorMessage = ex.Message;
            return false;
        }
    }

    /// <summary>
    ///  Marks conflicted files as resolved by staging them as they are in the working tree.
    /// </summary>
    public Task<bool> MarkResolvedAsync(string repositoryPath, IReadOnlyList<string> paths)
        => RunAsync("Marked as resolved", repositoryPath, () => _operations.StageAsync(repositoryPath, paths));

    /// <summary>
    ///  Creates a repository in <paramref name="folder"/>, creating the folder when it does not exist. The new
    ///  repository is reported through <see cref="RepositoryChanged"/>, so a view can open it.
    /// </summary>
    public Task<bool> InitAsync(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return RejectAsync("Enter a folder to create the repository in.");
        }

        return RunAsync("Initialized repository", folder.Trim(), () => _operations.InitAsync(folder.Trim()));
    }

    /// <summary>
    ///  Clones <paramref name="sourceUrl"/> into <paramref name="targetPath"/>. The clone is reported through
    ///  <see cref="RepositoryChanged"/> with the target path, so a view can open it.
    /// </summary>
    public Task<bool> CloneAsync(string sourceUrl, string targetPath, int? depth = null)
    {
        if (string.IsNullOrWhiteSpace(sourceUrl))
        {
            return RejectAsync("Enter a repository URL or path to clone.");
        }

        if (string.IsNullOrWhiteSpace(targetPath))
        {
            return RejectAsync("Enter a folder to clone into.");
        }

        return RunRemoteAsync($"Clone {sourceUrl.Trim()}", "Cloned", targetPath,
            (output, cancellation) =>
                _operations.CloneAsync(sourceUrl.Trim(), targetPath.Trim(), output, cancellation, depth),
            putty: new PuttyTarget(RepositoryPath: null, Remote: null, sourceUrl.Trim()));
    }

    /// <summary>
    ///  Upstream's <c>FormClone</c> clone: <paramref name="arguments"/> (from <see cref="CloneDialog.Arguments"/>) run in
    ///  <paramref name="targetPath"/>. Not reported through <see cref="RepositoryChanged"/>: the clone window asks whether
    ///  to open the new repository, as upstream.
    /// </summary>
    public Task<bool> CloneAsync(string sourceUrl, string targetPath, ArgumentString arguments)
        => RunRemoteAsync($"Clone {sourceUrl.Trim()}", "Cloned", repositoryPath: null,
            (output, cancellation) => _operations.RunCloneAsync(targetPath, arguments, output, cancellation),
            putty: new PuttyTarget(RepositoryPath: null, Remote: null, sourceUrl.Trim()), directory: targetPath);

    /// <summary>
    ///  Upstream's <c>FormProcess.ReadDialog</c>: runs git with its output shown and returns that output once the window is
    ///  closed, also that of a failed run; null when it was aborted. Nothing in the repository changes.
    /// </summary>
    public async Task<string?> ReadGitAsync(string repositoryPath, ArgumentString arguments)
    {
        await RunRemoteAsync($"git {arguments}", "", repositoryPath: null,
            (output, cancellation) => Task.Run(
                () => GitOutputRunner.RunAsync(repositoryPath, arguments, output, cancellation), cancellation),
            directory: repositoryPath);
        if (RemoteState == RemoteOperationState.Cancelled)
        {
            return null;
        }

        lock (_outputLock)
        {
            return string.Join(Environment.NewLine, _output.Where(line => !line.IsCommand).Select(line => line.Text));
        }
    }

    // A local command upstream runs in its process dialog (FormProcess).
    private Task<bool> RunInWindowAsync(string title, string successMessage, string repositoryPath,
        Func<IGitOperations, Task> operation, PuttyTarget? putty = null)
        => RunRemoteAsync(title, successMessage, repositoryPath,
            (output, cancellation) => operation(_operations.WithOutput(output, cancellation)), putty: putty);

    // Upstream's process dialog is modal: what follows a run waits until it is closed, unless the failure is asked about
    // while it is still open.
    private async Task<bool> RunRemoteAsync(string title, string successMessage, string? repositoryPath,
        Func<IProgress<GitOutputLine>, CancellationToken, Task> operation, bool keepOutputOpen = false,
        PuttyTarget? putty = null, Func<Task<bool>>? isHandled = null, bool reloadsOnFailure = false,
        string? directory = null, string? caption = null)
    {
        bool handled = false;
        OutputCaption = caption;
        OutputDirectory = directory ?? repositoryPath;
        bool done = await RunShowingOutputAsync(title, successMessage, repositoryPath, operation, keepOutputOpen, putty,
            isHandled is null ? null : async () => handled = await isHandled(), reloadsOnFailure);
        if (!handled)
        {
            await OutputClosed();
        }

        return done;
    }

    private async Task<bool> RunShowingOutputAsync(string title, string successMessage, string? repositoryPath,
        Func<IProgress<GitOutputLine>, CancellationToken, Task> operation, bool keepOutputOpen, PuttyTarget? putty,
        Func<Task<bool>>? isHandled, bool reloadsOnFailure)
    {
        lock (_outputLock)
        {
            _output.Clear();
        }

        OutputLines = [];
        OutputProgress = null;
        OutputTitle = title;
        KeepOutputOpen = keepOutputOpen;
        using CancellationTokenSource cancellation = new();
        _cancellation = cancellation;
        RemoteState = RemoteOperationState.Running;
        RemoteOperationStarted?.Invoke(this, EventArgs.Empty);

        OutputReporter progress = new(SynchronizationContext.Current, AppendOutput, AttachInput, () => Terminal);
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            await RunWithPuttyRetryAsync(operation, putty ?? new PuttyTarget(repositoryPath, Remote: null), progress,
                cancellation.Token);
            StatusMessage = successMessage;
            RemoteState = RemoteOperationState.Succeeded;
            if (repositoryPath is not null)
            {
                RepositoryChanged?.Invoke(this, new RepositoryChangedEventArgs(repositoryPath));
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            if (OutputDirectory is { } directory)
            {
                await UnlockIndexAsync(directory);
            }

            // A cancelled fetch or pull may have updated some refs, so the repository is still reloaded.
            StatusMessage = "Cancelled";
            RemoteState = RemoteOperationState.Cancelled;
            if (repositoryPath is not null)
            {
                RepositoryChanged?.Invoke(this, new RepositoryChangedEventArgs(repositoryPath));
            }

            return false;
        }
        catch (Exception ex)
        {
            StatusMessage = "";
            RemoteState = RemoteOperationState.Failed;
            ErrorMessage = null;
            if (isHandled is null || !await isHandled())
            {
                Error = ex;
                IsErrorInOutput = true;
                ErrorMessage = ex.Message;
            }

            // A pull or stash has changed the repository although it failed (it fetched, or left conflicts), so the
            // repository is reloaded, as upstream does.
            if (reloadsOnFailure && repositoryPath is not null)
            {
                RepositoryChanged?.Invoke(this, new RepositoryChangedEventArgs(repositoryPath));
            }

            return false;
        }
        finally
        {
            _cancellation = null;
            IsBusy = false;

            RecordRun(title);
        }
    }

    // As upstream, a lock that cannot be removed is left for the next command to tell of.
    private async Task UnlockIndexAsync(string directory)
    {
        try
        {
            await Task.Run(() => UnlockIndex(directory));
        }
        catch (Exception ex)
        {
            Trace.WriteLine(ex);
        }
    }

    // Upstream's entry: the run's command line, then what git wrote; the title stands for a run that did not start.
    private void RecordRun(string title)
    {
        GitOutputLine[] lines;
        lock (_outputLock)
        {
            lines = [.. _output];
        }

        (string command, IEnumerable<GitOutputLine> output) = lines is [{ IsCommand: true } first, ..]
            ? (first.Text, lines.Skip(1))
            : (title, lines);
        History?.RecordRun(command, output.Select(line => line.Text), DateTime.Now);
    }

    // Upstream FormRemoteProcess.HandleOnExit and DataReceived: with plink, what its output says went wrong is asked about,
    // and on Yes the operation runs again in the same output window, its output cleared as upstream's Retry does.
    private async Task RunWithPuttyRetryAsync(Func<IProgress<GitOutputLine>, CancellationToken, Task> operation,
        PuttyTarget target, IProgress<GitOutputLine> progress, CancellationToken cancellationToken)
    {
        while (true)
        {
            Exception failure;
            try
            {
                await operation(progress, cancellationToken);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failure = ex;
            }

            if (!await RetryAfterPuttyAsync(target, failure))
            {
                ExceptionDispatchInfo.Throw(failure);
            }

            lock (_outputLock)
            {
                _output.Clear();
            }

            OutputLines = [];
            OutputProgress = null;
        }
    }

    private async Task<bool> RetryAfterPuttyAsync(PuttyTarget target, Exception failure)
    {
        if (PuttyPrompts is not { } prompts || !UsesPlink())
        {
            return false;
        }

        string output = string.Join(Environment.NewLine, OutputLines.Append(failure.Message));
        PuttyRecovery recovery = await PuttyFailure.RecoverAsync(prompts, PuttyFailure.Classify(output),
            () => target.Url ?? RemoteUrl(target));

        // Upstream: to prevent future authentication errors, the key is kept for the remote unless it has one.
        if (recovery.KeyPath is { Length: > 0 } key && target is { RepositoryPath: { } path, Remote: { Length: > 0 } remote })
        {
            string setting = string.Format(SettingKeyString.RemotePuttySshKey, remote);
            await Task.Run(() =>
            {
                if (string.IsNullOrEmpty(ReadGitSetting(path, setting)))
                {
                    WriteGitSetting(path, setting, key.ConvertPathToGitSetting() ?? key);
                }
            });
        }

        return recovery.Retry;
    }

    // Upstream's URL plink is asked to connect to: the remote's URL, else its name.
    private string? RemoteUrl(PuttyTarget target)
        => target is { RepositoryPath: { } path, Remote: { Length: > 0 } remote }
           && ReadGitSetting(path, string.Format(SettingKeyString.RemoteUrl, remote)) is { Length: > 0 } url
            ? url
            : target.Remote;

    // A console redraws a progress line in place; the line after it replaces it here too.
    private void AttachInput(TextWriter? input)
    {
        lock (_inputLock)
        {
            _input = input;
        }
    }

    private void AppendOutput(GitOutputLine line)
    {
        if (line.IsPrompt)
        {
            InputRequested?.Invoke(this, EventArgs.Empty);
        }

        IReadOnlyList<string> snapshot;
        lock (_outputLock)
        {
            if (_output.Count > 0 && _output[^1].IsProgress)
            {
                // A line end after a progress line keeps its text, as in a terminal.
                _output[^1] = line.Text.Length > 0 ? line : _output[^1] with { IsProgress = false, IsPrompt = false };
            }
            else
            {
                _output.Add(line);
            }

            snapshot = [.. _output.Select(entry => entry.Text)];
        }

        OutputLines = snapshot;
        if (line.IsProgress)
        {
            OutputProgress = line.Text.TrimEnd();
        }
    }

    // Upstream FormCommit's Stage: what git says goes to a process dialog of its own (FormStatus.ShowErrorDialog), or
    // nowhere without "Show errors when staging files".
    private void ShowStageDetails(Exception failure, int files)
    {
        if (!ShowsStagingErrors())
        {
            return;
        }

        lock (_outputLock)
        {
            _output.Clear();
        }

        // First not failed, so that a window which still shows the last failed run follows this one.
        RemoteState = RemoteOperationState.None;
        OutputCaption = null;
        OutputDirectory = null;
        OutputTitle = StageDetailsTitle;
        KeepOutputOpen = true;
        OutputLines =
        [
            $"Stage {files} files",
            "",
            .. failure.Message.Split('\n').Select(line => line.TrimEnd('\r')),
        ];
        RemoteState = RemoteOperationState.Failed;
        RemoteOperationStarted?.Invoke(this, EventArgs.Empty);
        History?.RecordRun(StageDetailsTitle, OutputLines, DateTime.Now);
    }

    private Task<bool> RejectAsync(string message)
    {
        ClearError();
        ErrorMessage = message;
        return Task.FromResult(false);
    }

    private async Task<bool> RunAsync(string successMessage, string repositoryPath, Func<Task> operation,
        bool onlyFileStatus = false, Action<Exception>? reportFailure = null)
    {
        ClearError();
        IsBusy = true;
        try
        {
            await operation();
            StatusMessage = successMessage;
            RepositoryChanged?.Invoke(this, new RepositoryChangedEventArgs(repositoryPath, onlyFileStatus));
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = "";
            ErrorMessage = null;
            if (reportFailure is not null)
            {
                reportFailure(ex);
                await OutputClosed();
                return false;
            }

            Error = ex;
            ErrorMessage = ex.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Upstream's StashApply and StashPop: the command, then MergeConflictHandler without its offer to commit.
    private async Task<bool> RunStashAsync(string title, string successMessage, string repositoryPath,
        Func<IProgress<GitOutputLine>, CancellationToken, Task> operation)
    {
        ConflictStop stop = ConflictStop.None;
        bool done = await RunRemoteAsync(title, successMessage, repositoryPath, operation, isHandled: async () =>
        {
            stop = await ReadConflictStopAsync(repositoryPath, rebase: false);
            return stop != ConflictStop.None;
        }, reloadsOnFailure: true);
        if (stop != ConflictStop.None)
        {
            await ShowConflictStopAsync(repositoryPath, stop, offerCommit: false);
        }

        return done;
    }

    private async Task<ConflictStop> ReadConflictStopAsync(string repositoryPath, bool rebase)
        => ConflictPrompts is null
            ? ConflictStop.None
            : await Task.Run(() => rebase && IsRebasing(repositoryPath) ? ConflictStop.Rebase
                : HasConflicts(repositoryPath) ? ConflictStop.Conflicts
                : ConflictStop.None);

    private Task ShowConflictStopAsync(string repositoryPath, ConflictStop stop, bool offerCommit)
        => ConflictPrompts is not { } prompts ? Task.CompletedTask
            : stop == ConflictStop.Rebase ? prompts.ContinueRebaseAsync(repositoryPath)
            : prompts.OfferToResolveConflictsAsync(repositoryPath, offerCommit);
}

public sealed class RepositoryChangedEventArgs(string repositoryPath, bool onlyFileStatus = false) : EventArgs
{
    public string RepositoryPath { get; } = repositoryPath;

    /// <summary>
    ///  True when the operation changed only the index or the working directory (staging), so reading the changed files
    ///  again is enough: no commit, ref or submodule moved.
    /// </summary>
    public bool OnlyFileStatus { get; } = onlyFileStatus;
}

/// <summary>
///  Passes git's output to the view model on the context the operation started on (the UI thread in the app), in order.
///  Without a context the lines are passed on directly. <see cref="Progress{T}"/> is not used: without a context it posts
///  each line to the thread pool, which can reorder them. git's standard input is passed on at once, as the view model
///  guards it. Names the terminal the commands run in.
/// </summary>
internal sealed class OutputReporter(SynchronizationContext? context, Action<GitOutputLine> append,
    Action<TextWriter?> attachInput, Func<ICommandTerminal?> terminal)
    : IProgress<GitOutputLine>, IGitInputTarget, ICommandTerminalTarget
{
    public ICommandTerminal? Terminal => terminal();

    public void Attach(TextWriter? input) => attachInput(input);

    public void Report(GitOutputLine value)
    {
        if (context is null)
        {
            append(value);
        }
        else
        {
            // Posting to the captured context keeps the lines in order, which a switch per line would not promise, and the
            // core has no JoinableTaskFactory to switch with in tests.
#pragma warning disable VSTHRD001
            context.Post(_ => append(value), null);
#pragma warning restore VSTHRD001
        }
    }
}

/// <summary>
///  What a remote operation talks to, for upstream's answers to plink's failures: the repository and remote whose URL and
///  PuTTY key are read and kept, or the URL being cloned.
/// </summary>
internal sealed record PuttyTarget(string? RepositoryPath, string? Remote, string? Url = null);

public enum RemoteOperationState
{
    None,
    Running,
    Succeeded,
    Failed,
    Cancelled
}
