using GitCommands;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Operations;
using GitExtUtils;

namespace GitExtensions.Xplat.Core.Diff;

/// <summary>
///  A file changed between two revisions: its status letter as git's <c>--name-status</c> shows it, its path, the path it
///  had for a rename or copy, and whether git tracks it (a work tree file that is not tracked is diffed against nothing).
/// </summary>
public sealed record RevisionDiffFile(string Status, string Path, string? OldPath, bool IsTracked)
{
    /// <summary>
    ///  Upstream's <c>GitItemStatus.DiffStatus</c> in a BASE group of the diff groups: on which side the file changed.
    /// </summary>
    public DiffBranchStatus DiffStatus { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.GrepString</c>: the git-grep argument a file of the "grep" group matched; null for a
    ///  changed file.
    /// </summary>
    public string? GrepString { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsSubmodule</c>.
    /// </summary>
    public bool IsSubmodule { get; init; }

    public string Display => OldPath is null ? $"{Status} {Path}" : $"{Status} {OldPath} -> {Path}";

    /// <summary>
    ///  Upstream's status image for the file, its side's variant in a BASE group.
    /// </summary>
    public string Image => IsRangeDiff
        ? DiffGroup.RangeDiffIcon
        : SubmoduleImage ?? Repository.FileStatusList.ImageForStatus(IsRenamedAndChanged ? "M" : Status, DiffStatus);

    /// <summary>
    ///  Upstream's <c>GetSubmoduleItemImageKey</c>: a changed submodule's image, by how far it moved and whether it has
    ///  changes of its own; null for a file, and for an added or removed submodule.
    /// </summary>
    public string? SubmoduleImage { get; init; }

    /// <summary>
    ///  Upstream's <c>AddedAndRemovedString</c> of a submodule, such as " (+2 -1)", which the list shows after its name.
    /// </summary>
    public string? SubmoduleChange { get; init; }

    /// <summary>
    ///  A renamed file that also changed (git's similarity below 100), which upstream shows with the image of a change.
    /// </summary>
    public bool IsRenamedAndChanged { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsSkipWorktree</c>.
    /// </summary>
    public bool IsSkipWorktree { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsAssumeUnchanged</c>.
    /// </summary>
    public bool IsAssumeUnchanged { get; init; }

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsRangeDiff</c>: not a file but the range diff item, for display only.
    /// </summary>
    public bool IsRangeDiff { get; init; }

    /// <summary>
    ///  The diff group the file is listed in (upstream's <c>FileStatusItem.FirstRevision</c> and <c>SecondRevision</c>);
    ///  null for a file listed between two revisions without groups.
    /// </summary>
    public DiffGroup? Group { get; init; }
}

/// <summary>
///  Upstream's <c>FormDiff</c> without its window: the files changed from a BASE revision to a compared one (either may be
///  the work tree or the index), a file's diff between them, and their merge base.
/// </summary>
public static class RevisionDiff
{
    // Upstream's texts (FormDiff and the grid's compare items).
    public const string WorkingDirectory = "Working directory";
    public const string CompareToMergeBase = "Compare to merge _base";
    public const string NoRevisionFound = "No revision found.";
    public const string BaseNotSelected = "Base commit for compare is not selected.";
    public const string NoBranchSelected = "No branch is currently selected";
    public const string WorkTreeToItself = "Cannot diff working directory to itself";
    public const string TwoCommitsToCompare = "You must have two commits selected to compare";

    /// <summary>
    ///  Upstream's <c>FormDiff</c> merge base: of the two revisions (an artificial one counts as HEAD), none when either is
    ///  missing or both are the same commit.
    /// </summary>
    public static ObjectId? MergeBase(GitModule module, ObjectId first, ObjectId second)
    {
        ObjectId head = first.IsArtificial || second.IsArtificial ? module.GetCurrentCheckout() : default;
        ObjectId firstMergeId = first.IsArtificial ? head : first;
        ObjectId secondMergeId = second.IsArtificial ? head : second;
        if (firstMergeId.IsZero || secondMergeId.IsZero || firstMergeId == secondMergeId)
        {
            return null;
        }

        ObjectId mergeBase = module.GetMergeBase(firstMergeId, secondMergeId);
        return mergeBase.IsZero ? null : mergeBase;
    }

    /// <summary>
    ///  Upstream's <c>FileStatusList.SetDiffsAsync</c> for two revisions (<c>GetDiffFilesWithUntracked</c>): the changed
    ///  files, with the work tree's untracked files when either side is the work tree. A git error is thrown.
    /// </summary>
    public static IReadOnlyList<RevisionDiffFile> Files(GitModule module, ObjectId first, ObjectId second)
    {
        IReadOnlyList<GitItemStatus> items = module.GetDiffFilesWithUntracked(first.ToString(), second.ToString(),
            StagedStatus.None);
        if (items.FirstOrDefault(item => item.IsStatusOnly && item.ErrorMessage is not null) is { } error)
        {
            throw new GitOperationException(error.ErrorMessage!.Trim());
        }

        return
        [
            .. items.Where(item => !item.IsStatusOnly)
                .Select(item => new RevisionDiffFile(StatusOf(item), item.Name,
                    item.IsRenamed || item.IsCopied ? item.OldName : null,
                    item.IsTracked || (!item.TreeId.IsZero && !second.IsZero))
                {
                    IsSubmodule = item.IsSubmodule
                })
        ];
    }

    /// <summary>
    ///  Upstream's <c>GetItemPatchAsync</c>: <paramref name="file"/>'s diff from <paramref name="first"/> to
    ///  <paramref name="second"/>, with the diff options' arguments, as lines.
    /// </summary>
    public static async Task<IReadOnlyList<DiffLine>> DiffAsync(GitModule module, ObjectId first, ObjectId second,
        RevisionDiffFile file, DiffOptions options, CancellationToken cancellationToken = default)
    {
        if (file.IsSubmodule)
        {
            return await SubmoduleDiff.LinesAsync(module, file.Path, file.OldPath, first, second, cancellationToken);
        }

        if (options.Appearance == GitCommands.Settings.DiffDisplayAppearance.Difftastic && Difftastic.IsEnabled(module))
        {
            return await Difftastic.DiffAsync(module, first, second, file.Path, file.OldPath, file.IsTracked, options,
                cancellationToken);
        }

        if (!file.IsTracked)
        {
            string added = await Task.Run(() => GitDiffService.RunNoIndexDiff(module, file.Path, options), cancellationToken);
            return InlineDifferences.Add(
                options.UsesGitColors ? GitColoring.ParseDiff(added, isGitWordDiff: options.IsGitWordDiff) : DiffParser.Parse(added),
                options);
        }

        // Upstream's PatchHighlightService.GetGitCommandConfiguration.
        IGitCommandConfiguration configuration = options.UsesGitColors
            ? GitColoring.Configuration(module, "diff")
            : GitCommandConfiguration.Default;
        (Patch? patch, string? error) = await module.GetSingleDiffAsync(first, second, file.Path, file.OldPath,
            string.Join(" ", options.Arguments), options.EncodingFor(module), cacheResult: false, file.IsTracked,
            options.UsesGitColors, configuration, cancellationToken);
        if (patch is null && error is { Length: > 0 })
        {
            throw new GitOperationException(error.Trim());
        }

        return InlineDifferences.Add(options.UsesGitColors
            ? GitColoring.ParseDiff(patch?.Text ?? "", isGitWordDiff: options.IsGitWordDiff)
            : DiffParser.Parse(patch?.Text ?? ""), options);
    }

    /// <summary>
    ///  Upstream's <c>PopulateDiffFiles</c>: the directory diff tool cannot start from the work tree (git for Windows fails
    ///  with <c>-R</c>), so it is off then.
    /// </summary>
    public static bool CanOpenDirectoryDiff(ObjectId first) => first != ObjectId.WorkTreeId;

    private static string StatusOf(GitItemStatus item)
        => item.IsNew ? "A"
            : item.IsDeleted ? "D"
            : item.IsRenamed ? "R"
            : item.IsCopied ? "C"
            : "M";
}
