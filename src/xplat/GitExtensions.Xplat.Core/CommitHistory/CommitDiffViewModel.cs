using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Repository;
using GitUIPluginInterfaces;

namespace GitExtensions.Xplat.Core.CommitHistory;

/// <summary>
///  Upstream's <c>CommitDiff</c> without a control (PLAN.md principle 6): a commit's information, its changed files and the
///  selected file's diff, which this owns (<see cref="Diff"/>). Shared by the commit diff window (upstream's
///  <c>FormCommitDiff</c>) and the file history's Commit tab.
/// </summary>
public sealed partial class CommitDiffViewModel : ObservableObject
{
    // Upstream's CommitDiff title.
    public const string TitlePrefix = "Diff";

    private readonly ICommitHistory _history;
    private readonly Func<string, string, Task<IReadOnlyList<CommitFile>>> _readFiles;
    private string? _hash;
    private int _load;

    /// <param name="readFiles">Reads the files of a commit (repository, hash); upstream's diff groups without one.</param>
    public CommitDiffViewModel(ICommitHistory history, DiffViewModel diff,
        Func<string, string, Task<IReadOnlyList<CommitFile>>>? readFiles = null)
    {
        _history = history;
        _readFiles = readFiles ?? ReadGroupedFilesAsync;
        Diff = diff;
    }

    /// <summary>
    ///  The selected file's diff.
    /// </summary>
    public DiffViewModel Diff { get; }

    /// <summary>
    ///  Upstream's text of the control: "Diff - " and the commit's short hash, author date, author and working directory.
    /// </summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = TitlePrefix;

    /// <summary>
    ///  The repository of the commit shown.
    /// </summary>
    [ObservableProperty]
    public partial string RepositoryPath { get; private set; } = "";

    /// <summary>
    ///  What the commit information shows: the commit, or why it could not be read.
    /// </summary>
    [ObservableProperty]
    public partial ShownCommit Info { get; private set; } = new(null, null);

    /// <summary>
    ///  The commit's files, each with its diff group (upstream's <c>FileStatusList.SetDiffs</c>).
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<CommitFile> Files { get; private set; } = [];

    /// <summary>
    ///  The file the list selects in new <see cref="Files"/> when the commit changed it.
    /// </summary>
    public string? FileToSelect { get; private set; }

    /// <summary>
    ///  The file whose diff shows, which the list sets; none clears the diff.
    /// </summary>
    [ObservableProperty]
    public partial CommitFile? SelectedFile { get; set; }

    /// <summary>
    ///  Upstream's <c>SetRevision</c>: the commit as git has it (not as a filtered grid shows its parents), its files, and
    ///  <paramref name="fileToSelect"/> for the list to select when the commit changed it.
    /// </summary>
    public async Task SetRevisionAsync(string repositoryPath, string hash, string? fileToSelect)
    {
        int load = ++_load;
        RepositoryPath = repositoryPath;
        _hash = hash;
        FileToSelect = fileToSelect;
        CommitDetails details;
        IReadOnlyList<CommitFile> files;
        try
        {
            details = await _history.LoadDetailsAsync(repositoryPath, hash);
            files = await _readFiles(repositoryPath, hash);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (load == _load)
            {
                Info = new ShownCommit(null, ex.Message);
                SelectedFile = null;
                Files = [];
            }

            return;
        }

        if (load != _load)
        {
            return;
        }

        Info = new ShownCommit(details, null);

        // A file of the same status and path in another commit is an equal record: it is selected again from none, so its
        // diff is read for this commit.
        Files = [];
        SelectedFile = null;
        Files = files;
        Title = TitleOf(details, repositoryPath);
    }

    /// <summary>
    ///  The commit's files read again, after "Show file differences for all parents" changed.
    /// </summary>
    public Task RefreshFilesAsync()
        => _hash is { } hash ? SetRevisionAsync(RepositoryPath, hash, SelectedFile?.Path) : Task.CompletedTask;

    partial void OnSelectedFileChanged(CommitFile? value) => _ = ShowDiffAsync(value);

    private static string TitleOf(CommitDetails details, string repositoryPath)
    {
        string author = details.Data?.Author ?? details.Author;
        int email = author.LastIndexOf('<');
        string date = details.Data is { } data
            ? data.AuthorDate.LocalDateTime.ToString(CultureInfo.CurrentCulture)
            : details.AuthorDate;
        return string.Join(" - ", TitlePrefix, details.Hash[..Math.Min(details.Hash.Length, 8)], date,
            email > 0 ? author[..email].Trim() : author, repositoryPath.EnsureTrailingPathSeparator());
    }

    // Upstream's DiffFiles.SetDiffs([revision]), whose groups name a revision by its short hash.
    private static Task<IReadOnlyList<CommitFile>> ReadGroupedFilesAsync(string repositoryPath, string hash)
        => Task.Run<IReadOnlyList<CommitFile>>(async () =>
        {
            GitModule module = GitModules.Open(repositoryPath);
            IReadOnlyList<DiffGroup> groups = module.GetRevision(ObjectId.Parse(hash), shortFormat: true) is { } revision
                ? await DiffGroups.CalculateAsync(module, [revision], module.GetCurrentCheckout(), id => id.ToShortString())
                : [];
            return
            [
                .. groups.SelectMany(group => group.Files.Select(file =>
                    new CommitFile(file.Status, file.Path) { Group = group, DiffFile = file, IsSubmodule = file.IsSubmodule }))
            ];
        });

    // An error of the diff's read shows where the commit's information shows, as upstream's control did.
    private async Task ShowDiffAsync(CommitFile? file)
    {
        try
        {
            if (file is { Group: { } group, DiffFile: { } diffFile })
            {
                string repositoryPath = RepositoryPath;
                await Diff.ShowDiffAsync(repositoryPath, file.Path, file.Path,
                    options => DiffGroups.DiffAsync(GitModules.Open(repositoryPath), group, diffFile, options),
                    FileRevision.Of(group.Second), FileStatusList.IsNew(file.Status));
            }
            else if (_hash is { } hash && file is not null)
            {
                await Diff.ShowAsync(RepositoryPath, hash, file.Path, staged: false, file.Path,
                    FileStatusList.IsNew(file.Status));
            }
            else
            {
                Diff.Clear();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Info = new ShownCommit(null, ex.Message);
        }
    }
}

/// <summary>
///  A commit's information as the commit info control shows it: the commit, or the error that kept it from being read, and
///  the children the window's grid knows it has.
/// </summary>
public sealed record ShownCommit(CommitDetails? Details, string? Error, IReadOnlyList<string>? Children = null);
