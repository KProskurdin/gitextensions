using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Repository;
using GitUIPluginInterfaces;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's Diff tab (<c>RevisionDiffControl</c>) as upstream's <c>FileStatusDiffCalculator</c> fills it (core
///  <see cref="DiffGroups"/>): the files in groups (each parent, the combined diff, A/B/BASE; the working directory against
///  the index, the index against HEAD), each file's diff, diff tool and window between its group's revisions.
/// </summary>
public partial class MainWindow
{
    private int _diffGroupsVersion;
    private RevisionFileList<CommitFile>? _diffFiles;

    // Upstream's _lastExplicitlySelectedItem, FallbackFollowedFile (the file the grid is filtered by) and _prevDiffItem: the
    // files another commit's list selects, the first one it has.
    private string? _explicitDiffFile;
    private string? _followedDiffFile;
    private string? _previousDiffFile;

    // Whether the list is being filled, so a selection is not the user's.
    private bool _isFillingDiffFiles;

    // Upstream's FileStatusList over the Diff tab's files.
    private void WireDiffFileList()
    {
        _diffFiles = new RevisionFileList<CommitFile>(CommitFilesList, DiffFilesFilterBox, DiffFilesToolbar,
            DiffFilesNoFilesText, _preferences, file => file.Path, file => file.Status, file => file.Group,
            file => file.DiffFile?.DiffStatus ?? DiffBranchStatus.Unknown, oldPath: file => file.DiffFile?.OldPath,
            groupByRevision: true, textSuffix: file => file.DiffFile?.SubmoduleChange)
        {
            Preferred = () => [_explicitDiffFile, _followedDiffFile, _previousDiffFile],
        };
        _diffFiles.Toolbar.RefreshRequested += (_, _) => Run(RefreshArtificialAsync);
        CommitFilesList.SelectionChanged += (_, _) =>
        {
            if (!_isFillingDiffFiles && CommitFilesList.SelectedItem is CommitFile { DiffFile.IsRangeDiff: false } file)
            {
                _explicitDiffFile = file.Path;
            }
        };
    }

    // Upstream's FilterChanged handler: the Diff tab follows the file the grid is filtered by.
    private void FollowFilteredFile()
    {
        string path = _commits.Filter.PathFilter.Trim('"');
        if (!string.IsNullOrWhiteSpace(path))
        {
            _followedDiffFile = path;
            _explicitDiffFile = null;
        }
    }

    private void FillDiffFiles(IReadOnlyList<CommitFile>? files)
    {
        _isFillingDiffFiles = true;
        try
        {
            _diffFiles?.Files = files;
        }
        finally
        {
            _isFillingDiffFiles = false;
        }
    }

    // Upstream's RefreshArtificial, without the rest of the repository.
    private async Task RefreshArtificialAsync()
    {
        if (RepositoryPath is { } path)
        {
            await _repository.RefreshChangesAsync(path);
            ShowSelectionDiff();
        }
    }

    // Called on each selection change, after the selection is tracked.
    private void ShowSelectionDiff()
    {
        int version = ++_diffGroupsVersion;
        IReadOnlyList<CommitRow> selected = SelectedRevisions;
        _diffFiles?.Toolbar.IsRefreshEnabled = selected.Any(row => ArtificialCommits.IsArtificial(row.Hash));
        string grep = _gitGrep;
        bool showSkipWorktree = DiffFilesSettings.ShowSkipWorktree;
        bool showUntracked = DiffFilesSettings.ShowUntracked;
        if (CommitFilesList.SelectedItem is CommitFile previous)
        {
            _previousDiffFile = previous.Path;
        }

        FillDiffFiles(null);
        if (RepositoryPath is not { } path || selected.Count == 0)
        {
            return;
        }

        IReadOnlyList<GitRevision> revisions = [.. selected.Select(Revision)];
        Func<ObjectId, string> describe = RevisionDescriber();
        Run(async () =>
        {
            IReadOnlyList<DiffGroup> groups = await Task.Run(() =>
            {
                GitModule module = GitModules.Open(path);
                return DiffGroups.CalculateAsync(module, revisions, module.GetCurrentCheckout(), describe, grep: grep,
                    showSkipWorktreeFiles: showSkipWorktree, showUntrackedFiles: showUntracked);
            });
            if (version != _diffGroupsVersion)
            {
                return;
            }

            FillDiffFiles(
            [
                .. groups.SelectMany(group => group.Files.Select(file =>
                    new CommitFile(file.Status, file.Path) { Group = group, DiffFile = file, IsSubmodule = file.IsSubmodule }))
            ]);
        });
    }

    // Upstream's ViewChangesAsync: range-diff has cubic runtime and can be slow, so the view says what is going on, and
    // selecting something else cancels it.
    private async Task ShowRangeDiffAsync(DiffView view, string path, DiffGroup group, RevisionDiffFile file)
    {
        // The field changes before the wait, so a range diff started meanwhile cancels this one, not the previous one.
        CancellationTokenSource? previous = _rangeDiffCancellation;
        using CancellationTokenSource cancellation = new();
        _rangeDiffCancellation = cancellation;
        if (previous is not null)
        {
            await previous.CancelAsync();
        }

        string filter = _commits.Filter.PathFilter;
        view.ShowText(file.Path, $"git range-diff {group.First}...{group.Second} -- {filter}");
        try
        {
            IReadOnlyList<DiffLine> lines = await Task.Run(() =>
                DiffGroups.RangeDiffAsync(GitModules.Open(path), group, view.Options, filter, cancellation.Token));
            if (!cancellation.IsCancellationRequested)
            {
                view.ShowDiffLines(file.Path, lines);
            }
        }
        finally
        {
            if (_rangeDiffCancellation == cancellation)
            {
                _rangeDiffCancellation = null;
            }
        }
    }

    private static GitRevision Revision(CommitRow row) => GridRevisions.Revision(row);

    // A file of a group, with the group it is shown in.
    private static (DiffGroup Group, RevisionDiffFile File)? GroupFile(CommitFile file)
        => file is { Group: { } group, DiffFile: { } diffFile } ? (group, diffFile) : null;

    // A file of the "grep" group shows its matches (upstream's ViewGrepAsync), any other file its diff.
    private async Task ShowGroupFileDiffAsync(DiffView view, string path, DiffGroup group, RevisionDiffFile file)
    {
        if (group.IsRangeDiff)
        {
            await ShowRangeDiffAsync(view, path, group, file);
            return;
        }

        if (file.GrepString is { } grep)
        {
            await view.ShowGrepAsync(file.Path, options => Task.Run(() =>
                GitGrep.FileAsync(GitModules.Open(path), group.Second, file.Path, grep, options)));
            return;
        }

        await view.ShowDiffAsync(path, file.Path, file.Path,
            options => DiffGroups.DiffAsync(GitModules.Open(path), group, file, options), FileRevision.Of(group.Second),
            FileStatusList.IsNew(file.Status));
    }

    // Upstream's difftool for a file of a group: between its group's revisions (none for the combined diff).
    private static Task OpenGroupFileInDiffToolAsync(string path, DiffGroup group, RevisionDiffFile file, string? tool)
        => Task.Run(() => GitModules.Open(path).OpenWithDifftool(file.Path, file.OldPath ?? "",
            group.First?.ToString() ?? "", group.Second.ToString(), extraDiffArguments: null, file.IsTracked,
            customTool: tool));
}
