using System.Text;
using GitCommands;
using GitCommands.Git;
using GitCommands.Patches;
using GitExtensions.Extensibility;
using GitExtensions.Extensibility.Git;
using GitExtUtils;

namespace GitExtensions.Xplat.Core.Operations;

/// <summary>
///  Runs write and remote operations with the shared git engine. Commands are built by the upstream builders, so the
///  arguments match what the WinForms app runs.
/// </summary>
public sealed class GitOperations : IGitOperations
{
    private readonly IReadOnlyDictionary<string, string>? _remoteEnvironment;
    private readonly Func<bool> _showStagingErrors;
    private readonly IProgress<GitOutputLine>? _output;
    private readonly CancellationToken _cancellation;

    // Upstream's UpdateIndexCmd: without the setting, git's line ending check (core.safecrlf) does not stop the staging.
    private static readonly ArgumentString _noSafeCrlf = "-c core.safecrlf=false";

    /// <summary>
    ///  <paramref name="askPassExecutable"/> is the app that answers ssh's and git's prompts during remote operations
    ///  (see <see cref="GitAskPass"/>); without it git relies on its credential helpers alone.
    ///  <paramref name="showStagingErrors"/> is upstream's <c>ShowErrorsWhenStagingFiles</c>, read at each staging (by default
    ///  from upstream's settings).
    /// </summary>
    public GitOperations(string? askPassExecutable = null, Func<bool>? showStagingErrors = null)
    {
        _showStagingErrors = showStagingErrors ?? (() => AppSettings.ShowErrorsWhenStagingFiles.Value);
        _remoteEnvironment = askPassExecutable is null ? null : GitAskPass.Environment(askPassExecutable);
    }

    private GitOperations(GitOperations operations, IProgress<GitOutputLine> output, CancellationToken cancellation)
    {
        _remoteEnvironment = operations._remoteEnvironment;
        _showStagingErrors = operations._showStagingErrors;
        _output = output;
        _cancellation = cancellation;
    }

    public IGitOperations WithOutput(IProgress<GitOutputLine> output, CancellationToken cancellationToken)
        => new GitOperations(this, output, cancellationToken);

    // Upstream's GitModule.StageFiles, with NUL between the names, as git reads a name in quotes with its escapes. The
    // deleted files go first: a file can replace a folder of the index only once the folder's files are out of it.
    public Task StageAsync(string repositoryPath, IReadOnlyList<string> paths, Action<int>? processed = null)
        => Task.Run(() =>
        {
            GitModule module = CreateModule(repositoryPath);
            ILookup<bool, string> byExistence = paths.ToLookup(path => IsInWorkingDirectory(module.WorkingDir, path));
            UpdateIndex(new GitArgumentBuilder("update-index") { "--remove", "-z", "--stdin" }, [.. byExistence[false]]);
            UpdateIndex(new GitArgumentBuilder("update-index", gitOptions: _showStagingErrors() ? default : _noSafeCrlf)
                { "--add", "-z", "--stdin" }, [.. byExistence[true]]);
            return;

            void UpdateIndex(ArgumentString command, IReadOnlyList<string> files)
            {
                if (files.Count == 0)
                {
                    return;
                }

                ExecutionResult result = module.GitExecutable.Execute(command,
                    input => input.BaseStream.Write(
                        GitModule.SystemEncoding.GetBytes(string.Concat(files.Select(file => file.TrimEnd('/') + '\0')))),
                    GitModule.SystemEncoding, throwOnErrorExit: false);
                if (!result.ExitedSuccessfully)
                {
                    throw GitOperationException.Failed(module.GitExecutable, command, result);
                }

                processed?.Invoke(files.Count);
            }
        });

    // Upstream's GitModule.UnstageFiles.
    public Task UnstageAsync(string repositoryPath, IReadOnlyList<string> paths, Action<int>? processed = null)
        => RunForFilesAsync(repositoryPath, new GitArgumentBuilder("reset") { "--" }, paths, processed);

