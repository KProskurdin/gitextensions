using Avalonia.Controls;
using Avalonia.Threading;
using GitCommands;
using GitCommands.Config;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  What upstream's <c>RevisionGridControl</c> does in every window that shows it (FormLog, FormFormatPatch, the file
///  history, choose commit) besides its columns: the selected commit's author's commits highlighted, with the author in
///  bold (<c>IsHighlighted</c>, the user's own while nothing is selected), a remote branch's label with a cloud and its
///  remote's color (<c>MessageColumnProvider.GetRemoteNames</c>, <c>GetRemoteColors</c>), and, where asked, HEAD selected
///  when the commits first show (<c>ToBeSelectedObjectIds</c> while nothing is selected). The browse window's grid does
///  the same from its repository's state (<c>MainWindow.GridView.cs</c>).
/// </summary>
internal sealed class RevisionGridExtras
{
    /// <summary>
    ///  The class a row's container has while its commit is highlighted (<c>RevisionGrid.axaml</c> styles it).
    /// </summary>
    public const string AuthoredClass = "authored";

    private readonly ListBox _grid;
    private readonly IAppPreferences _preferences;
    private string? _userEmail;
    private string? _highlightedEmail;

    private RevisionGridExtras(ListBox grid, IAppPreferences preferences)
    {
        _grid = grid;
        _preferences = preferences;
    }

    /// <param name="selectHead">Whether HEAD is selected when the commits first show, as upstream's grid does unless its
    ///  window chooses a commit itself.</param>
    public static RevisionGridExtras Attach(ListBox grid, IAppPreferences preferences, string repositoryPath,
        CommitListViewModel commits, bool selectHead)
    {
        RevisionGridExtras extras = new(grid, preferences);
        grid.ContainerPrepared += (_, e) => extras.Show(e.Container);
        grid.SelectionChanged += (_, _) =>
        {
            // Upstream's ProcessRevisionSelectionChange: several selected commits leave the highlight as it is.
            if (grid.SelectedItems is not { Count: > 1 })
            {
                extras.Highlight((grid.SelectedItem as CommitListItem)?.Row.AuthorEmail);
            }
        };
        if (selectHead)
        {
            commits.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(CommitListViewModel.VisibleRows) && grid.SelectedItem is null
                    && commits.VisibleRows.FirstOrDefault(item => item.Row.Labels?.Any(label => label.Kind == RefKind.Head) == true)
                        is { } head)
                {
                    grid.SelectedItem = head;
                    grid.ScrollIntoView(head);
                }
            };
        }

        // Without them the grid still works: the labels show the remotes' names, the user's commits are not highlighted.
        UiActions.Run(() => extras.ReadRepositoryAsync(repositoryPath), _ => { });
        return extras;
    }

    /// <summary>
    ///  Upstream's <c>IsHighlighted</c>: a commit (not an artificial row) by <paramref name="email"/>, while
    ///  <c>HighlightAuthoredRevisions</c> is on.
    /// </summary>
    public static bool IsAuthored(object? row, IAppPreferences preferences, string? email)
        => preferences.HighlightAuthoredRevisions
           && row is CommitListItem { IsArtificial: false } item
           && !string.IsNullOrWhiteSpace(item.Row.AuthorEmail)
           && string.Equals(item.Row.AuthorEmail, email, StringComparison.OrdinalIgnoreCase);

    // The user's email and the remotes, read from git off the UI thread; a window without a repository (the designer's)
    // has none.
    private async Task ReadRepositoryAsync(string repositoryPath)
    {
        if (repositoryPath.Length == 0)
        {
            return;
        }

        (string email, IReadOnlyList<string> remotes, IReadOnlyDictionary<string, System.Drawing.Color> colors) =
            await Task.Run(() =>
            {
                GitModule module = GitModules.Open(repositoryPath);
                return (module.GetEffectiveSetting(SettingKeyString.UserEmail), (IReadOnlyList<string>)module.GetRemoteNames(),
                    (IReadOnlyDictionary<string, System.Drawing.Color>)module.GetRemoteColors());
            });
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            RefLabelView.SetRemoteNames(_grid, remotes);
            RefLabelView.SetRemoteColors(_grid, colors);
            _userEmail = email;
            Highlight((_grid.SelectedItem as CommitListItem)?.Row.AuthorEmail);
        });
    }

    private void Highlight(string? email)
    {
        _highlightedEmail = email ?? _userEmail;
        foreach (Control container in _grid.GetRealizedContainers())
        {
            Show(container);
        }
    }

    private void Show(Control container)
        => container.Classes.Set(AuthoredClass, IsAuthored(container.DataContext, _preferences, _highlightedEmail));
}
