using Avalonia.Controls;
using GitExtensions.Xplat.Core.Operations;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's windows for a pull or a stash that stopped on conflicts (<see cref="IConflictPrompts"/>), over the dialog
///  that ran it.
/// </summary>
public partial class MainWindow : IConflictPrompts
{
    async Task IConflictPrompts.ContinueRebaseAsync(string repositoryPath)
    {
        await ProcessWindowClosedAsync();
        if (IsVisible)
        {
            await NewRebaseWindow(repositoryPath, onto: null, interactive: false, immediately: false)
                .ShowDialog<bool>(TopDialog());
        }
    }

    async Task IConflictPrompts.OfferToResolveConflictsAsync(string repositoryPath, bool offerCommit)
    {
        await ProcessWindowClosedAsync();

        // The process window closes with this one, too.
        if (IsVisible)
        {
            await OfferToResolveConflictsAsync(TopDialog(), repositoryPath, offerCommit);
        }
    }

    // The innermost open dialog, as a window over one further out could not be reached.
    private Window TopDialog()
    {
        Window top = this;
        while (top.OwnedWindows.LastOrDefault(window => window.IsVisible && window.IsDialog) is { } dialog)
        {
            top = dialog;
        }

        return top;
    }
}