    // Upstream's FileViewer builds the patch with PatchManager and applies it to the index the same way.
    // As upstream's FileViewer.StageSelectedLines. Upstream stages lines of an untracked file from the file's text
    // (GetSelectedLinesAsNewPatch); the new shell shows that file as a diff from /dev/null, whose "new file" header already
    // makes the patch add the file. For unstaging, isNewFile turns the header into a change of the staged file.
    public Task StageLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength,
        bool unstage, bool isNewFile = false)
        => Task.Run(() =>
        {
            byte[]? patch = PatchManager.GetSelectedLinesAsPatch(diffText, selectionStart, selectionLength,
                isIndex: unstage,
                Encoding.UTF8, reset: false, isNewFile: unstage && isNewFile, isRenamed: false);
            if (patch is not { Length: > 0 })
            {
                throw new GitOperationException("The selected lines have no added or removed line to apply.");
            }

            ApplyPatch(repositoryPath, patch, new GitArgumentBuilder("apply")
            {
                "--cached", "--index", "--whitespace=nowarn", { unstage, "--reverse" }
            });
        });

    public Task ResetLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength,
        bool staged)
        => Task.Run(() =>
        {
            byte[]? patch = staged
                ? PatchManager.GetSelectedLinesAsPatch(diffText, selectionStart, selectionLength, isIndex: true,
                    Encoding.UTF8, reset: true, isNewFile: false, isRenamed: false)
                : PatchManager.GetResetWorkTreeLinesAsPatch(diffText, selectionStart, selectionLength, Encoding.UTF8);
            ApplyPatch(repositoryPath, patch, new GitArgumentBuilder("apply")
            {
                "--whitespace=nowarn", { staged, "--reverse --index" }
            });
        });

    public Task ApplyLinesAsync(string repositoryPath, string diffText, int selectionStart, int selectionLength,
        bool reverse, bool isNewFile = false, bool isRenamed = false)
        => Task.Run(() =>
        {
            byte[]? patch = reverse
                ? PatchManager.GetResetWorkTreeLinesAsPatch(diffText, selectionStart, selectionLength, Encoding.UTF8)
                : PatchManager.GetSelectedLinesAsPatch(diffText, selectionStart, selectionLength, isIndex: false,
                    Encoding.UTF8, reset: false, isNewFile, isRenamed);
            ApplyPatch(repositoryPath, patch, new GitArgumentBuilder("apply")
            {
                "--3way", "--index", "--whitespace=nowarn"
            });
        });

    // Upstream's ProcessApplyOutput: the patch on git-apply's input; git's output is the error when it fails.
    private void ApplyPatch(string repositoryPath, byte[]? patch, GitArgumentBuilder arguments)
    {
        if (patch is not { Length: > 0 })
        {
            throw new GitOperationException("The selected lines have no added or removed line to apply.");
        }

        GitModule module = CreateModule(repositoryPath);
        ExecutionResult result = module.GitExecutable.Execute(arguments, input => input.BaseStream.Write(patch),
            throwOnErrorExit: false);
        if (!result.ExitedSuccessfully)
        {
            string detail = result.AllOutput.Trim();
            throw GitOperationException.Failed(module.GitExecutable, arguments, result,
                detail.Length > 0 ? detail : $"git apply failed with exit code {result.ExitCode}");
        }
    }

    public Task CommitAsync(string repositoryPath, string message, bool amend, bool signOff, string author,
        CommitExtras? extras = null)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            string messageFile = Path.GetTempFileName();
            try
            {
                File.WriteAllText(messageFile, message);
                ArgumentString commit = Commands.Commit(amend, signOff, author,
                    useExplicitCommitMessage: true,
                    commitMessageFile: messageFile, getPathForGitExecution: module.GetPathForGitExecution,
                    noVerify: extras?.NoVerify ?? false, gpgSign: extras?.GpgSign, gpgKeyId: extras?.GpgKeyId ?? "",
                    allowEmpty: extras?.AllowEmpty ?? false, resetAuthor: extras?.ResetAuthor ?? false);
                await ExecuteAsync(module, commit);
            }
            finally
            {
                File.Delete(messageFile);
            }
        });

    // Upstream's commit without useExplicitCommitMessage: git asks the editor for the message.
    public Task CommitWithEditorAsync(string repositoryPath, bool amend, bool signOff, string author,
        string editorCommand,
        CommitExtras? extras = null)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            ArgumentString commit = Commands.Commit(amend, signOff, author, useExplicitCommitMessage: false,
                commitMessageFile: null, getPathForGitExecution: module.GetPathForGitExecution,
                noVerify: extras?.NoVerify ?? false, gpgSign: extras?.GpgSign, gpgKeyId: extras?.GpgKeyId ?? "",
                allowEmpty: extras?.AllowEmpty ?? false, resetAuthor: extras?.ResetAuthor ?? false);
            await GitOutputRunner.RunAsync(module.WorkingDir, commit, _output ?? NullOutput.Instance, _cancellation,
                GitEditorCommand.Environment(editorCommand));
        });

    // Upstream runs git notes edit in core.editor (a console window for a terminal editor); here git gets the app's editor
    // for this call, as for every editor the new shell asks git for.
    public Task EditNotesAsync(string repositoryPath, string commit, string editorCommand)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            await GitOutputRunner.RunAsync(module.WorkingDir, new GitArgumentBuilder("notes") { "edit", commit },
                NullOutput.Instance, CancellationToken.None, GitEditorCommand.Environment(editorCommand));
        });

    public Task RunCommandsAsync(string repositoryPath, IReadOnlyList<ArgumentString> commands)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            foreach (ArgumentString command in commands)
            {
                await ExecuteAsync(module, command);
            }
        });

    public Task CreateBranchAsync(string repositoryPath, string name, bool checkout, string? startPoint = null)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            ArgumentString create = startPoint is null
                ? Commands.Branch(name, module.GetCurrentCheckout(), checkout)
                : new GitArgumentBuilder(checkout ? "checkout" : "branch")
                {
                    { checkout, "-b" }, name.Trim().Quote(), startPoint.Quote()
                };
            await ExecuteAsync(module, create);
        });

    public Task CheckoutRemoteAsync(string repositoryPath, string remoteBranch)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("checkout") { "--track", remoteBranch.Quote() });

    // Stash is not a git checkout option: like upstream's checkout dialog, the changes are stashed, the branch checked out,
    // and the stash popped (a conflicting pop leaves the stash in place and reports git's message).
    public Task CheckoutAsync(string repositoryPath, string branch,
        LocalChangesAction localChanges = LocalChangesAction.DontChange)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            if (localChanges != LocalChangesAction.Stash)
            {
                await ExecuteAsync(module, Commands.Checkout(branch, localChanges));
                return;
            }

            await ExecuteAsync(module,
                Commands.StashSave(AppSettings.IncludeUntrackedFilesInAutoStash.Value, keepIndex: false,
                    message: $"Checkout of {branch}", selectedFiles: null));
            await ExecuteAsync(module, Commands.Checkout(branch, LocalChangesAction.DontChange));
            await ExecuteAsync(module, new GitArgumentBuilder("stash") { "pop", "-q" });
        });

    public Task DeleteBranchAsync(string repositoryPath, string branch, bool force)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("branch") { force ? "-D" : "-d", branch.Quote() });

    public Task DeleteRemoteBranchAsync(string repositoryPath, string remote, string branch)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("push") { remote.Quote(), "--delete", branch.Quote() });

    public Task RenameBranchAsync(string repositoryPath, string branch, string newName)
        => RunAsync(repositoryPath, _ => Commands.RenameBranch(branch, newName));

    public Task FetchAsync(string repositoryPath, string remote, bool prune, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunRemoteAsync(repositoryPath,
            module => module.FetchCmd(remote, remoteBranch: "", localBranch: "", fetchTags: null,
                pruneRemoteBranches: prune),
            output, cancellationToken);

    public Task PullAsync(string repositoryPath, string remote, string branch, bool rebase,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default)
        => RunRemoteAsync(repositoryPath, module => module.PullCmd(remote, branch, rebase, fetchTags: null), output,
            cancellationToken);

    public Task PushAsync(string repositoryPath, string remote, string branch, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunRemoteAsync(repositoryPath,
            _ => Commands.Push(remote, branch, toBranch: null, ForcePushOptions.DoNotForce, track: true,
                recursiveSubmodules: 0),
            output, cancellationToken);

    public Task PushAsync(string repositoryPath, PushRequest request, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunRemoteAsync(repositoryPath,
            module => request.Kind switch
            {
                PushKind.AllBranches => Commands.PushAll(request.Remote, request.Force, request.Track,
                    request.RecursiveSubmodules),
                PushKind.Tag or PushKind.AllTags => Commands.PushTag(request.Remote, request.Tag,
                    request.Kind == PushKind.AllTags, request.Force),
                PushKind.Multiple => PushRejection.WithForceInMultiple(
                    Commands.PushMultiple(request.Remote, request.Actions ?? []).ToString(), request.Force),

                // As upstream's PushChanges: a local branch's full name, so a tag of the same name is not pushed.
                _ => Commands.Push(request.Remote, module.FormatBranchName(request.LocalBranch),
                    request.RemoteBranch.Length == 0 ? null : request.RemoteBranch, request.Force, request.Track,
                    request.RecursiveSubmodules),
            },
            output, cancellationToken);

    // Upstream's PullCmd has no autostash option; git's own settings, given for this command only, stash and restore the
    // local changes around the merge or rebase.
    public Task PullAsync(string repositoryPath, PullRequest request, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunRemoteAsync(repositoryPath, module =>
        {
            if (request.Action == PullAction.FetchOnly)
            {
                return module.FetchCmd(request.Remote, request.RemoteBranch, request.LocalBranch, request.FetchTags,
                    request.Unshallow, request.Prune, request.PruneTags);
            }

            ArgumentString pull = module.PullCmd(request.Remote, request.RemoteBranch,
                request.Action == PullAction.Rebase, request.FetchTags, request.Unshallow);
            return request.AutoStash
                ? (ArgumentString)$"-c rebase.autoStash=true -c merge.autoStash=true {pull}"
                : pull;
        }, output, cancellationToken);

    public Task PushTagsAsync(string repositoryPath, string remote, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunRemoteAsync(repositoryPath, _ => Commands.PushTag(remote, tag: "", all: true), output, cancellationToken);

    public Task MergeAsync(string repositoryPath, string branch)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            await ExecuteAsync(module, Commands.MergeBranch(branch, allowFastForward: true, squash: false,
                noCommit: false, strategy: "",
                allowUnrelatedHistories: false, mergeCommitFilePath: null, module.GetPathForGitExecution, log: null));
        });

    public Task AbortMergeAsync(string repositoryPath)
        => RunAsync(repositoryPath, _ => Commands.AbortMerge());

    public Task DeleteUntrackedAsync(string repositoryPath, IReadOnlyList<string> paths)
        => RunAsync(repositoryPath, _ =>
        {
            GitArgumentBuilder clean = new("clean") { "-f", "--" };
            foreach (string path in paths)
            {
                clean.Add(path.Quote());
            }

            return clean;
        });

    // Upstream's GitModule.ResetAllChanges, with each step's failure reported instead of ignored.
    public Task ResetAllChangesAsync(string repositoryPath, bool clean, bool onlyWorkTree)
        => Task.Run(() =>
        {
            GitModule module = CreateModule(repositoryPath);
            Execute(module.GitExecutable, onlyWorkTree
                ? new GitArgumentBuilder("checkout") { "--", "." }
                : Commands.Reset(ResetMode.Hard));
            if (clean)
            {
                Execute(module.GitExecutable,
                    Commands.Clean(CleanMode.OnlyNonIgnored, dryRun: false, directories: true));
            }
        });

    public Task AddRemoteAsync(string repositoryPath, string name, string url)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("remote") { "add", name.Quote(), url.Quote() });

    public Task RemoveRemoteAsync(string repositoryPath, string name)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("remote") { "remove", name.Quote() });

    // Same arguments as upstream's GitModule.RenameRemote, with git's error reported.
    public Task RenameRemoteAsync(string repositoryPath, string name, string newName)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("remote") { "rename", name.Quote(), newName.Quote() });

    public Task SetRemoteUrlAsync(string repositoryPath, string name, string url)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("remote") { "set-url", name.Quote(), url.Quote() });

    // Upstream's FormDeleteTag pushes an empty ref to the tag: "push <remote> :refs/tags/<tag>".
    public Task DeleteRemoteTagAsync(string repositoryPath, string remote, string name,
        IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunRemoteAsync(repositoryPath,
            _ => new GitArgumentBuilder("push") { "--progress", remote.Quote(), $":refs/tags/{name}".Quote() },
            output, cancellationToken);

    public Task PruneWorktreesAsync(string repositoryPath)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("worktree") { "prune" });

    public Task<string?> RemoveWorktreeAsync(string repositoryPath, string worktreePath)
        => Task.Run(() => ManageWorktreeDialog.IsMainWorktreeFolder(worktreePath)
            ? string.Format(ManageWorktreeDialog.DeleteMainWorktreeRefused, worktreePath)
            : CreateModule(repositoryPath).TryRemoveWorktree(worktreePath, out string? errorMessage) ? null : errorMessage);

    public Task UpdateSubmodulesAsync(string repositoryPath, string? path, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunRemoteAsync(repositoryPath, _ => Commands.SubmoduleUpdate(path), output, cancellationToken);

    public Task SyncSubmodulesAsync(string repositoryPath, string? path)
        => RunAsync(repositoryPath, _ => Commands.SubmoduleSync(path));

    public Task DiscardChangesAsync(string repositoryPath, IReadOnlyList<string> paths)
        => RunAsync(repositoryPath, _ =>
        {
            GitArgumentBuilder checkout = new("checkout") { "--" };
            foreach (string path in paths)
            {
                checkout.Add(path.Quote());
            }

            return checkout;
        });

    public Task ResetFilesToAsync(string repositoryPath, string revision, IReadOnlyList<string> paths)
        => RunAsync(repositoryPath, _ =>
        {
            GitArgumentBuilder checkout = new("checkout") { revision, "--" };
            foreach (string path in paths)
            {
                checkout.Add(path.Quote());
            }

            return checkout;
        });

    // Upstream's GitModule.StopTrackingFile.
    public Task StopTrackingAsync(string repositoryPath, string path)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("rm") { "--cached", path.ToPosixPath().Quote() });

    public Task ResolveConflictsAsync(string repositoryPath, IReadOnlyList<string> paths, bool ours)
        => Task.Run(() =>
        {
            GitModule module = CreateModule(repositoryPath);
            GitArgumentBuilder checkout = new("checkout") { ours ? "--ours" : "--theirs", "--" };
            GitArgumentBuilder add = new("add") { "--" };
            foreach (string path in paths)
            {
                checkout.Add(path.Quote());
                add.Add(path.Quote());
            }

            Execute(module.GitExecutable, checkout);
            Execute(module.GitExecutable, add);
        });

    public Task RunMergeToolAsync(string repositoryPath, string path, string? tool = null)
        => Task.Run(() =>
        {
            GitModule module = CreateModule(repositoryPath);
            tool ??= module.GetEffectiveSetting("merge.guitool");
            if (tool.Length == 0)
            {
                tool = module.GetEffectiveSetting("merge.tool");
            }

            if (tool.Length == 0)
            {
                throw new GitOperationException(
                    "No merge tool is configured. Set merge.tool in Settings, then try again.");
            }

            // --no-prompt: there is no console to answer git's "Hit return to start" question.
            Execute(module.GitExecutable,
                new GitArgumentBuilder("mergetool")
                {
                    "--no-prompt", $"--tool={tool}".Quote(), "--", { path.Length > 0, path.ToPosixPath().Quote() }
                });
        });

    // Like the merge tool: a configured GUI tool is required, as git's fallback is a terminal program with no console here.
    // git difftool waits for the tool, so it is started and not awaited.
    // Upstream's "Open with difftool" uses the configured tool; its list of all tools passes the chosen one.
    public Task RunDiffToolAsync(string repositoryPath, string path, string? commit, bool staged, string? tool = null)
        => Task.Run(() =>
        {
            GitModule module = CreateModule(repositoryPath);
            tool ??= module.GetEffectiveSetting("diff.guitool");
            if (tool.Length == 0)
            {
                tool = module.GetEffectiveSetting("diff.tool");
            }

            if (tool.Length == 0)
            {
                throw new GitOperationException(
                    "No diff tool is configured. Set diff.tool in Settings, then try again.");
            }

            GitArgumentBuilder arguments = new("difftool")
            {
                "--no-prompt",
                $"--tool={tool}".Quote(),
                { staged && commit is null, "--cached" },
                { commit is not null, $"{commit}^!" },
                "--",
                path.ToPosixPath().Quote()
            };
            IProcess process = module.GitExecutable.Start(arguments, throwOnErrorExit: false);
            _ = process.WaitForExitAsync().ContinueWith(_ => process.Dispose(), TaskScheduler.Default);
        });

    public Task StashAsync(string repositoryPath, string message, bool includeUntracked, bool keepIndex,
        IReadOnlyList<string>? paths = null)
        => RunAsync(repositoryPath,
            _ => Commands.StashSave(includeUntracked, keepIndex, message, selectedFiles: paths));

    public Task StashStagedAsync(string repositoryPath)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("stash") { "--staged" });

    public Task ApplyStashAsync(string repositoryPath, string stashName, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunWithOutputAsync(repositoryPath, new GitArgumentBuilder("stash") { "apply", stashName.QuoteNE() }, output,
            cancellationToken);

    // As upstream's StashPop, no name pops the newest stash.
    public Task PopStashAsync(string repositoryPath, string stashName, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunWithOutputAsync(repositoryPath, new GitArgumentBuilder("stash") { "pop", stashName.QuoteNE() }, output,
            cancellationToken);

    public Task DropStashAsync(string repositoryPath, string stashName)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("stash") { "drop", stashName.Quote() });

    public Task CreateTagAsync(string repositoryPath, string name, string commit, string message)
        => RunAsync(repositoryPath, _ => string.IsNullOrWhiteSpace(message)
            ? new GitArgumentBuilder("tag") { name.Quote(), commit.Quote() }
            : new GitArgumentBuilder("tag")
            {
                "-a",
                name.Quote(),
                "-m",
                message.Quote(),
                commit.Quote()
            });

    public Task DeleteTagAsync(string repositoryPath, string name)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("tag") { "-d", name.Quote() });

    public Task CherryPickAsync(string repositoryPath, string commit)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("cherry-pick") { commit.Quote() });

    public Task ResetAsync(string repositoryPath, string commit, ResetMode mode)
        => RunAsync(repositoryPath, _ => Commands.Reset(mode, commit, quiet: _output is null));

    // Upstream's CalculateRemoteBranchName: the branch named, else the one branch.<name>.merge names, by name-rev.
    public Task<bool> RebasesMergeCommitAsync(string repositoryPath, string remote, string remoteBranch,
        string currentBranch)
        => Task.Run(() =>
        {
            GitModule module = CreateModule(repositoryPath);
            string name = remoteBranch;
            if (name.Length == 0 && module.GetSetting($"branch.{currentBranch}.merge") is { Length: > 0 } merge)
            {
                name = module.GitExecutable.GetOutput(new GitArgumentBuilder("name-rev")
                {
                    "--name-only", merge.QuoteNE(),
                }).Trim();
            }

            return name.Length > 0 && module.ExistsMergeCommit($"{remote}/{name}", currentBranch);
        });

    public Task RevertAsync(string repositoryPath, string commit)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("revert") { "--no-edit", commit.Quote() });

    public Task RebaseAsync(string repositoryPath, string branch)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("rebase") { branch.Quote() });

    public Task RunRebaseAsync(string repositoryPath, ArgumentString arguments, string? editorCommand,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default,
        string? sequenceEditor = null)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            Dictionary<string, string> environment =
                new(editorCommand is null ? [] : GitEditorCommand.Environment(editorCommand));
            if (sequenceEditor is not null)
            {
                environment["GIT_SEQUENCE_EDITOR"] = sequenceEditor;
            }

            await GitOutputRunner.RunAsync(module.WorkingDir,
                editorCommand is null ? (ArgumentString)$"-c core.editor=true {arguments}" : arguments,
                output ?? NullOutput.Instance, cancellationToken, environment);
        }, cancellationToken);

    public Task AbortRebaseAsync(string repositoryPath)
        => RunAsync(repositoryPath, _ => new GitArgumentBuilder("rebase") { "--abort" });

    public Task RebaseInteractiveAsync(string repositoryPath, string onto, string editorCommand,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            ArgumentString rebase = Commands.Rebase(new Commands.RebaseOptions
            {
                BranchName = onto,
                Interactive = true,
                AutoSquash = module.GetEffectiveSetting<bool>("rebase.autosquash") is true,
            });
            await GitOutputRunner.RunAsync(module.WorkingDir, rebase, output ?? NullOutput.Instance, cancellationToken,
                GitEditorCommand.Environment(editorCommand));
        }, cancellationToken);

    public Task ContinueRebaseAsync(string repositoryPath, string? editorCommand = null)
        => RunRebaseStepAsync(repositoryPath, Commands.ContinueRebase(), editorCommand);

    public Task SkipRebaseAsync(string repositoryPath, string? editorCommand = null)
        => RunRebaseStepAsync(repositoryPath, Commands.SkipRebase(), editorCommand);

    public Task EditRebaseTodoAsync(string repositoryPath, string editorCommand)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            await GitOutputRunner.RunAsync(module.WorkingDir, Commands.EditTodoRebase(), _output ?? NullOutput.Instance,
                _cancellation, GitEditorCommand.Environment(editorCommand));
        });

    public Task ContinueMergeAsync(string repositoryPath, string? editorCommand = null)
        => RunRebaseStepAsync(repositoryPath, Commands.ContinueMerge(), editorCommand);

    public Task ContinuePatchAsync(string repositoryPath)
        => RunAsync(repositoryPath, _ => Commands.Resolved());

    public Task AbortPatchAsync(string repositoryPath)
        => RunAsync(repositoryPath, _ => Commands.Abort());

    public Task StartBisectAsync(string repositoryPath, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunWithOutputAsync(repositoryPath, Commands.StartBisect(), output, cancellationToken);

    public Task MarkBisectAsync(string repositoryPath, GitBisectOption option, string? commit,
        IProgress<GitOutputLine>? output = null, CancellationToken cancellationToken = default)
        => RunWithOutputAsync(repositoryPath,
            commit is null
                ? Commands.ContinueBisect(option)
                : Commands.ContinueBisect(option, ObjectId.Parse(commit)),
            output, cancellationToken);

    public Task StopBisectAsync(string repositoryPath, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => RunWithOutputAsync(repositoryPath, Commands.StopBisect(), output, cancellationToken);

    public Task CloneAsync(string sourceUrl, string targetPath, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default, int? depth = null)
        => Task.Run(async () =>
        {
            string fullTarget = Path.GetFullPath(targetPath);
            string parent = Path.GetDirectoryName(fullTarget)
                            ?? throw new InvalidOperationException($"Cannot clone into {targetPath}");
            Directory.CreateDirectory(parent);

            string source = PathUtil.IsLocalFile(sourceUrl) ? sourceUrl.ToPosixPath() : sourceUrl;
            ArgumentString clone = Commands.Clone(source, fullTarget, path => path?.ToPosixPath(), depth: depth);
            if (output is null)
            {
                Execute(new Executable(AppSettings.GitCommand, parent), clone);
            }
            else
            {
                await GitOutputRunner.RunAsync(parent, clone, output, cancellationToken, _remoteEnvironment);
            }
        }, cancellationToken);

    public Task RunCloneAsync(string targetPath, ArgumentString arguments, IProgress<GitOutputLine>? output = null,
        CancellationToken cancellationToken = default)
        => Task.Run(async () =>
        {
            Directory.CreateDirectory(targetPath);
            if (output is null)
            {
                Execute(new Executable(AppSettings.GitCommand, targetPath), arguments);
            }
            else
            {
                await GitOutputRunner.RunAsync(targetPath, arguments, output, cancellationToken, _remoteEnvironment);
            }
        }, cancellationToken);

    public Task InitAsync(string folder)
        => Task.Run(() =>
        {
            string fullPath = Path.GetFullPath(folder);
            Directory.CreateDirectory(fullPath);
            Execute(new Executable(AppSettings.GitCommand, fullPath), new GitArgumentBuilder("init") { "-q" });
        });

    // With an output, git runs through GitOutputRunner so its progress is seen while it runs and it can be stopped, and
    // its prompts are answered by the app.
    private Task RunRemoteAsync(string repositoryPath, Func<GitModule, ArgumentString> build,
        IProgress<GitOutputLine>? output,
        CancellationToken cancellationToken)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            if (output is null)
            {
                Execute(module.GitExecutable, build(module));
            }
            else
            {
                await GitOutputRunner.RunAsync(module.WorkingDir, build(module), output, cancellationToken,
                    _remoteEnvironment);
            }
        }, cancellationToken);

    // With the app's editor, git opens it for the messages of the steps that follow, as upstream does through core.editor.
    // Without one the step runs with core.editor=true, so git keeps each message instead of waiting for an editor nobody
    // sees. (A plain rebase also writes rebase-merge/interactive, so that file cannot tell the two kinds apart.)
    private Task RunRebaseStepAsync(string repositoryPath, ArgumentString step, string? editorCommand)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            if (editorCommand is not null)
            {
                await GitOutputRunner.RunAsync(module.WorkingDir, step, _output ?? NullOutput.Instance, _cancellation,
                    GitEditorCommand.Environment(editorCommand));
                return;
            }

            await ExecuteAsync(module, (ArgumentString)$"-c core.editor=true {step}");
        });

    private static Task RunWithOutputAsync(string repositoryPath, ArgumentString arguments,
        IProgress<GitOutputLine>? output, CancellationToken cancellationToken)
        => Task.Run(
            () => GitOutputRunner.RunAsync(CreateModule(repositoryPath).WorkingDir, arguments,
                output ?? NullOutput.Instance, cancellationToken),
            cancellationToken);

    private Task RunAsync(string repositoryPath, Func<GitModule, ArgumentString> build)
        => Task.Run(async () =>
        {
            GitModule module = CreateModule(repositoryPath);
            await ExecuteAsync(module, build(module));
        });

    // As upstream's BatchUnstageFiles: split by the length of a command line, which on Windows only a few hundred paths reach.
    // The first batch git refuses ends the operation, with git's message.
    // A folder counts only as a submodule: where a tracked file was replaced by a folder, the file is deleted.
    private static bool IsInWorkingDirectory(string workingDirectory, string path)
    {
        string fullPath = Path.Join(workingDirectory, path);
        return File.Exists(fullPath) || new FileInfo(fullPath).LinkTarget is not null
                                     || Path.Exists(Path.Join(fullPath, ".git"));
    }

    private static Task RunForFilesAsync(string repositoryPath, ArgumentString command, IReadOnlyList<string> paths, Action<int>? processed)
        => Task.Run(() =>
        {
            IExecutable git = CreateModule(repositoryPath).GitExecutable;
            foreach (BatchArgumentItem batch in new ArgumentBuilder { command }.BuildBatchArgumentsForFiles(paths))
            {
                Execute(git, batch.Argument);
                processed?.Invoke(batch.BatchItemsCount);
            }
        });

    // Bound to an output (WithOutput), the command runs as upstream's process dialog runs it: shown while it runs, and
    // stopped by the dialog's Abort.
    private Task ExecuteAsync(GitModule module, ArgumentString arguments)
    {
        if (_output is not null)
        {
            return GitOutputRunner.RunAsync(module.WorkingDir, arguments, _output, _cancellation, _remoteEnvironment);
        }

        Execute(module.GitExecutable, arguments);
        return Task.CompletedTask;
    }

    private static void Execute(IExecutable executable, ArgumentString arguments)
    {
        ExecutionResult result = executable.Execute(arguments, throwOnErrorExit: false);
        if (result.ExitedSuccessfully)
        {
            return;
        }

        throw GitOperationException.Failed(executable, arguments, result);
    }

    private static GitModule CreateModule(string path)
        => new(new GitExecutorProvider(new GitDirectoryResolver()), path);
}

/// <summary>
///  Drops git's output when no view shows it.
/// </summary>
internal sealed class NullOutput : IProgress<GitOutputLine>
{
    public static readonly NullOutput Instance = new();

    public void Report(GitOutputLine value)
    {
    }
}
