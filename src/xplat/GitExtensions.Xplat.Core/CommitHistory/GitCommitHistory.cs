using System.Net;
using System.Reactive;
using GitCommands;
using GitCommands.Config;
using GitCommands.ExternalLinks;
using GitCommands.Git;
using GitCommands.Remotes;
using GitCommands.Settings;
using GitExtensions.Extensibility;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;
using GitExtUtils;
using GitUIPluginInterfaces;
using ResourceManager;
using ResourceManager.CommitDataRenders;

namespace GitExtensions.Xplat.Core.CommitHistory;

/// <summary>
///  Reads commits with the shared git engine. Each call runs on the thread pool.
/// </summary>
public sealed class GitCommitHistory : ICommitHistory
{
    private const string DateFormat = "yyyy-MM-dd HH:mm";

    // As upstream: a longer search may take seconds in a big repository, and only the nearest ones matter.
    private const int MaxAncestors = 50;

    private readonly Func<CommitDateStyle> _dateStyle;
    private readonly Func<RevisionSortOrder> _sortOrder;
    private readonly IRevisionLinkStore? _links;
    private readonly Func<FileHistoryOptions> _fileHistory;
    private readonly Func<bool> _showArtificialCommits;
    private readonly Func<bool> _showStashes;
    private readonly Func<bool> _showSessionRefs;
    private readonly bool _showAheadBehind;
    private readonly Func<GridViewOptions> _gridView;

    /// <summary>
    ///  Reads commits; the grid's dates follow <paramref name="dateStyle"/> and the order <paramref name="sortOrder"/>
    ///  (upstream's <c>RevisionSortOrder</c>), asked at each read so a changed setting applies to the next reload
    ///  (upstream's defaults when none is given). The details list the revision links defined in <paramref name="links"/>.
    ///  With <paramref name="showArtificialCommits"/> the first page has upstream's working directory and index rows, and
    ///  with <paramref name="showStashes"/> the stashes are rows of their own (upstream's <c>ShowStashes</c>). The rows get
    ///  their git notes while <paramref name="gridView"/> shows them, and "Show git notes" lists the notes refs' commits too.
    ///  With <paramref name="showSessionRefs"/> all branches include the refs coding agents keep (upstream's
    ///  <c>ShowSessionRefs</c>). With <paramref name="showAheadBehind"/> the branch labels have the ahead and behind arrows,
    ///  which upstream's grid gets only in the browse window (<c>SetAheadBehindDataProvider</c>).
    /// </summary>
    public GitCommitHistory(Func<CommitDateStyle>? dateStyle = null, Func<RevisionSortOrder>? sortOrder = null,
        IRevisionLinkStore? links = null, Func<FileHistoryOptions>? fileHistory = null,
        Func<bool>? showArtificialCommits = null, Func<bool>? showStashes = null, Func<GridViewOptions>? gridView = null,
        Func<bool>? showSessionRefs = null, bool showAheadBehind = false)
    {
        _showAheadBehind = showAheadBehind;
        _showSessionRefs = showSessionRefs ?? (() => false);
        _showArtificialCommits = showArtificialCommits ?? (() => false);
        _showStashes = showStashes ?? (() => false);
        _gridView = gridView ?? (() => new GridViewOptions());
        _links = links;
        _fileHistory = fileHistory ?? (() => new FileHistoryOptions());
        _dateStyle = dateStyle ?? (() => new CommitDateStyle());
        _sortOrder = sortOrder ?? (() => RevisionSortOrder.GitDefault);
    }

