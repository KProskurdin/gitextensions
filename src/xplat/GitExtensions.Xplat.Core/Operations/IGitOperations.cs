using GitCommands;
using GitCommands.Git;
using GitExtensions.Extensibility;
using GitExtensions.Extensibility.Git;

namespace GitExtensions.Xplat.Core.Operations;

/// <summary>
///  Changes a repository or talks to its remotes. Implementations run each operation off the calling thread and throw
///  <see cref="GitOperationException"/> with git's own message when git exits with an error. The remote operations report
///  git's output to <c>output</c> while they run when one is given, and stop git when <c>cancellationToken</c> is cancelled.
/// </summary>
public interface IGitOperations
{
    /// <summary>
    ///  The same operations with git's output reported to <paramref name="output"/> while it runs, for a command upstream
    ///  runs in its process dialog (<c>FormProcess</c>).
    /// </summary>
    IGitOperations WithOutput(IProgress<GitOutputLine> output, CancellationToken cancellationToken);

    /// <param name="processed">Told, off the UI thread, how many more paths are done after each batch.</param>
    Task StageAsync(string repositoryPath, IReadOnlyList<string> paths, Action<int>? processed = null);

    /// <param name="processed">Told, off the UI thread, how many more paths are done after each batch.</param>
    Task UnstageAsync(string repositoryPath, IReadOnlyList<string> paths, Action<int>? processed = null);

