using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitCommands;
using GitExtensions.Extensibility;
using GitExtUtils;

namespace GitExtensions.Plugins.DeleteUnusedBranches;

/// <summary>
///  What the view model asks of its window: upstream's message boxes, closing, the plugin's settings and the browse
///  window's refresh.
/// </summary>
public interface IDeleteUnusedBranchesHost
{
    /// <summary>
    ///  A message with OK and upstream's warning or error icon.
    /// </summary>
    void ShowMessage(string text, string caption, bool error);

    /// <summary>
    ///  A question with Yes and No and upstream's warning icon; true for Yes.
    /// </summary>
    bool Confirm(string text, string caption);

    void ShowError(string text, string caption);

    void Close();

    /// <summary>
    ///  Upstream's <c>buttonSettings_Click</c>: closes the window, then opens the plugin's settings.
    /// </summary>
    void OpenPluginSettings();

    /// <summary>
    ///  Upstream's <c>RepoChangedNotifier.Notify</c>.
    /// </summary>
    void NotifyRepositoryChanged();
}

/// <summary>
///  Upstream's <c>DeleteUnusedBranchesForm</c> without a window (PLAN.md principle 6): the branches merged into a branch (or
///  all of them) whose last commit is older than a number of days, optionally on a remote and filtered by a regex, and the
///  refs agentic sessions leave (f00065009), and the deletion of the ticked ones, with upstream's git commands and texts.
/// </summary>
public sealed partial class DeleteUnusedBranchesViewModel : ObservableObject
{
    // Upstream's form texts, by field name.
    private const string DeleteCaptionField = "_deleteCaption";
    private const string DeleteCaptionText = "Delete";
    private const string SelectBranchesToDeleteText = "Select branches to delete using checkboxes in '{0}' column.";
    private const string AreYouSureToDeleteText = "Are you sure to delete {0} selected branches?";
    private const string SessionRefsMayBeInUseText =
        "{0} of them are agentic session refs.\nAI agents may still need these refs, e.g. for the checkpoints of an active session.\nDo not delete them while an agentic session is in progress.";
    private const string DangerousActionText =
        "DANGEROUS ACTION!\nBranches will be deleted on the remote '{0}'. This can not be undone.\nAre you sure you want to continue?";
    private const string DeletingBranchesText = "Deleting branches...";
    private const string DeletingUnmergedBranchesText = "Deleting unmerged branches will result in dangling commits. Use with caution!";
    private const string ChooseBranchesToDeleteText =
        "Choose branches to delete. Only branches that are fully merged in '{0}' will be deleted.";
    private const string PressToSearchText = "Press '{0}' to search for branches to delete.";
    private const string CancelText = "Cancel";
    private const string SearchBranchesText = "Search branches";
    private const string LoadingText = "Loading...";
    private const string BranchesSelectedText = "{0}/{1} branches selected.";

    private readonly IExecutable _git;
    private readonly Func<string> _currentBranch;
    private readonly Func<string> _sessionRefsFilters;
    private readonly IDeleteUnusedBranchesHost _host;
    private readonly Func<string, string, string> _text;
    private readonly GitBranchOutputCommandParser _parser = new();
    private readonly bool _loading;
    private CancellationTokenSource? _refreshCancellation;
    private bool _updatingSelectAll;

    /// <param name="git">The repository's git.</param>
    /// <param name="currentBranch">Upstream's <c>GetSelectedBranch</c>.</param>
    /// <param name="sessionRefsFilters">Upstream's <c>AppSettings.SessionRefsFilters</c>.</param>
    /// <param name="text">Upstream's translation of a field's English text: the field's name, then the text.</param>
    public DeleteUnusedBranchesViewModel(DeleteUnusedBranchesFormSettings settings, IExecutable git, Func<string> currentBranch,
        Func<string> sessionRefsFilters, IDeleteUnusedBranchesHost host, Func<string, string, string>? text = null)
    {
        _git = git;
        _currentBranch = currentBranch;
        _sessionRefsFilters = sessionRefsFilters;
        _host = host;
        _text = text ?? ((_, english) => english);

        // Upstream's OnLoad: the values are set before the change handlers, so opening neither clears the list nor warns
        // about unmerged branches.
        _loading = true;
        MergedInBranch = settings.MergedInBranch;
        DaysOlderThan = settings.DaysOlderThan;
        IncludeRemoteBranches = settings.DeleteRemoteBranchesFromFlag;
        RemoteName = settings.RemoteName;
        UseRegexFilter = settings.UseRegexToFilterBranchesFlag;
        RegexFilter = settings.RegexFilter;
        RegexCaseInsensitive = settings.RegexCaseInsensitiveFlag;
        RegexDoesNotMatch = settings.RegexInvertedFlag;
        IncludeUnmergedBranches = settings.IncludeUnmergedBranchesFlag;
        IncludeSessionRefs = settings.IncludeSessionRefsFlag;
        RefreshText = Text("_searchBranches", SearchBranchesText);
        _loading = false;
        ShowInstructions();
    }