    public Task<CommitPage> LoadPageAsync(string repositoryPath, int limit, RevisionFilter? filter = null, int skip = 0)
    {
        CommitDateStyle style = _dateStyle();

        // git applies --skip after the order and the filters, so the next page continues where the loaded ones end.
        bool showStashes = _showStashes();
        GridViewOptions gridView = _gridView();
        string revision = Sorted(filter?.ToRevisionArguments(showStashes, gridView.ShowGitNotes, _showSessionRefs(),
            AppSettings.SessionRefsFilters.Value) ?? "HEAD");
        if (skip > 0)
        {
            revision = $"--skip={skip.ToString(System.Globalization.CultureInfo.InvariantCulture)} {revision}";
        }

        // As upstream: the artificial commits come with the first page, whatever the filter.
        bool artificial = skip == 0 && _showArtificialCommits();
        bool filtered = filter is { HasFilter: true };
        FileHistoryOptions options = _fileHistory();
        return Task.Run(() =>
        {
            (string pathFilter, IReadOnlyDictionary<string, string>? paths) =
                PathFilter(repositoryPath, filter?.PathFilter ?? "", options);
            return ReadPage(repositoryPath, revision, pathFilter, limit, markHead: true, style, artificial, showStashes,
                filter?.ShowReflog == true, gridView.ReadsNotes, filtered) with
            {
                FilePaths = paths
            };
        });
    }

    public Task<CommitDetails> LoadDetailsAsync(string repositoryPath, string hash)
        => Task.Run(() => LoadDetails(repositoryPath, hash));

    public Task<IReadOnlyList<CommitFile>> LoadFilesAsync(string repositoryPath, string hash)
        => Task.Run(() => LoadFiles(repositoryPath, hash));

    public Task<IReadOnlyList<string>> LoadTreeAsync(string repositoryPath, string hash)
        => Task.Run(() => LoadTree(repositoryPath, hash));

    /// <summary>
    ///  The submodules among a commit's tree entries (git's mode 160000), which upstream's <c>GetTreeFiles</c> marks.
    /// </summary>
    public Task<IReadOnlySet<string>> LoadTreeSubmodulesAsync(string repositoryPath, string hash)
        => Task.Run<IReadOnlySet<string>>(() =>
        {
            if (ObjectId.TryParse(hash, out ObjectId id) && id.IsArtificial)
            {
                return CreateModule(repositoryPath).GetTreeFiles(id, full: true)
                    .Where(file => file.IsSubmodule)
                    .Select(file => file.Name)
                    .ToHashSet();
            }

            ExecutionResult result = CreateModule(repositoryPath).GitExecutable.Execute(
                new GitArgumentBuilder("ls-tree") { "-r", "-z", hash }, throwOnErrorExit: false);
            return result.ExitedSuccessfully
                ? result.StandardOutput.Split('\0', StringSplitOptions.RemoveEmptyEntries)
                    .Where(entry => entry.StartsWith("160000 ", StringComparison.Ordinal))
                    .Select(entry => entry[(entry.IndexOf('\t') + 1)..])
                    .ToHashSet()
                : [];
        });

    public Task<CommitPage> LoadFileHistoryAsync(string repositoryPath, string hash, string filePath, int limit)
    {
        CommitDateStyle style = _dateStyle();
        string revision = Sorted(hash);
        FileHistoryOptions options = _fileHistory();
        return Task.Run(() =>
        {
            IReadOnlyDictionary<string, string>? paths = options.FollowRenames
                ? FollowedPaths(repositoryPath, hash, filePath, options.ExactRenamesOnly)
                : null;

            // As upstream's BuildPathFilter: the history of every name the file had, or of the path when none is found.
            string pathFilter = paths is { Count: > 0 }
                ? string.Join(" ", paths.Values.Distinct(StringComparer.Ordinal).Select(path => path.Quote()))
                : filePath.Quote();
            return ReadPage(repositoryPath, revision, pathFilter, limit, markHead: false, style) with
            {
                FilePaths = paths
            };
        });
    }

