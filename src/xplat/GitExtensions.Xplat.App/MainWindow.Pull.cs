using Avalonia.Controls;
using GitCommands;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Platform;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Ui;
using GitUI.ScriptsEngine;
using DialogResult = System.Windows.Forms.DialogResult;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using TaskDialogButton = System.Windows.Forms.TaskDialogButton;
using TaskDialogPage = System.Windows.Forms.TaskDialogPage;

namespace GitExtensions.Xplat.App;

public partial class MainWindow
{
    // git's argument for every remote, which upstream's pull passes for "[ All ]".
    private const string AllRemotesArgument = "--all";

    // Upstream's FormPull.PullChanges, which every pull runs through (the dialog, the toolbar's and the hotkeys' quick
    // pulls, the left panel's fetch and merge or rebase, a rejected push, a submodule's pull): the scripts, a pull's
    // around its fetch's; after a pull that did not fail, the submodules; after one that failed from the remote,
    // upstream's prune offer. One that stopped on conflicts has asked about them by then
    // (RepositoryOperationsViewModel.ConflictPrompts) and runs the scripts after it, too.
    private async Task<PullOutcome> RunPullAsync(string path, PullRequest request, Func<Window> owner)
    {
        bool fetchOnly = request.Action == PullAction.FetchOnly;
        if ((!fetchOnly && !await RunScriptsAsync(ScriptEvent.BeforePull))
            || !await RunScriptsAsync(ScriptEvent.BeforeFetch))
        {
            return PullOutcome.Failed;
        }

        PullOutcome outcome = await PullAutoStashFlow.PullAsync(_actions, _preferences, path, request, owner);
        if (!fetchOnly && outcome == PullOutcome.Pulled)
        {
            await UpdateSubmodulesAfterPullAsync(path);
        }
        else if (!fetchOnly && outcome == PullOutcome.Failed)
        {
            await OfferPruneAfterRejectedPullAsync(path, request.Remote);
        }

        if (outcome != PullOutcome.Failed)
        {
            await RunScriptsAsync(ScriptEvent.AfterFetch);
            if (!fetchOnly)
            {
                await RunScriptsAsync(ScriptEvent.AfterPull);
            }
        }

        return outcome;

        // The selected commits are the shown repository's, not a submodule's.
        Task<bool> RunScriptsAsync(ScriptEvent scriptEvent)
        {
            Window top = TopDialog();
            ScriptHost scripts = top == this
                ? Scripts
                : new ScriptHost(top, _actions, SelectRefAsync, _plugins.ExecuteByName);
            return scripts.RunEventAsync(scriptEvent, path, IsShown(path) ? SelectedHashes : []);
        }
    }

    // Upstream's quick pulls (StartPullDialogAndPullImmediately) run FormPull's pull with the stored "Auto stash"; true
    // when the pull went through (upstream's pullCompleted).
    private async Task<bool> QuickPullAsync(string path, string remote, string branch, bool rebase)
        => await RunPullAsync(path,
            new PullRequest(remote, branch, rebase ? PullAction.Rebase : PullAction.Merge, Prune: false,
                AutoStash: _preferences.AutoStash),
            () => this) == PullOutcome.Pulled;

    // Upstream's HandlePullOnExit: a pull from a remote that failed because the branch's remote ref no longer exists
    // offers to delete the remote's stale remote-tracking branches (Yes, No, Cancel; No by default).
    private async Task OfferPruneAfterRejectedPullAsync(string path, string remote)
    {
        if (!PullDialog.IsRefRemoved(_actions.OutputLines)
            || !await Task.Run(() => GitModules.Open(path).GetRemoteNames().Contains(remote)))
        {
            return;
        }

        MessageBoxWindow question = new(new TaskDialogPage
        {
            Text = UpstreamTranslation.ByText(PullDialog.PruneBranchesBranch),
            Caption = UpstreamTranslation.ByText(PullDialog.PruneBranchesCaption),
            Heading = UpstreamTranslation.ByText(PullDialog.PruneBranchesMainInstruction),
            Buttons = { TaskDialogButton.Yes, TaskDialogButton.No, TaskDialogButton.Cancel },
            DefaultButton = TaskDialogButton.No,
        });
        await question.ShowDialog(TopDialog());
        if (question.ChosenButton == TaskDialogButton.Yes)
        {
            await _actions.RunProgramAsync(string.Format(UpstreamTranslation.ByText(PullDialog.PruneFromCaption), remote),
                AppSettings.GitCommand, PullDialog.PruneArguments(remote), path);
        }
    }

    // Upstream's InitModules: submodules not initialized yet are initialized and updated as Settings > General's "Update
    // submodules on checkout" says, else after its question; otherwise upstream's UpdateSubmodules (as after a checkout).
    private async Task UpdateSubmodulesAfterPullAsync(string path)
    {
        if (!await Task.Run(() => PullDialog.HasUninitializedSubmodules(GitModules.Open(path))))
        {
            await UpdateSubmodulesAfterCheckoutAsync(path);
            return;
        }

        bool initialize = _preferences.UpdateSubmodulesOnCheckout
                          ?? _preferences.DontConfirmUpdateSubmodulesOnCheckout
                          ?? await AskInitializeSubmodulesAsync();
        if (initialize)
        {
            await UpdateSubmodulesAsync(path, submodulePath: null);
        }
    }

    // Upstream's LoadPuttyKey (FormPull) and StartPageant (FormPush): with plink, the PuTTY keys of the remote (every
    // remote for "--all"; none for a URL) are given to Pageant before the command, which an error stops, as upstream's
    // exception does.
    private async Task<bool> LoadPuttyKeysAsync(string path, string remote)
    {
        if (!GitSshHelpers.IsPlink)
        {
            return true;
        }

        IReadOnlyList<string> remotes = remote == AllRemotesArgument ? [.. _repository.Remotes]
            : _repository.Remotes.Contains(remote) ? [remote]
            : [];
        if (await Task.Run(() => Putty.LoadKeys(GitModules.Open(path), remotes, UpstreamTranslation.ByText)) is not
            { } error)
        {
            return true;
        }

        await new ErrorWindow(error).ShowDialog(this);
        return false;
    }

    // Upstream's AskIfSubmodulesShouldBeInitialized.
    private async Task<bool> AskInitializeSubmodulesAsync()
    {
        MessageBoxWindow question = new(UpstreamTranslation.ByText(PullDialog.InitSubmodulesQuestion),
            UpstreamTranslation.ByText(PullDialog.SubmodulesCaption), MessageBoxButtons.YesNo);
        await question.ShowDialog(TopDialog());
        return question.Result == DialogResult.Yes;
    }
}