    /// <summary>
    ///  The branches found, each with its check box.
    /// </summary>
    public ObservableCollection<BranchRow> Rows { get; } = [];

    [ObservableProperty]
    public partial decimal? DaysOlderThan { get; set; }

    [ObservableProperty]
    public partial string MergedInBranch { get; set; } = "";

    [ObservableProperty]
    public partial bool IncludeUnmergedBranches { get; set; }

    [ObservableProperty]
    public partial bool IncludeRemoteBranches { get; set; }

    [ObservableProperty]
    public partial string RemoteName { get; set; } = "";

    [ObservableProperty]
    public partial bool UseRegexFilter { get; set; }

    [ObservableProperty]
    public partial string RegexFilter { get; set; } = "";

    [ObservableProperty]
    public partial bool RegexCaseInsensitive { get; set; }

    [ObservableProperty]
    public partial bool RegexDoesNotMatch { get; set; }

    /// <summary>
    ///  Upstream's "Include agentic session refs" (f00065009): the refs <c>SessionRefsFilters</c> names are listed too.
    /// </summary>
    [ObservableProperty]
    public partial bool IncludeSessionRefs { get; set; }

    /// <summary>
    ///  Upstream's header check box, which ticks or clears every row.
    /// </summary>
    [ObservableProperty]
    public partial bool SelectAll { get; set; }

    [ObservableProperty]
    public partial string InstructionText { get; private set; } = "";

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "";

    /// <summary>
    ///  The search button's text: "Search branches", or "Cancel" while it searches.
    /// </summary>
    [ObservableProperty]
    public partial string RefreshText { get; private set; } = "";

    /// <summary>
    ///  Upstream's <c>SetWorkingState</c>: true while branches are deleted.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsWorking { get; private set; }

    public bool IsIdle => !IsWorking;

    /// <summary>
    ///  True once a deletion was started, so the plugin asks the browse window to refresh.
    /// </summary>
    public bool HasDeletedBranch { get; private set; }

    /// <summary>
    ///  True while the branches are searched.
    /// </summary>
    public bool IsRefreshing => _refreshCancellation is not null;

    /// <summary>
    ///  Stops a search that is running, as the window closes.
    /// </summary>
    public void CancelRefresh() => _refreshCancellation?.Cancel();

    partial void OnDaysOlderThanChanged(decimal? value) => ClearResults();

    partial void OnMergedInBranchChanged(string value) => ClearResults();

    partial void OnIncludeRemoteBranchesChanged(bool value) => ClearResults();

    partial void OnRemoteNameChanged(string value) => ClearResults();

    partial void OnUseRegexFilterChanged(bool value) => ClearResults();

    partial void OnRegexFilterChanged(string value) => ClearResults();

