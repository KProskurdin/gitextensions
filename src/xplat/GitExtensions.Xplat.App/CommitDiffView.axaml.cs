using Avalonia.Controls;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>CommitDiff</c>: a commit's information, its changed files and the selected file's diff, bound to
///  <see cref="CommitDiffViewModel"/>. Shared by the commit diff window (upstream's <c>FormCommitDiff</c>) and the file
///  history's Commit tab. The commit information control is not bound yet, so the view hands it what to show; the file list
///  (its filter, grouping and settings) is the view's, as in <see cref="LogWindow"/>.
/// </summary>
public partial class CommitDiffView : UserControl
{
    private readonly RevisionFileList<CommitFile> _files;

    public CommitDiffView()
    {
        IAppPreferences preferences = AppServices.Preferences;
        ViewModel = new CommitDiffViewModel(
            new GitCommitHistory(() => new CommitDateStyle(preferences.RelativeDate, preferences.ShowAuthorDate),
                links: AppServices.RevisionLinks),
            DiffView.NewViewModel());
        InitializeComponent();
        LayoutRoot.DataContext = ViewModel;
        _files = new RevisionFileList<CommitFile>(DiffFiles, DiffFilesFilterBox, DiffFilesToolbar, DiffFilesNoFilesText,
            preferences, file => file.Path, file => file.Status, file => file.Group,
            file => file.DiffFile?.DiffStatus ?? DiffBranchStatus.Unknown, oldPath: file => file.DiffFile?.OldPath,
            textSuffix: file => file.DiffFile?.SubmoduleChange)
        {
            Preferred = () => [ViewModel.FileToSelect],
        };
        DiffFilesFilterBox.WorkingDirectory = () => ViewModel.RepositoryPath;
        WireFileSettings(preferences);
        DiffFiles.SelectionChanged += (_, _) => ViewModel.SelectedFile = DiffFiles.SelectedItem as CommitFile;
        ViewModel.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(CommitDiffViewModel.Info):
                    CommitInfo.RepositoryPath = ViewModel.RepositoryPath;
                    CommitInfo.Show(ViewModel.Info.Details, ViewModel.Info.Error, []);
                    break;
                case nameof(CommitDiffViewModel.Title):
                    TitleChanged?.Invoke(this, EventArgs.Empty);
                    break;
                case nameof(CommitDiffViewModel.Files):
                    _files.Files = ViewModel.Files;
                    break;
            }
        };

        // Upstream CommitDiff's FileViewer_TopScrollReached and FileViewer_BottomScrollReached.
        DiffText.TopScrollReached += (_, _) =>
        {
            FileListNodes.SelectNeighbourFile(DiffFiles, next: false, item => item is CommitFile);
            DiffText.ScrollToBottom();
        };
        DiffText.BottomScrollReached += (_, _) =>
        {
            FileListNodes.SelectNeighbourFile(DiffFiles, next: true, item => item is CommitFile);
            DiffText.ScrollToTop();
        };
    }

    public CommitDiffViewModel ViewModel { get; }

    /// <summary>
    ///  Raised when <see cref="Title"/> changes, as upstream's <c>TextChanged</c>.
    /// </summary>
    public event EventHandler? TitleChanged;

    /// <inheritdoc cref="CommitDiffViewModel.Title"/>
    public string Title => ViewModel.Title;

    /// <summary>
    ///  The commit information, whose links the host may handle.
    /// </summary>
    public CommitInfoView Info => CommitInfo;

    /// <inheritdoc cref="CommitDiffViewModel.SetRevisionAsync"/>
    public Task SetRevisionAsync(string repositoryPath, string hash, string? fileToSelect)
        => ViewModel.SetRevisionAsync(repositoryPath, hash, fileToSelect);

    // Upstream's settings menu of the list; a commit has no skip-worktree or untracked files to show.
    private void WireFileSettings(IAppPreferences preferences)
    {
        DiffFilesSettingsViewModel settings = new(preferences, new DiffFilesSettingsServices
        {
            RefreshFiles = () => _ = ViewModel.RefreshFilesAsync(),
            ShowFiles = () => { },
            RecalculateGroups = () => _ = ViewModel.RefreshFilesAsync(),
            EditIgnoredFiles = async localExclude =>
            {
                if (TopLevel.GetTopLevel(this) is Window owner)
                {
                    await GitIgnoreWindow.ShowAsync(owner, ViewModel.RepositoryPath, localExclude);
                }
            },
            ShowError = ex =>
            {
                if (TopLevel.GetTopLevel(this) is Window owner)
                {
                    _ = new ErrorWindow(ex.Message).ShowDialog(owner);
                }
            },
        });
        FileListSettingsMenu.Attach(DiffFilesSettingsButton, settings, preferences, hasDiffForAllParents: true, () => false);
        FileListDragSelection.Attach(DiffFiles);
    }
}