    // Upstream's RevisionGridControl.BuildPathFilter: a path without quotes or spaces is quoted, one with spaces is several
    // paths and passed as it is, as are quoted ones; one path that is not a folder is followed through its renames when
    // upstream's FollowRenamesInFileHistory says so, and the history is read for every name it had.
    private static (string PathFilter, IReadOnlyDictionary<string, string>? Paths) PathFilter(string repositoryPath,
        string path, FileHistoryOptions options)
    {
        path = path.Trim();
        if (path.Length == 0)
        {
            return ("", null);
        }

        bool multipleArgs = false;
        if (!path.Contains('"') && !path.Contains('\''))
        {
            if (!path.Contains(' '))
            {
                path = path.Quote();
            }
            else
            {
                multipleArgs = true;
            }
        }
        else if (path.Count(c => c == '"') + path.Count(c => c == '\'') > 2)
        {
            multipleArgs = true;
        }

        if (!options.FollowRenames || path.EndsWith('/') || path.EndsWith("/\"", StringComparison.Ordinal) || multipleArgs)
        {
            return (path, null);
        }

        IReadOnlyDictionary<string, string>? paths = FollowedPaths(repositoryPath, "HEAD", path.Trim('"', '\''),
            options.ExactRenamesOnly);
        return paths is { Count: > 0 }
            ? (string.Join(" ", paths.Values.Distinct(StringComparer.Ordinal).Select(name => name.Quote())), paths)
            : (path, null);
    }

    // Upstream's RevisionGridControl.BuildPathFilter: "git log --follow" is not reliable for a history graph, so it only gives
    // the names the file had (the first one listed for each commit); the history is then read for all of them. A folder is
    // not followed.
    private static IReadOnlyDictionary<string, string>? FollowedPaths(string repositoryPath, string hash,
        string filePath,
        bool exactOnly)
    {
        const string ObjectIdPrefix = "????";
        if (filePath.EndsWith('/'))
        {
            return null;
        }

        ExecutionResult result = CreateModule(repositoryPath).GitExecutable.Execute(
            new GitArgumentBuilder("log")
            {
                $"--format=\"{ObjectIdPrefix}%H\"",
                "--name-only",
                "--follow",
                exactOnly ? "--find-renames=\"100%\" --find-copies=\"100%\"" : "--find-renames --find-copies",
                hash,
                "--",
                filePath.Quote(),
            },
            throwOnErrorExit: false);
        if (!result.ExitedSuccessfully)
        {
            return null;
        }

        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        string? commit = null;
        foreach (string line in result.StandardOutput.Split('\n').Select(line => line.TrimEnd('\r')))
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith(ObjectIdPrefix, StringComparison.Ordinal))
            {
                commit = line[ObjectIdPrefix.Length..];
                continue;
            }

