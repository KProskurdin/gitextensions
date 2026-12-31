using Avalonia.Controls;
using GitExtensions.Extensibility.Git;
using GitExtensions.XK.Core.CommitHistory;
using GitExtensions.XK.Core.Scripts;
using GitExtensions.XK.Ui;

namespace GitExtensions.XK.App;

// Upstream FormBrowse's RevisionInfo (the commit info tab or panel, CommitInfoView) and RevisionGpgInfoControl (the GPG
// tab).
public partial class MainWindow
{
    private string? _gpgHash;

    private void WireCommitInfo()
    {
        RevisionInfo.Preferences = _preferences;
        RevisionInfo.ViewModel.ShowBranchesAsLinks = true;
        RevisionInfo.RevisionLinkClicked += (_, revision) => Run(() => GoToRevisionAsync(revision));
        RevisionInfo.AddNotesRequested += (_, _) => AddNotes();
        DetailTabs.SelectionChanged += (_, _) => ShowGpgIfVisible();
    }

    // Upstream's header lists the children the grid has loaded (RevisionGridControl.GetRevisionChildren).
    private void ShowDetails()
    {
        CommitDetails? details = _commits.Details;
        RevisionInfo.RepositoryPath = RepositoryPath;
        RevisionInfo.Show(details, _commits.DetailsError, details is null ? [] : _commits.ChildrenOf(details.Hash));
        ShowGpgTab();
    }

    // Upstream's FormBrowse.RevisionInfo_CommandClicked and RevisionGridControl.GoToRef: the commit, branch or tag is
    // selected in the grid, or with toggleSelection added to or taken from its selection (SetSelectedRevision). A name git
    // does not know gets upstream's "No revision found." when showNoRevisionMessage asks for it, and a commit the grid hides
    // upstream's message for that unless showFilteredMessage is false.
    private async Task GoToRevisionAsync(string revision, bool showNoRevisionMessage = false,
        bool toggleSelection = false, bool showFilteredMessage = true)
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        string? hash = ObjectId.TryParse(revision, out ObjectId id)
            ? id.ToString()
            : await RepositoryScriptContext.ResolveCommitAsync(path, revision);
        if (hash is null)
        {
            if (showNoRevisionMessage)
            {
                ShowError(UpstreamTranslation.ByText(GoToCommit.NoRevisionFound));
            }

            return;
        }

        int index = _commits.VisibleRows.ToList()
            .FindIndex(item => string.Equals(item.Row.Hash, hash, StringComparison.OrdinalIgnoreCase));
        if (toggleSelection && index >= 0 && CommitList.SelectedItems is { } selected)
        {
            object item = CommitList.Items[index]!;
            if (!selected.Contains(item))
            {
                selected.Add(item);
                CommitList.ScrollIntoView(index);
            }
            else
            {
                selected.Remove(item);
            }

            return;
        }

        if (!SelectGridRow(index >= 0 ? index : null) && showFilteredMessage)
        {
            // As upstream, a commit the filters hide, such as a second parent with "first parent only".
            ShowRevisionFiltered(hash);
        }
    }

    // Upstream's AddNotes: the selected commit's notes in git's editor; nothing for an artificial row.
    private void AddNotes()
    {
        if (_commits.Selected is { } row && !ArtificialCommits.IsArtificial(row.Hash))
        {
            RunOnRepository(path => _actions.EditNotesAsync(path, row.Hash));
        }
    }

    // Upstream's MessageBoxes.RevisionFilteredInGrid.
    private void ShowRevisionFiltered(string hash)
        => ShowError(string.Format(UpstreamTranslation.ByText(GoToCommit.RevisionNotVisible), hash[..Math.Min(hash.Length, 8)]));

    // Upstream's FillGpgInfoAsync: the tab is there for real commits while ShowGpgInformation is on, and reads the
    // signatures when it is shown.
    private void ShowGpgTab()
    {
        CommitDetails? details = _commits.Details;
        bool show = details is not null && !ArtificialCommits.IsArtificial(details.Hash) && _preferences.ShowGpgInformation;
        GpgInfoTab.IsVisible = show;
        if (!show && DetailTabs.SelectedItem == GpgInfoTab)
        {
            DetailTabs.SelectedItem = DiffTab;
        }

        ShowGpgIfVisible();
    }

    private void ShowGpgIfVisible()
    {
        if (DetailTabs.SelectedItem != GpgInfoTab || _commits.Details is not { } details || details.Hash == _gpgHash)
        {
            return;
        }

        _gpgHash = details.Hash;
        Run(() => LoadGpgAsync(details.Hash));
    }

    private async Task LoadGpgAsync(string hash)
    {
        // Upstream 35ae6a77f: while verifying, the previous commit's result must not pass for this one's.
        ShowGpg(CommitInfoReader.VerificationPending(UpstreamTranslation.ByText));
        if (RepositoryPath is not { } path || await CommitInfoReader.LoadGpgAsync(path, hash, UpstreamTranslation.ByText) is not { } display
                                           || hash != _gpgHash)
        {
            return;
        }

        ShowGpg(display);
    }

    private void ShowGpg(GpgDisplay display)
    {
        CommitSignImage.Source = UpstreamImages.Named(display.CommitImage);
        CommitGpgText.Text = display.CommitText;
        TagSignImage.Source = UpstreamImages.Named(display.TagImage);
        TagGpgText.Text = display.TagText ?? "";
        bool tag = display.TagText is not null;
        TagSignImage.IsVisible = tag;
        TagGpgText.IsVisible = tag;
        GpgInfo.RowDefinitions[1].Height = tag ? GridLength.Star : new GridLength(0);
    }
}
