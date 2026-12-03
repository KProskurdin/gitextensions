using Avalonia.Controls;
using GitCommands;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's View menu for the revision grid (<c>RevisionGridMenuCommands.GetViewMenuCommands</c>): the branch choices,
///  the grid labels, the commit body, the columns and the sort, and the grid's row colors (<c>RevisionDataGridView</c>): the
///  alternating rows and the tint of the selected commit's author's commits (<c>AuthorRevisionHighlighting</c>).
/// </summary>
public partial class MainWindow
{
    // The author whose commits the grid tints: the selected commit's, or the user's while none is selected.
    private string _highlightedAuthorEmail = "";

    // Upstream's View menu, whose state and choices are the view model's (MVVM.md); what a choice changes in the window.
    private GridViewMenuViewModel NewGridViewMenu() => new(_preferences, _commits, new GridViewMenuServices
    {
        ShowBranches = ShowBranches,
        ApplyFilter = ApplyFilter,
        EditFilter = EditRevisionFilterAsync,
        RefreshRepository = RefreshRepository,
        ShowGridView = ShowGridView,
        ShowAvatarColumn = ShowAvatarSettings,
        ShowBuildStatusColumn = ShowBuildStatusColumn,
        HighlightSelectedBranch = HighlightSelectedBranch,
        ShowError = ex => ShowError(ex.Message),
    });

    private void WireGridView()
    {
        if (ShowAllBranchesMenuItem.Parent is MenuItem view)
        {
            view.SubmenuOpened += (_, _) => GridViewMenu.Refresh();
        }

        CommitList.ContainerPrepared += (_, e) => ShowAuthoredHighlight(e.Container);
        GridViewMenu.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is "" or nameof(GridViewMenuViewModel.ShowStandardToolbar)
                or nameof(GridViewMenuViewModel.ShowFiltersToolbar) or nameof(GridViewMenuViewModel.ShowScriptsToolbar))
            {
                ShowToolbars();
            }
        };

        // Upstream's grid reads the whole history as it is scrolled; here the next commits are read when the grid is
        // scrolled to its end (the browse window has no status bar with a "Load more" button, as upstream's).
        CommitList.AddHandler(ScrollViewer.ScrollChangedEvent, (_, _) => LoadMoreAtEnd());
        CommitList.SelectionChanged += (_, _) =>
        {
            // Upstream's ProcessRevisionSelectionChange: several selected commits leave the highlight as it is.
            if (CommitList.SelectedItems is not { Count: > 1 })
            {
                HighlightAuthor(LatestSelectedItem?.Row.AuthorEmail);
            }
        };
        _repository.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(_repository.UserEmail) && LatestSelectedItem is null)
            {
                HighlightAuthor(null);
            }
        };

        ShowGridView();
    }

    // View > Toolbars: the toolbars the user shows; the scripts toolbar also needs scripts for it.
    private void ShowToolbars()
    {
        MainToolStrip.IsVisible = GridViewMenu.ShowStandardToolbar;
        FilterToolStrip.IsVisible = GridViewMenu.ShowFiltersToolbar;
        UserScriptsPanel.IsVisible = GridViewMenu.ShowScriptsToolbar && UserScriptsPanel.Children.Count > 0;
    }

    // Once less than a screen of rows is left below the shown ones.
    private void LoadMoreAtEnd()
    {
        if (CommitList.Scroll is not { } scroll || !Toolbar.HasMoreCommits || !Toolbar.CanLoadMore
            || scroll.Offset.Y + (2 * scroll.Viewport.Height) < scroll.Extent.Height)
        {
            return;
        }

        Toolbar.LoadMoreCommand.Execute(null);
    }

    // The grid as the View menu and upstream's appearance settings say: the columns, the labels' fill, the alternating rows
    // and the rows' labels and body.
    private void ShowGridView()
    {
        GridColumns columns = _preferences.GridColumns;
        Resources["ShowGraphColumn"] = columns.Graph;
        Resources["ShowAuthorNameColumn"] = columns.AuthorName;
        Resources["ShowDateColumn"] = columns.Date;
        RevisionGridColumns.SetWidths(this, _preferences.RelativeDate);
        Resources["ShowObjectIdColumn"] = columns.ObjectId;
        Resources["ShowNotesColumn"] = _preferences.GridViewOptions.NotesInSeparateColumn;
        Resources["FillRefLabels"] = _preferences.FillRefLabels;
        CommitList.Classes.Set("alternate", _preferences.RevisionGraphDrawAlternateBackColor);
        _commits.ViewOptions = _preferences.GridViewOptions;
        _commits.DrawNonRelativesGray = _preferences.RevisionGraphDrawNonRelativesGray;
        _commits.DrawNonRelativesTextGray = _preferences.RevisionGraphDrawNonRelativesTextGray;
        foreach (Control container in CommitList.GetRealizedContainers())
        {
            ShowAuthoredHighlight(container);
        }
    }

    // Upstream's ProcessRevisionSelectionChange: the selected commit's author, or the user's own commits without a selection.
    private void HighlightAuthor(string? email)
    {
        string author = email ?? _repository.UserEmail;
        if (string.Equals(author, _highlightedAuthorEmail, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _highlightedAuthorEmail = author;
        foreach (Control container in CommitList.GetRealizedContainers())
        {
            ShowAuthoredHighlight(container);
        }
    }

    // Upstream's IsHighlighted, as the other windows' grids (RevisionGridExtras).
    private void ShowAuthoredHighlight(Control container)
        => container.Classes.Set(RevisionGridExtras.AuthoredClass,
            RevisionGridExtras.IsAuthored(container.DataContext, _preferences, _highlightedAuthorEmail));

    // Upstream's ViewSelectedRevisions, which a double-click on the grid runs: a real commit opens in upstream's
    // FormCommitDiff; the artificial rows open nothing; with no selection, upstream's FormLog (LogWindow).
    private void ViewSelectedRevision()
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        if (_commits.Selected is { } row && !ArtificialCommits.IsArtificial(row.Hash))
        {
            new CommitDiffWindow(path, row.Hash).Show(this);
        }
        else if (SelectedRevisions.Count == 0)
        {
            // Upstream's StartCompareRevisionsDialog: FormLog, over the browse window.
            _ = new LogWindow(path, _preferences).ShowDialog(this);
        }
    }
}
