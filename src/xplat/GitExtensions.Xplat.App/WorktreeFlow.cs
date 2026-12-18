using Avalonia.Controls;
using GitCommands;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Ui;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;
using TaskDialogButton = System.Windows.Forms.TaskDialogButton;
using TaskDialogIcon = System.Windows.Forms.TaskDialogIcon;
using TaskDialogPage = System.Windows.Forms.TaskDialogPage;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>GitUICommands.WorktreeSwitch</c>, <c>WorktreeCreate</c> and <c>WorktreeDelete</c>, which the worktree
///  window, the toolbar's worktree drop-down and the left panel share.
/// </summary>
/// <param name="openRepository">Upstream's <c>FormBrowse.SetWorkingDir</c>: opens a folder in the browse window.</param>
public sealed class WorktreeFlow(
    RepositoryOperationsViewModel actions,
    IAppPreferences preferences,
    Func<string, Task> openRepository)
{
    /// <summary>
    ///  Upstream's <c>WorktreeSwitch</c>: after the question (unless turned off), opens the worktree in the browse window
    ///  when its folder exists. True when it was opened.
    /// </summary>
    public async Task<bool> SwitchAsync(Window owner, string worktreePath)
    {
        if (!await ConfirmWindow.AskAsync(owner, preferences, Confirmation.SwitchWorktree,
                string.Format(UpstreamTranslation.ByText(Confirmations.SwitchWorktreeQuestion), worktreePath), "Open",
                UpstreamTranslation.ByText(ManageWorktreeDialog.SwitchCaption)))
        {
            return false;
        }

        if (!Directory.Exists(worktreePath))
        {
            return false;
        }

        await openRepository(Path.GetFullPath(worktreePath));
        return true;
    }

    /// <summary>
    ///  Upstream's <c>WorktreeCreate</c>: the create window, then the offer to open the new worktree. True when one was
    ///  created.
    /// </summary>
    public async Task<bool> CreateAsync(Window owner, string repositoryPath, string mainWorktreePath)
    {
        if (await new CreateWorktreeWindow(repositoryPath, mainWorktreePath, actions, preferences)
                .ShowDialog<string?>(owner) is not { } directory)
        {
            return false;
        }

        await SwitchAsync(owner, directory);
        return true;
    }

    /// <summary>
    ///  Upstream's <c>WorktreeDelete</c>: refuses the main worktree (065da3680), then after the question removes the
    ///  worktree through git, or deletes its folder and prunes where git refuses (645715232). True when it was deleted.
    /// </summary>
    public async Task<bool> DeleteAsync(Window owner, string repositoryPath, string worktreePath)
    {
        if (ManageWorktreeDialog.IsMainWorktreeFolder(worktreePath))
        {
            await new MessageBoxWindow(new TaskDialogPage
            {
                Text = string.Format(UpstreamTranslation.ByText(ManageWorktreeDialog.DeleteMainWorktreeRefused), worktreePath),
                Caption = UpstreamTranslation.ByText(ManageWorktreeDialog.DeleteCaption),
                Icon = TaskDialogIcon.Error,
                SizeToContent = true,
            }).ShowDialog(owner);
            return false;
        }

        MessageBoxWindow question = new(new TaskDialogPage
        {
            Text = string.Format(UpstreamTranslation.ByText(ManageWorktreeDialog.DeleteQuestion), worktreePath),
            Caption = UpstreamTranslation.ByText(ManageWorktreeDialog.DeleteCaption),
            Heading = UpstreamTranslation.ByText(ManageWorktreeDialog.CannotBeUndone),
            Buttons = { TaskDialogButton.Yes, TaskDialogButton.No },
            Icon = TaskDialogIcon.Warning,
            SizeToContent = true,
        });
        await question.ShowDialog(owner);
        if (question.ChosenButton != TaskDialogButton.Yes)
        {
            return false;
        }

        if (await RemoveAsync(repositoryPath, worktreePath) is { } errorMessage)
        {
            await new MessageBoxWindow(
                $"{string.Format(UpstreamTranslation.ByText(ManageWorktreeDialog.DeleteFailed), worktreePath)}\n{errorMessage}",
                UpstreamTranslation.ByText(ManageWorktreeDialog.Error), MessageBoxButtons.OK, MessageBoxIcon.Error).ShowDialog(owner);
            return false;
        }

        return true;
    }

    /// <summary>
    ///  Upstream's <c>Commands.TryRemoveWorktree</c>, without a question: null when removed, otherwise the error.
    /// </summary>
    public Task<string?> RemoveAsync(string repositoryPath, string worktreePath)
        => actions.RemoveWorktreeAsync(repositoryPath, worktreePath);

    /// <summary>
    ///  Upstream's <c>worktree prune</c>: git forgets the worktrees whose folders are gone.
    /// </summary>
    public Task<bool> PruneAsync(string repositoryPath) => actions.PruneWorktreesAsync(repositoryPath);
}