            if (commit is not null)
            {
                paths.TryAdd(commit, line);
            }
        }

        return paths;
    }

    public Task<CommitPage> SearchAsync(string repositoryPath, string text, int limit)
    {
        CommitDateStyle style = _dateStyle();
        string sorting = RevisionSorting.Argument(_sortOrder());
        return Task.Run(() => ReadSearch(repositoryPath, text, limit, style, sorting));
    }

    // Upstream's revision reader adds the sort flag of upstream's own setting before the revision; the preference's flag
    // goes after it, and git uses the last one, so the preference applies (the same value in the app).
    private string Sorted(string revision)
        => RevisionSorting.Argument(_sortOrder()) is { Length: > 0 } flag ? $"{flag} {revision}" : revision;

    // git's %at and %ct: seconds since the epoch, shown in local time as the revision reader gives its dates.
    private static DateTime FromUnixSeconds(string seconds)
        => long.TryParse(seconds, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out long value)
            ? DateTimeOffset.FromUnixTimeSeconds(value).LocalDateTime
            : DateTime.MinValue;

    private static CommitPage ReadSearch(string path, string text, int limit, CommitDateStyle style,
        string sorting)
    {
        ExecutionResult result = CreateModule(path).GitExecutable.Execute(
            new GitArgumentBuilder("log")
            {
                "-i",
                { sorting.Length > 0, sorting },
                ("--grep=" + text).Quote(),
                "-n",
                (limit + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                "--format=%H%x09%h%x09%an%x09%at%x09%ct%x09%s",
            },
            throwOnErrorExit: false);
        if (!result.ExitedSuccessfully)
        {
            throw new GitOperationException(result.StandardError.Trim());
        }

        DateTime now = DateTime.Now;
        List<CommitRow> rows = result.StandardOutput
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', 6))
            .Where(parts => parts.Length == 6)
            .Select(parts => new CommitRow(parts[0], parts[1], parts[5], parts[2],
                style.Format(FromUnixSeconds(parts[3]), FromUnixSeconds(parts[4]), now)))
            .ToList();

        return new CommitPage(rows.Take(limit).ToList(), HasMore: rows.Count > limit);
    }

    public Task<IReadOnlyList<BlameLine>> LoadBlameAsync(string repositoryPath, string hash, string filePath,
        BlameOptions? options = null)
    {
        IReadOnlyList<string> flags = (options ?? new BlameOptions()).Arguments;
        return Task.Run(() => LoadBlame(repositoryPath, hash, filePath, flags));
    }

    /// <summary>
    ///  The commit's real parents, as upstream's <c>GetActualRevision</c> reads them: a path filtered grid rewrites the ones
    ///  its rows have.
    /// </summary>
    public Task<IReadOnlyList<string>> LoadParentsAsync(string repositoryPath, string hash)
        => Task.Run<IReadOnlyList<string>>(() =>
        {
            ExecutionResult result = CreateModule(repositoryPath).GitExecutable.Execute(
                new GitArgumentBuilder("rev-list") { "--parents", "-n", "1", hash }, throwOnErrorExit: false);
            return result.ExitedSuccessfully
                ? result.StandardOutput.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1..]
                : [];
        });

    /// <summary>
    ///  Upstream's <c>GitBlameParser.GetOriginalLineInPreviousCommit</c>: where a line of <paramref name="hash"/> was in the
    ///  first of <paramref name="parents"/>.
    /// </summary>
    public Task<int> OriginalLineInPreviousCommitAsync(string repositoryPath, string hash,
        IReadOnlyList<string> parents, string filePath, int line)
        => Task.Run(() =>
        {
            GitRevision revision = new(ObjectId.Parse(hash)) { ParentIds = [.. parents.Select(id => ObjectId.Parse(id))] };
            return new GitUI.UserControls.GitBlameParser(() => CreateModule(repositoryPath))
                .GetOriginalLineInPreviousCommit(revision, filePath, line);
        });

    private static IReadOnlyList<BlameLine> LoadBlame(string path, string hash, string filePath,
        IReadOnlyList<string> flags)
    {
        GitModule module = CreateModule(path);
        ExecutionResult result = module.GitExecutable.Execute(
            new GitArgumentBuilder("blame")
            {
                "--line-porcelain",
                flags,
                hash,
                "--",
                filePath.Quote()
            },
            outputEncoding: GitModule.LosslessEncoding,
            throwOnErrorExit: false);
        if (!result.ExitedSuccessfully)
        {
            throw new GitOperationException(result.StandardError.Trim());
        }

        return BlameParser.Parse(result.StandardOutput, module.FilesEncoding, module.LogOutputEncoding);
    }

    private static IReadOnlyList<CommitFile> LoadFiles(string path, string hash)
    {
        // The working directory's files are its unstaged changes and untracked files; the index's are the staged changes.
        // A merge (a stash too) lists its changes against the first parent, as the diff shows them. Git's raw format
        // gives the modes, of which 160000 is a submodule's.
        GitArgumentBuilder arguments = hash == ArtificialCommits.WorkTreeHash
            ? new GitArgumentBuilder("diff") { "--raw", "--no-color" }
            : hash == ArtificialCommits.IndexHash
                ? new GitArgumentBuilder("diff") { "--cached", "--raw", "--no-color" }
                : new GitArgumentBuilder("show") { "--format=", "--first-parent", "--raw", "--no-color", hash };
        GitModule module = CreateModule(path);
        ExecutionResult result = module.GitExecutable.Execute(arguments, throwOnErrorExit: false);
        if (!result.ExitedSuccessfully)
        {
            throw GitOperationException.Failed(module.GitExecutable, arguments, result, result.StandardError.Trim());
        }

        List<CommitFile> files = result.StandardOutput
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r').Split('\t'))
            .Where(fields => fields.Length >= 2 && fields[0].StartsWith(':'))
            .Select(fields => (Meta: fields[0][1..].Split(' '), Path: fields[^1]))
            .Where(raw => raw.Meta.Length >= 5)
            .Select(raw => new CommitFile(raw.Meta[4][..1], raw.Path)
            {
                IsSubmodule = raw.Meta[0] == SubmoduleMode || raw.Meta[1] == SubmoduleMode
            })
            .ToList();
        if (hash == ArtificialCommits.WorkTreeHash)
        {
            ExecutionResult untracked = module.GitExecutable.Execute(
                new GitArgumentBuilder("ls-files") { "--others", "--exclude-standard", "-z" }, throwOnErrorExit: false);
            files.AddRange(untracked.StandardOutput.Split('\0', StringSplitOptions.RemoveEmptyEntries)
                .Select(file => new CommitFile("?", file)));
        }

        return files;
    }

    // Git's mode of a submodule entry (a commit in the tree).
    private const string SubmoduleMode = "160000";

    /// <summary>
    ///  The paths of a commit's files, read from git each time (upstream's <c>GetFullTree</c> caches its output by the
    ///  arguments alone, so a second repository would get the first one's files).
    /// </summary>
    public static IReadOnlyList<string> LoadTree(string path, string hash)
    {
        // The working directory's and the index's files are not in a tree; upstream reads them from the index. A file with a
        // conflict is there once for each of its versions.
        if (ObjectId.TryParse(hash, out ObjectId id) && id.IsArtificial)
        {
            return
            [
                .. CreateModule(path).GetTreeFiles(id, full: true).Select(file => file.Name).Distinct()
                    .Order(StringComparer.Ordinal)
            ];
        }

        ExecutionResult result = CreateModule(path).GitExecutable.Execute(
            new GitArgumentBuilder("ls-tree") { "-r", "--name-only", "-z", hash },
            throwOnErrorExit: false);
        if (!result.ExitedSuccessfully)
        {
            throw new GitOperationException(result.StandardError.Trim());
        }

        return result.StandardOutput
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    ///  Reads up to <paramref name="limit"/> commits reachable from <paramref name="revision"/>, optionally only those
    ///  that touched <paramref name="pathFilter"/>. Reading stops once one commit beyond the limit is seen, so a long
    ///  history is not loaded in full.
    /// </summary>
    private CommitPage ReadPage(string path, string revision, string pathFilter, int limit, bool markHead,
        CommitDateStyle style, bool artificial = false, bool stashes = false, bool reflog = false, bool notes = false,
        bool filtered = false)
    {
        GitModule module = CreateModule(path);
        if (!module.IsValidGitWorkingDir())
        {
            throw new InvalidOperationException($"Not a git repository: {path}");
        }

        CancellationTokenSource stopReading = new();
        List<GitRevision> revisions = [];
        IObserver<IReadOnlyList<GitRevision>> observer = Observer.Create<IReadOnlyList<GitRevision>>(batch =>
        {
            revisions.AddRange(batch);
            if (revisions.Count > limit)
            {
                stopReading.Cancel();
            }
        });

        // As upstream's grid: the commit a rebase stashed the changes in, shown during the rebase.
        string autostashLabel = ResourceManager.TranslatedStrings.Autostash;
        try
        {
            new RevisionReader(module).GetLog(observer, revisionFilter: revision, pathFilter: pathFilter,
                hasNotes: notes, autostashLabel: autostashLabel, cancellationToken: stopReading.Token);
        }
        catch (OperationCanceledException) when (stopReading.IsCancellationRequested)
        {
            // Expected: the page is full and the rest of the history was not read.
        }

        Dictionary<string, List<RefLabel>> labels = LoadRefLabels(module, _showAheadBehind);
        string? head = markHead ? HeadHash(module) : null;
        DateTime now = DateTime.Now;
        IReadOnlyList<CommitRow> rows = [.. revisions.Take(limit).Select(ToRow)];

        // Upstream's ShowStashes: the stashes before the commits they were made on (the latest one the log lists, as
        // --all includes refs/stash then), with the "untracked files" commits unless the reflog shows them already.
        // With the reflog the log lists the stashes itself, and one a filter hides (a stash is a merge) stays hidden.
        if (stashes && !module.IsBareRepository())
        {
            RevisionReader reader = new(module);
            IReadOnlyList<CommitRow> stashRows =
            [
                .. reader.GetStashes(CancellationToken.None)
                    .Select(stash => ToRow(stash) with { ReflogSelector = stash.ReflogSelector })
            ];
            IReadOnlyDictionary<string, CommitRow> untrackedByStash = new Dictionary<string, CommitRow>();
            if (!reflog)
            {
                IReadOnlyDictionary<string, string> untrackedIds =
                    StashRows.UntrackedCommits(stashRows, AppSettings.MaxStashesWithUntrackedFiles.Value);
                Dictionary<string, CommitRow> untrackedRows = reader
                    .GetRevisionsFromList([.. untrackedIds.Values.Distinct().Select(id => ObjectId.Parse(id))], CancellationToken.None)
                    .Select(ToRow)
                    .ToDictionary(row => row.Hash);
                untrackedByStash = untrackedIds
                    .Where(pair => untrackedRows.ContainsKey(pair.Value))
                    .ToDictionary(pair => pair.Key, pair => untrackedRows[pair.Value]);
            }

            rows = StashRows.Insert(rows, stashRows, untrackedByStash, onlyListed: reflog);
        }

        if (artificial && !module.IsBareRepository())
        {
            // While pages follow, an unfiltered list may still have HEAD on one of them.
            rows = ArtificialCommits.Insert(rows, module.GetEffectiveSetting(SettingKeyString.UserName), head,
                () => Ancestors(module, head), more: revisions.Count > limit && !filtered);
        }

        return new CommitPage(rows, HasMore: revisions.Count > limit) { Head = head };

        CommitRow ToRow(GitRevision r)
        {
            List<RefLabel> refs = labels.TryGetValue(r.ObjectId.ToString(), out List<RefLabel>? found)
                ? [.. found]
                : [];
            if (r.ObjectId.ToString() == head)
            {
                refs.Insert(0, new RefLabel("HEAD", RefKind.Head));
            }

            return new CommitRow(r.ObjectId.ToString(), r.ObjectId.ToShortString(), r.Subject, r.Author ?? "",
                style.Format(r.AuthorDate, r.CommitDate, now),
                r.ParentIds?.Select(id => id.ToString()).ToList() ?? [],
                [.. refs.Where(label => !label.IsBisect).Select(label => label.Name)], refs,
                RevisionTooltips.For(r, refs), r.Body, r.HasMultiLineMessage, r.AuthorEmail, r.AuthorDate,
                r.CommitDate)
            {
                Notes = r.Notes,
            };
        }
    }

    // Upstream's TryGetParents: HEAD's nearest ancestors, among which the artificial commits look for a listed one.
    private static IReadOnlyList<string> Ancestors(GitModule module, string? head)
        => head is null
            ? []
            : module.GitExecutable.Execute(
                    new GitArgumentBuilder("rev-list") { $"--max-count={MaxAncestors}", head }, throwOnErrorExit: false)
                .StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // The commit HEAD points at, which gets the HEAD label wherever it is in the list; null before the first commit.
    private static string? HeadHash(GitModule module)
    {
        ObjectId head = module.GetCurrentCheckout();
        return head.IsZero ? null : head.ToString();
    }

    // Branch and tag labels by the commit they point at; an annotated tag points at the commit it was made on. Other refs
    // (the stash, notes) are not labels.
    // A label also says what upstream's grid draws with it: the checked-out branch, the tracked remote branch, the remote of
    // a remote branch and the ahead and behind arrows (upstream's AheadBehindDataProvider, off with ShowAheadBehindData).
    private static Dictionary<string, List<RefLabel>> LoadRefLabels(GitModule module, bool showAheadBehind)
    {
        ExecutionResult result = module.GitExecutable.Execute(
            new GitArgumentBuilder("for-each-ref")
            {
                "--format=%(refname) %(objectname) %(*objectname) %(upstream) %(upstream:remotename)".Quote()
            },
            throwOnErrorExit: false);
        Dictionary<string, List<RefLabel>> labels = new();
        if (!result.ExitedSuccessfully)
        {
            return labels;
        }

        string current = module.GetSelectedBranch(emptyIfDetached: true);
        IReadOnlyList<string> remotes = [.. module.GetRemoteNames().OrderByDescending(name => name.Length)];
        IReadOnlyDictionary<string, AheadBehindData> aheadBehind =
            (showAheadBehind ? new AheadBehindDataProvider(() => module.GitExecutable).GetData() : null) ??
            new Dictionary<string, AheadBehindData>();
        Dictionary<string, AheadBehindData> aheadBehindByRemote = aheadBehind.Values
            .DistinctBy(data => data.RemoteRef)
            .ToDictionary(data => data.RemoteRef, StringComparer.Ordinal);
        foreach (string line in result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = line.TrimEnd('\r').Split(' ');
            if (parts.Length < 2 || RefLabel.FromRefName(parts[0]) is not { } label)
            {
                continue;
            }

            string upstream = parts.Length > 3 ? parts[3] : "";
            string trackingRemote = parts.Length > 4 ? parts[4] : "";
            label = label.Kind switch
            {
                RefKind.Branch => label with
                {
                    IsCurrent = label.Name == current,
                    Upstream = upstream.StartsWith(GitRefName.RefsRemotesPrefix, StringComparison.Ordinal)
                        ? upstream[GitRefName.RefsRemotesPrefix.Length..]
                        : null,
                    TrackingRemote = trackingRemote.Length > 0 ? trackingRemote : null,
                    AheadBehind = aheadBehind.TryGetValue(label.Name, out AheadBehindData local)
                        ? local.ToDisplay(withCounts: false, reverse: true)
                        : null,
                    Tracking = aheadBehind.TryGetValue(label.Name, out AheadBehindData tracked)
                        ? RefLabelTooltips.LocalTracking(tracked)
                        : null,
                },
                RefKind.RemoteBranch => label with
                {
                    Remote =
                    remotes.FirstOrDefault(remote => label.Name.StartsWith(remote + "/", StringComparison.Ordinal)),
                    AheadBehind = aheadBehindByRemote.TryGetValue(parts[0], out AheadBehindData tracking)
                        ? tracking.ToDisplay(withCounts: false)
                        : null,
                    Tracking = aheadBehindByRemote.TryGetValue(parts[0], out AheadBehindData trackedBy)
                        ? RefLabelTooltips.RemoteTracking(trackedBy)
                        : null,
                },

                // %(*objectname), the commit the tag object points at, is empty for a lightweight tag.
                RefKind.Tag => label with { IsAnnotated = parts.Length > 2 && parts[2].Length > 0 },
                _ => label,
            };

            // origin/HEAD only repeats the remote's default branch.
            if (label.Kind == RefKind.RemoteBranch && label.Name.EndsWith("/HEAD", StringComparison.Ordinal))
            {
                continue;
            }

            string commit = parts.Length > 2 && parts[2].Length > 0 ? parts[2] : parts[1];
            if (!labels.TryGetValue(commit, out List<RefLabel>? names))
            {
                labels[commit] = names = [];
            }

            names.Add(label);
        }

        // Upstream's UpdateSelectedRef: the remote branch the checked-out branch tracks is its merge source.
        string? mergeSource = labels.Values.SelectMany(names => names).FirstOrDefault(label => label.IsCurrent)?.Upstream;
        foreach (List<RefLabel> names in labels.Values)
        {
            int index = names.FindIndex(label => label.Kind == RefKind.RemoteBranch && label.Name == mergeSource);
            if (index >= 0)
            {
                names[index] = names[index] with { IsMergeSource = true };
            }
        }

        return labels;
    }

    private CommitDetails LoadDetails(string path, string hash)
    {
        GitModule module = CreateModule(path);
        if (ArtificialCommits.IsArtificial(hash))
        {
            // Upstream's artificial revisions: the user as author, no dates, the index or HEAD as parent.
            bool workTree = hash == ArtificialCommits.WorkTreeHash;
            ObjectId head = module.GetCurrentCheckout();
            string user =
                $"{module.GetEffectiveSetting(SettingKeyString.UserName)} <{module.GetEffectiveSetting(SettingKeyString.UserEmail)}>";
            ObjectId? parent = workTree ? ObjectId.IndexId : head.IsZero ? null : head;

            // Upstream has no text for them in a repository without commits.
            string message = head.IsZero ? "" : workTree ? ArtificialCommits.WorkTreeSubject : ArtificialCommits.IndexSubject;
            IReadOnlyList<ObjectId> parents = parent is { } id ? [id] : [];
            return new CommitDetails(
                Hash: hash,
                Author: user,
                AuthorDate: "",
                CommitDate: "",
                Parents: parent?.ToShortString() ?? "",
                Message: message,
                Links: [])
            {
                Data = new CommitData(ObjectId.Parse(hash), parents, user, DateTime.Now, user,
                    DateTime.Now, message),
                MessageLines = CommitInfoText.Parse(WebUtility.HtmlEncode(message)),
            };
        }

        // Upstream's commit info reads the message with the notes (CommitDataManager.UpdateBodyAndNotes), which its body
        // renderer shows after the message.
        GitRevision revision = new RevisionReader(module)
                                   .GetRevision(hash, hasNotes: true, throwOnError: true,
                                       cancellationToken: CancellationToken.None)
                               ?? throw new InvalidOperationException($"Commit not found: {hash}");
        CommitData data = new CommitDataManager(() => module).CreateFromRevision(revision, children: null);

        return new CommitDetails(
            Hash: revision.ObjectId.ToString(),
            Author: $"{revision.Author} <{revision.AuthorEmail}>",
            AuthorDate: revision.AuthorDate.ToString(DateFormat),
            CommitDate: revision.CommitDate.ToString(DateFormat),
            Parents: string.Join(", ", (revision.ParentIds ?? []).Select(parent => parent.ToShortString())),
            Message: (revision.Body ?? revision.Subject).TrimEnd(),
            Links: LoadLinks(module, revision, path))
        {
            Data = data,

            // Upstream's commit message, with the hashes of commits in it as links that select them.
            MessageLines = CommitInfoText.Parse(
                new CommitDataBodyRenderer(() => module, new LinkFactory()).Render(data, showRevisionsAsLinks: true)),
        };
    }

    // Upstream's CommitInfo "Related links": the definitions in effect for the repository, applied by upstream's parser to the
    // commit's message and to the branches that point at it, each address once.
    private IReadOnlyList<RevisionLink> LoadLinks(GitModule module, GitRevision revision, string path)
    {
        if (_links is null)
        {
            return [];
        }

        DistributedSettings settings = _links.Open(path);
        ConfiguredLinkDefinitionsProvider definitions = new(new ExternalLinksStorage());
        if (!definitions.Get(settings).Any(definition => definition.Enabled))
        {
            return [];
        }

        revision.Refs =
        [
            .. module.GetRefs(RefsFilter.Heads | RefsFilter.Remotes)
                .Where(reference => reference.ObjectId == revision.ObjectId)
        ];
        GitRevisionExternalLinksParser parser = new(definitions,
            new ExternalLinkRevisionParser(new ConfigFileRemoteSettingsManager(() => module)));
        return
        [
            .. parser.Parse(revision, settings).Distinct()
                .Select(link => new RevisionLink(link.Caption ?? link.Uri, link.Uri))
        ];
    }

    private static GitModule CreateModule(string path)
        => new(new GitExecutorProvider(new GitDirectoryResolver()), path);
}