    // Upstream's includeUnmergedBranches_CheckedChanged.
    partial void OnIncludeUnmergedBranchesChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        ClearResults();
        if (value)
        {
            _host.ShowMessage(Text("_deletingUnmergedBranches", DeletingUnmergedBranchesText), DeleteCaption, error: false);
        }
    }

    // Upstream's header check box: every row ticked or cleared.
    partial void OnSelectAllChanged(bool value)
    {
        if (_updatingSelectAll)
        {
            return;
        }

        foreach (BranchRow row in Rows)
        {
            row.Delete = value;
        }

        StatusText = DefaultStatus();
    }

    private string DeleteCaption => Text(DeleteCaptionField, DeleteCaptionText);

    private string Text(string field, string english) => _text(field, english);

    private void ShowInstructions()
    {
        InstructionText = string.Format(CultureInfo.CurrentCulture, Text("_chooseBranchesToDelete", ChooseBranchesToDeleteText),
            MergedInBranch);
        StatusText = string.Format(CultureInfo.CurrentCulture, Text("_pressToSearch", PressToSearchText), RefreshText);
    }

    private void ClearResults()
    {
        if (_loading)
        {
            return;
        }

        ShowInstructions();
        Rows.Clear();
        SetSelectAll(false);
    }

    private void SetSelectAll(bool value)
    {
        _updatingSelectAll = true;
        SelectAll = value;
        _updatingSelectAll = false;
    }

    private void OnRowChanged()
    {
        SetSelectAll(Rows.All(row => row.Delete));
        StatusText = DefaultStatus();
    }

    private string DefaultStatus()
        => string.Format(CultureInfo.CurrentCulture, Text("_branchesSelected", BranchesSelectedText),
            Rows.Count(row => row.Delete), Rows.Count);

    // Upstream's RefreshObsoleteBranchesAsync: a second press while the search runs cancels it.
    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (_refreshCancellation is { } running)
        {
            await running.CancelAsync();
            SetRefreshing(null);
            return;
        }

        CancellationTokenSource cancellation = new();
        SetRefreshing(cancellation);
        RefreshContext context = new(
            IncludeRemoteBranches,
            IncludeUnmergedBranches,
            MergedInBranch,
            RemoteName,
            UseRegexFilter ? RegexFilter : null,
            RegexCaseInsensitive,
            RegexDoesNotMatch,
            TimeSpan.FromDays((int)(DaysOlderThan ?? 0)),
            IncludeSessionRefs ? _sessionRefsFilters() : null,
            cancellation.Token);

        List<Branch> branches;
        try
        {
            string currentBranch = _currentBranch();
            branches = await Task.Run(() => GetObsoleteBranches(context, currentBranch).ToList(), cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cancellation.IsCancellationRequested)
        {
            return;
        }

        Rows.Clear();
        foreach (Branch branch in branches)
        {
            BranchRow row = new(branch);
            row.PropertyChanged += (_, _) => OnRowChanged();
            Rows.Add(row);
        }

        SetSelectAll(Rows.All(row => row.Delete));
        SetRefreshing(null);
    }

    private void SetRefreshing(CancellationTokenSource? cancellation)
    {
        _refreshCancellation = cancellation;
        RefreshText = cancellation is null ? Text("_searchBranches", SearchBranchesText) : Text("_cancel", CancelText);
        StatusText = cancellation is null ? DefaultStatus() : Text("_loading", LoadingText);
    }

    // Upstream's GetObsoleteBranches: the branches, then the session refs when asked for, which the "merged into" and regex
    // filters leave alone; each preselected when its last commit is older than the limit. A ref git cannot resolve (a
    // dangling session ref) gets no date rather than ending the list.
    private IEnumerable<Branch> GetObsoleteBranches(RefreshContext context, string currentBranch)
    {
        DateTime oldBranchLimitDate = DateTime.Now - context.ObsolescenceDuration;
        IEnumerable<(string Name, bool IsSessionRef)> candidates =
            GetObsoleteBranchNames(context, currentBranch).Select(name => (name, false));
        if (context.SessionRefsFilters is { } filters)
        {
            candidates = candidates.Concat(SessionRefs.GetRefs(_git, filters).Select(name => (name, true)));
        }

        foreach ((string branchName, bool isSessionRef) in candidates)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            GitArgumentBuilder args = new("log")
            {
                "--pretty=\"format:%ci\n%an\n%s\"",
                "--max-count=1",
                branchName.Quote(),
                "--",
            };

            ExecutionResult log = _git.Execute(args, throwOnErrorExit: false);
            string[] commitLog = log.StandardOutput.Split('\n', StringSplitOptions.TrimEntries);
            DateTime commitDate = DateTime.MinValue;
            if (log.ExitedSuccessfully && commitLog.Length > 0 && !DateTime.TryParse(commitLog[0], out commitDate))
            {
                Trace.WriteLine($"Failed to parse commit date from git log output: '{commitLog[0]}' from {commitLog}");
                commitDate = DateTime.MinValue;
            }

            string authorName = commitLog.Length > 1 ? commitLog[1] : string.Empty;
            string message = commitLog.Length > 2 ? commitLog[2] : string.Empty;

            yield return new Branch(branchName, commitDate, authorName, message, commitDate < oldBranchLimitDate, isSessionRef);
        }
    }

    private IEnumerable<string> GetObsoleteBranchNames(RefreshContext context, string currentBranch)
    {
        RegexOptions options = context.RegexIgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None;
        bool regexMustMatch = !context.RegexDoesNotMatch;

        GitArgumentBuilder args = new("branch")
        {
            "--list",
            { context.RemoteBranches, "-r" },
            { !context.IncludeUnmerged, $"--merged {context.ReferenceBranch}" },
        };

        ExecutionResult result = _git.Execute(args, throwOnErrorExit: false);
        if (!result.ExitedSuccessfully)
        {
            _host.ShowError(result.AllOutput, $"git {args}");
            return [];
        }

        bool withoutRegexFilter = string.IsNullOrEmpty(context.RegexFilter);
        return _parser.GetBranchNames(result.StandardOutput, context.RemoteBranches)
            .Where(branchName => branchName != currentBranch && branchName != context.ReferenceBranch)
            .Where(branchName => (!context.RemoteBranches || branchName.StartsWith(context.RemoteRepositoryName + "/"))
                                 && (withoutRegexFilter
                                     || Regex.IsMatch(branchName, context.RegexFilter ?? "", options) == regexMustMatch));
    }

    // Upstream's Delete_Click.
    [RelayCommand]
    private async Task DeleteAsync()
    {
        List<Branch> selected = [.. Rows.Where(row => row.Delete).Select(row => row.Branch)];
        if (selected.Count == 0)
        {
            // Upstream names the check box column, whose header it leaves empty.
            _host.ShowMessage(string.Format(CultureInfo.CurrentCulture,
                Text("_selectBranchesToDelete", SelectBranchesToDeleteText), string.Empty), DeleteCaption, error: true);
            return;
        }

        List<Branch> sessionRefs = [.. selected.Where(branch => branch.IsSessionRef)];
        string confirmation = string.Format(CultureInfo.CurrentCulture, Text("_areYouSureToDelete", AreYouSureToDeleteText),
            selected.Count);
        if (sessionRefs.Count > 0)
        {
            confirmation += Environment.NewLine + Environment.NewLine + string.Format(CultureInfo.CurrentCulture,
                Text("_sessionRefsMayBeInUse", SessionRefsMayBeInUseText), sessionRefs.Count);
        }

        if (!_host.Confirm(confirmation, DeleteCaption))
        {
            return;
        }

        string remoteName = RemoteName;
        string remoteBranchPrefix = remoteName + "/";
        List<Branch> remoteBranches = IncludeRemoteBranches
            ? [.. selected.Where(branch => !branch.IsSessionRef && branch.Name.StartsWith(remoteBranchPrefix))]
            : [];

        if (remoteBranches.Count > 0
            && !_host.Confirm(string.Format(CultureInfo.CurrentCulture, Text("_dangerousAction", DangerousActionText), remoteName),
                DeleteCaption))
        {
            return;
        }

        HasDeletedBranch = true;
        List<Branch> localBranches = [.. selected.Except(remoteBranches).Except(sessionRefs)];
        bool force = IncludeUnmergedBranches;
        IsWorking = true;
        StatusText = Text("_deletingBranches", DeletingBranchesText);
        List<string> failedSessionRefs = [];
        try
        {
            await Task.Run(() =>
            {
                // One by one, because one may fail.
                foreach (Branch remoteBranch in remoteBranches)
                {
                    _git.GetOutput(new GitArgumentBuilder("push")
                    {
                        remoteName, $":{remoteBranch.Name[remoteBranchPrefix.Length..]}"
                    });
                }

                foreach (Branch localBranch in localBranches)
                {
                    _git.GetOutput(new GitArgumentBuilder("branch") { force ? "-D" : "-d", localBranch.Name });
                }

                // Upstream: a session ref that cannot be deleted does not keep the others.
                foreach (Branch sessionRef in sessionRefs)
                {
                    ExecutionResult result = _git.Execute(SessionRefs.GetDeleteRefArgs(sessionRef.Name), throwOnErrorExit: false);
                    if (!result.ExitedSuccessfully)
                    {
                        failedSessionRefs.Add($"{sessionRef.Name}: {result.StandardError.Trim()}");
                    }
                }
            });
        }
        catch (Exception ex)
        {
            // Upstream reports the failure as a bug report, which the new shell does not have.
            _host.ShowError(ex.Message, DeleteCaption);
        }

        _host.NotifyRepositoryChanged();
        IsWorking = false;
        await RefreshAsync();
        if (failedSessionRefs.Count > 0)
        {
            _host.ShowError(string.Join(Environment.NewLine, failedSessionRefs), DeleteCaption);
        }
    }

    [RelayCommand]
    private void OpenSettings() => _host.OpenPluginSettings();

    [RelayCommand]
    private void Close() => _host.Close();

    private readonly record struct RefreshContext(
        bool RemoteBranches,
        bool IncludeUnmerged,
        string ReferenceBranch,
        string RemoteRepositoryName,
        string? RegexFilter,
        bool RegexIgnoreCase,
        bool RegexDoesNotMatch,
        TimeSpan ObsolescenceDuration,
        string? SessionRefsFilters,
        CancellationToken CancellationToken);
}