    /// <summary>
    ///  Stages only the lines selected in the diff of one file, or with <paramref name="unstage"/> removes them from the
    ///  index. <paramref name="diffText"/> is the diff as git printed it; the selection is a character range in it. An
    ///  untracked file's diff (from /dev/null) adds the file with only the selected lines. <paramref name="isNewFile"/> marks
    ///  the staged diff of a file that is new in the index, so unstaging lines keeps the file staged with the other lines.
    /// </summary>
    Task StageLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength, bool unstage,
        bool isNewFile = false);

    /// <summary>
    ///  Upstream FileViewer's <c>ResetNoncommittedSelectedLines</c>: the selected lines of a working directory diff are
    ///  undone in the working directory, those of an index diff (<paramref name="staged"/>) in the index and the working
    ///  directory.
    /// </summary>
    Task ResetLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength, bool staged);

    /// <summary>
    ///  Upstream FileViewer's <c>ApplySelectedLines</c> for a commit's diff: the selected lines are applied to the working
    ///  directory and the index (or undone there, <paramref name="reverse"/>) with git's three-way merge, which leaves
    ///  conflicts to resolve when they do not apply cleanly.
    /// </summary>
    Task ApplyLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength, bool reverse,
        bool isNewFile = false, bool isRenamed = false);

    Task CommitAsync(string repositoryPath, string message, bool amend, bool signOff, string author,
        CommitExtras? extras = null);

    /// <summary>
    ///  Upstream's <c>GitModule.EditNotes</c>: <c>git notes edit</c> of <paramref name="commit"/>, in
    ///  <paramref name="editorCommand"/> (see <see cref="GitEditorCommand"/>).
    /// </summary>
    Task EditNotesAsync(string repositoryPath, string commit, string editorCommand);

    /// <summary>
    ///  Commits with the message git asks for in <paramref name="editorCommand"/> (see <see cref="GitEditorCommand"/>), as
    ///  upstream's commit window does when messages are not composed in it (<c>UseFormCommitMessage</c>).
    /// </summary>
    Task CommitWithEditorAsync(string repositoryPath, bool amend, bool signOff, string author, string editorCommand,
        CommitExtras? extras = null);

    /// <summary>
    ///  Creates branch <paramref name="name"/> at <paramref name="startPoint"/>, or at HEAD when none is given.
    /// </summary>
    Task CreateBranchAsync(string repositoryPath, string name, bool checkout, string? startPoint = null);

    /// <summary>
    ///  Runs <paramref name="commands"/> in order, as a dialog of upstream built them (e.g. the create branch dialog's
    ///  orphan branch and clearing of the working directory); stops at the first that fails.
    /// </summary>
    Task RunCommandsAsync(string repositoryPath, IReadOnlyList<ArgumentString> commands);

    /// <summary>
    ///  Checks out <paramref name="branch"/>. <paramref name="localChanges"/> says what happens to local changes, as in upstream's
    ///  checkout dialog: keep them (git refuses when they conflict), merge them, stash them and apply them again after, or
    ///  discard them.
    /// </summary>
    Task CheckoutAsync(string repositoryPath, string branch,
        LocalChangesAction localChanges = LocalChangesAction.DontChange);

    /// <summary>
    ///  Creates a local branch that tracks <paramref name="remoteBranch"/> (e.g. "origin/feature") and checks it out.
    /// </summary>
    Task CheckoutRemoteAsync(string repositoryPath, string remoteBranch);

    Task DeleteBranchAsync(string repositoryPath, string branch, bool force);

    Task DeleteRemoteBranchAsync(string repositoryPath, string remote, string branch);

    Task RenameBranchAsync(string repositoryPath, string branch, string newName);

    Task FetchAsync(string repositoryPath, string remote, bool prune, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    Task PushTagsAsync(string repositoryPath, string remote, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    Task PullAsync(string repositoryPath, string remote, string branch, bool rebase,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default);

    Task PushAsync(string repositoryPath, string remote, string branch, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///  Pushes with the options of upstream's push dialog: remote, local and remote branch, force, and tracking.
    /// </summary>
    Task PushAsync(string repositoryPath, PushRequest request, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///  Pulls (merge or rebase) or only fetches, with the options of upstream's pull dialog.
    /// </summary>
    Task PullAsync(string repositoryPath, PullRequest request, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    Task MergeAsync(string repositoryPath, string branch);

    Task AbortMergeAsync(string repositoryPath);

    /// <summary>
    ///  Takes the ours or theirs version of conflicted files and stages them as resolved.
    /// </summary>
    Task ResolveConflictsAsync(string repositoryPath, IReadOnlyList<string> paths, bool ours);

    /// <summary>
    ///  Runs the configured merge tool on one conflicted file (every one when <paramref name="path"/> is empty, as
    ///  upstream's "Start mergetool") and waits until the tool is closed. Throws
    ///  <see cref="GitOperationException"/> when no merge tool is configured, because git would otherwise fall back to a
    ///  terminal tool that cannot run without a console.
    ///  <paramref name="tool"/> chooses another of git's merge tools than the configured one.
    /// </summary>
    Task RunMergeToolAsync(string repositoryPath, string path, string? tool = null);

    /// <summary>
    ///  Opens the configured diff tool on one file: its working-tree changes (or, with <paramref name="staged"/>, its staged
    ///  changes), or its change in <paramref name="commit"/> against the first parent. Returns once git has started the tool.
    ///  <paramref name="tool"/> chooses another of git's diff tools than the configured one.
    /// </summary>
    Task RunDiffToolAsync(string repositoryPath, string path, string? commit, bool staged, string? tool = null);

    /// <summary>
    ///  Restores the files from the index, dropping their unstaged edits. Untracked files are not touched.
    /// </summary>
    Task DiscardChangesAsync(string repositoryPath, IReadOnlyList<string> paths);

    /// <summary>
    ///  Upstream's "Reset file(s) to" (<c>GitModule.CheckoutFiles</c>): the files as <paramref name="revision"/> has them,
    ///  in the index and the working directory.
    /// </summary>
    Task ResetFilesToAsync(string repositoryPath, string revision, IReadOnlyList<string> paths);

    /// <summary>
    ///  Upstream's "Stop tracking this file" (<c>GitModule.StopTrackingFile</c>): removes it from the index, keeping it on disk.
    /// </summary>
    Task StopTrackingAsync(string repositoryPath, string path);

    /// <summary>
    ///  Deletes untracked files from the working tree. Only the given files are removed, never directories.
    /// </summary>
    Task DeleteUntrackedAsync(string repositoryPath, IReadOnlyList<string> paths);

    /// <summary>
    ///  Upstream's <c>GitModule.ResetAllChanges</c>: drops the unstaged edits (<paramref name="onlyWorkTree"/>) or all changes
    ///  (a hard reset), and with <paramref name="clean"/> also deletes the untracked files and directories that are not ignored.
    /// </summary>
    Task ResetAllChangesAsync(string repositoryPath, bool clean, bool onlyWorkTree);

    Task AddRemoteAsync(string repositoryPath, string name, string url);

    Task RemoveRemoteAsync(string repositoryPath, string name);

    /// <summary>
    ///  Forgets worktrees whose folders were deleted.
    /// </summary>
    Task PruneWorktreesAsync(string repositoryPath);

    /// <summary>
    ///  Upstream's <c>Commands.TryRemoveWorktree</c> (645715232): <c>git worktree remove --force</c>, or deleting the folder
    ///  and pruning where git refuses. A folder that holds a repository (<see cref="ManageWorktreeDialog.IsMainWorktreeFolder"/>)
    ///  is refused untouched, as the fallback would delete the repository. Null when removed, otherwise the error.
    /// </summary>
    Task<string?> RemoveWorktreeAsync(string repositoryPath, string worktreePath);

    /// <summary>
    ///  Initializes and updates every submodule (recursively), or only <paramref name="path"/> when given.
    /// </summary>
    Task UpdateSubmodulesAsync(string repositoryPath, string? path, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///  Copies the submodule URLs from .gitmodules to the repository's config, for all submodules or only <paramref name="path"/>.
    /// </summary>
    Task SyncSubmodulesAsync(string repositoryPath, string? path);

    Task RenameRemoteAsync(string repositoryPath, string name, string newName);

    Task SetRemoteUrlAsync(string repositoryPath, string name, string url);

    /// <summary>
    ///  Deletes tag <paramref name="name"/> on <paramref name="remote"/>; the local tag is kept.
    /// </summary>
    Task DeleteRemoteTagAsync(string repositoryPath, string remote, string name,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///  Stashes the working changes, or only <paramref name="paths"/> when given.
    /// </summary>
    Task StashAsync(string repositoryPath, string message, bool includeUntracked, bool keepIndex,
        IReadOnlyList<string>? paths = null);

    /// <summary>
    ///  Upstream's <c>StashStaged</c>: <c>git stash --staged</c>, only the staged changes.
    /// </summary>
    Task StashStagedAsync(string repositoryPath);

    Task ApplyStashAsync(string repositoryPath, string stashName, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    Task PopStashAsync(string repositoryPath, string stashName, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    Task DropStashAsync(string repositoryPath, string stashName);

    /// <summary>
    ///  Creates tag <paramref name="name"/> at <paramref name="commit"/>. An empty <paramref name="message"/> makes a lightweight tag; otherwise the tag is annotated.
    /// </summary>
    Task CreateTagAsync(string repositoryPath, string name, string commit, string message);

    Task DeleteTagAsync(string repositoryPath, string name);

    Task CherryPickAsync(string repositoryPath, string commit);

    Task RevertAsync(string repositoryPath, string commit);

    /// <summary>
    ///  Replays the checked-out branch onto <paramref name="branch"/>.
    /// </summary>
    Task RebaseAsync(string repositoryPath, string branch);

    /// <summary>
    ///  Replays the checked-out branch onto <paramref name="onto"/> after the user edits the todo list: git opens
    ///  <paramref name="editorCommand"/> (see <see cref="GitEditorCommand"/>) with the list, and again for each reworded or
    ///  squashed message. Commits are squashed automatically when git's <c>rebase.autosquash</c> is set, as upstream's
    ///  FormRebase defaults it.
    /// </summary>
    Task RebaseInteractiveAsync(string repositoryPath, string onto, string editorCommand,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///  Upstream's <c>FormRebase</c> rebase: runs <paramref name="arguments"/> (a <c>Commands.Rebase</c>). Git opens
    ///  <paramref name="editorCommand"/> for an interactive rebase's todo list and the messages; without one git keeps each
    ///  message. <paramref name="sequenceEditor"/>, when given, changes the todo list instead of the editor (upstream's
    ///  <c>GIT_SEQUENCE_EDITOR</c> for the grid's edit and reword commit).
    /// </summary>
    Task RunRebaseAsync(string repositoryPath, ArgumentString arguments, string? editorCommand,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default,
        string? sequenceEditor = null);

    Task AbortRebaseAsync(string repositoryPath);

    /// <summary>
    ///  Resumes a stopped rebase. When <paramref name="editorCommand"/> is given, git opens it for the message of a resolved
    ///  commit and of the reworded or squashed steps that follow, as upstream; otherwise git keeps each message.
    /// </summary>
    Task ContinueRebaseAsync(string repositoryPath, string? editorCommand = null);

    /// <summary>
    ///  Drops the commit the rebase stopped at and resumes, opening an editor as <see cref="ContinueRebaseAsync"/> does.
    /// </summary>
    Task SkipRebaseAsync(string repositoryPath, string? editorCommand = null);

    /// <summary>
    ///  Opens the remaining todo list of a stopped interactive rebase in <paramref name="editorCommand"/>.
    /// </summary>
    Task EditRebaseTodoAsync(string repositoryPath, string editorCommand);

    /// <summary>
    ///  Concludes a merge whose conflicts are resolved and staged, opening <paramref name="editorCommand"/> for the message as
    ///  <see cref="ContinueRebaseAsync"/> does.
    /// </summary>
    Task ContinueMergeAsync(string repositoryPath, string? editorCommand = null);

    /// <summary>
    ///  Resumes a stopped <c>git am</c> once the patch's conflicts are resolved (upstream's <c>Commands.Resolved</c>).
    /// </summary>
    Task ContinuePatchAsync(string repositoryPath);

    Task AbortPatchAsync(string repositoryPath);

    /// <summary>
    ///  Starts a bisect (<c>git bisect start</c>); git's messages go to <paramref name="output"/>.
    /// </summary>
    Task StartBisectAsync(string repositoryPath, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///  Marks <paramref name="commit"/> good, bad or skipped, or the checked-out commit when it is null. git then checks out
    ///  the next commit to test and reports it, or the first bad commit, to <paramref name="output"/>.
    /// </summary>
    Task MarkBisectAsync(string repositoryPath, GitBisectOption option, string? commit,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///  Ends the bisect and checks out the branch it started on (<c>git bisect reset</c>).
    /// </summary>
    Task StopBisectAsync(string repositoryPath, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///  Moves the checked-out branch to <paramref name="commit"/>. <paramref name="mode"/> decides what happens to the index and working tree.
    /// </summary>
    Task ResetAsync(string repositoryPath, string commit, ResetMode mode);

    /// <summary>
    ///  Upstream's <c>FormPull.MergeCommitExists</c>: true when a commit of <paramref name="currentBranch"/> not on the remote
    ///  branch is a merge, so a rebase would rebase it. An empty <paramref name="remoteBranch"/> means the branch's
    ///  configured upstream.
    /// </summary>
    Task<bool> RebasesMergeCommitAsync(string repositoryPath, string remote, string remoteBranch, string currentBranch);

    /// <param name="depth">Upstream's "Limit depth": a shallow clone of that many commits; null for the whole history.</param>
    Task CloneAsync(string sourceUrl, string targetPath, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default, int? depth = null);

    /// <summary>
    ///  Upstream's <c>FormClone</c> clone: creates <paramref name="targetPath"/> and runs <paramref name="arguments"/> (a
    ///  <c>Commands.Clone</c>) in it, as upstream runs it in the new folder.
    /// </summary>
    Task RunCloneAsync(string targetPath, ArgumentString arguments, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///  Creates a repository in <paramref name="folder"/>, creating the folder when it does not exist.
    /// </summary>
    Task InitAsync(string folder);
}

public sealed class GitOperationException(string message) : Exception(message)
{
    /// <summary>
    ///  The program that ran (upstream's <c>ExternalOperationException.Command</c>), when known.
    /// </summary>
    public string? Command { get; init; }

    public string? Arguments { get; init; }

    public string? WorkingDirectory { get; init; }

    public int? ExitCode { get; init; }

    /// <summary>
    ///  The program ran in the process window's terminal, which shows why it failed.
    /// </summary>
    public bool IsInTerminal { get; init; }

    /// <summary>
    ///  The failure of <paramref name="arguments"/> run by <paramref name="executable"/>: git's message, else upstream's
    ///  line with the exit code, and the command's details.
    /// </summary>
    public static GitOperationException Failed(IExecutable executable, ArgumentString arguments, ExecutionResult result,
        string? message = null)
    {
        string detail = message ?? result.StandardError.Trim();
        return new GitOperationException(detail.Length > 0
            ? detail
            : $"git {arguments} failed with exit code {result.ExitCode}")
        {
            Command = executable.Command,
            Arguments = arguments.ToString(),
            WorkingDirectory = executable.WorkingDir,
            ExitCode = result.ExitCode,
        };
    }
}

/// <summary>
///  Upstream FormCommit's Options for a commit: <c>--no-verify</c>, the GPG choice (null for git's default, false for
///  <c>--no-gpg-sign</c>, true to sign with <paramref name="GpgKeyId"/> or the default key) and <c>--reset-author</c> for an
///  amend, and <c>--allow-empty</c>, which upstream passes while nothing is staged.
/// </summary>
public sealed record CommitExtras(
    bool NoVerify = false,
    bool? GpgSign = null,
    string GpgKeyId = "",
    bool ResetAuthor = false,
    bool AllowEmpty = false);
