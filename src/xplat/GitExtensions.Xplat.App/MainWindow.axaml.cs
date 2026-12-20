using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitCommands;
using GitCommands.Git;
using GitCommands.Remotes;
using GitCommands.Settings;
using GitCommands.Utils;
using GitExtensions.Extensibility.Git;
using GitExtensions.Extensibility.Plugins;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using GitExtensions.Xplat.Core.Diagnostics;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Platform;
using GitExtensions.Xplat.Core.Plugins;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Scripts;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Ui;
using GitUI.ScriptsEngine;
using GitUIPluginInterfaces;
using Microsoft.VisualStudio.Threading;
using DialogResult = System.Windows.Forms.DialogResult;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The browse window: the new shell's version of upstream <c>FormBrowse</c>.
/// </summary>
public partial class MainWindow : Window, ISettingsWindowHost
{
    // Developer aid: when set, the window loads XPLAT_BENCHMARK_COMMITS commits (default 5000), scrolls through them, writes
    // frame times to this file, and the app exits (ScrollBenchmark).
    internal const string BenchmarkEnvironmentVariable = "XPLAT_BENCHMARK";
    private const string BenchmarkCommitsEnvironmentVariable = "XPLAT_BENCHMARK_COMMITS";
    private const int DefaultBenchmarkCommits = 5000;
    private const string RemoteName = "origin";

    // Upstream's FormBisect._bisectStart.
    private const string BisectStartRange = "Mark selected revisions as start bisect range?";

    // Activation refreshes the working-tree status at most this often, so switching windows back and forth stays cheap.
    private static readonly TimeSpan _activationRefreshInterval = TimeSpan.FromSeconds(2);

    private readonly GitDiscoveryResult? _git;
    private readonly GitCommitHistory _history;
    private readonly CommitListViewModel _commits;
    private readonly NavigationHistory _navigationHistory = new();
    private readonly GitRepositoryService _repositoryService;
    private readonly RepositoryViewModel _repository;

    private readonly RepositoryOperationsViewModel _actions = new(new GitOperations(AppServices.AskPassExecutable,
        () => AppServices.Preferences.ShowErrorsWhenStagingFiles));

    private readonly RecentRepositoriesViewModel _recent = new(AppServices.RecentRepositories,
        path => AppServices.Preferences.ShowRepoCurrentBranch ? RecentRepositoryBranches.CurrentBranch(path) : null);

    private readonly ICommitMessageStore _commitMessages = AppServices.CommitMessages;
    private JoinableTask? _commitDraftSaved;
    private readonly IAppPreferences _preferences = AppServices.Preferences;
    private readonly IProcessLauncher _launcher = new SystemProcessLauncher();
    private readonly IFileManager _fileManager;
    private CommitWindow? _commitWindow;

    // The keys held when the toolbar's Push was clicked, as a command is not told of them.
    private KeyModifiers _pushModifiers;
    private ProcessWindow? _processWindow;

    private ScriptHost? _scriptHost;
    private readonly PluginHost _plugins;
    private IReadOnlyList<IGitPlugin>? _loadedPlugins;

    // The repository the plugins are registered with; empty for the dashboard, null before the first registration.
    private string? _pluginRepository;

    // The commit whose tree the File tree tab shows, so the tree is read again only when the selection moves.
    private string? _fileTreeHash;

    // The repository openings not finished yet (IsBusy).
    private int _openings;

    // The folder last asked to open, which a refusal by git (dubious ownership) opens again once it is trusted.
    private string? _requestedPath;
    private int _fileTreeVersion;
    private DateTime _lastActivationRefresh = DateTime.MinValue;

    // Whether a repository opening has started, after which InitialRepository no longer says what the window shows.
    private bool _openingStarted;

    /// <summary>
    ///  The design-time constructor (<see cref="DesignTime"/>): the window's XAML only.
    /// </summary>
    [Obsolete(DesignTime.ConstructorOnly)]
#pragma warning disable CS8618 // The fields the window's data fills stay unset: no code of the window runs.
    public MainWindow() => InitializeComponent();
#pragma warning restore CS8618

    /// <summary>
    ///  The browse window's command state, toolstrip texts and title.
    /// </summary>
    public BrowseToolbarViewModel Toolbar { get; }

    /// <summary>
    ///  The View menu's check marks and choices.
    /// </summary>
    public GridViewMenuViewModel GridViewMenu { get; }

    /// <summary>
    ///  True for the app's own window, which runs upstream's startup check of the settings when it opens; a test's window
    ///  does not.
    /// </summary>
    public bool CheckSettingsAtStartup { get; init; }

    /// <summary>
    ///  True for a window opened after the app started (New Window, a folder from Finder, a plugin's browse dialog): it
    ///  opens <see cref="StartRepository"/> or the dashboard, never the app's command line or the last repository again.
    /// </summary>
    public bool IsAdditional { get; init; }

    /// <summary>
    ///  The repository the window shows or is opening, null for the dashboard: where a folder from Finder goes
    ///  (<see cref="BrowseWindows"/>).
    /// </summary>
    public string? ShownRepository
        => RepositoryPath ?? (_openings > 0 ? _requestedPath : null) ?? (_openingStarted ? null : InitialRepository());

    /// <param name="commandLineVerb">Upstream's command line verb to run instead of browsing (<see cref="CommandLineVerbs"/>):
    ///  the window then only owns the verb's windows, unseen, and closes when the verb is done.</param>
    /// <param name="commandLineDirectory">The folder the command line was given in, which upstream's paths start from.</param>
    public MainWindow(GitDiscoveryResult? git, CommandLineRequest? commandLineVerb = null,
        string? commandLineDirectory = null)
    {
        _git = git;
        _commandLineVerb = commandLineVerb;
        _commandLineDirectory = commandLineDirectory ?? Environment.CurrentDirectory;
        _history = new GitCommitHistory(
            () => new CommitDateStyle(_preferences.RelativeDate, _preferences.ShowAuthorDate),
            () => _preferences.RevisionSortOrder, AppServices.RevisionLinks,
            showArtificialCommits: () => _preferences.RevisionGraphShowArtificialCommits,
            showStashes: () => _preferences.ShowStashes, gridView: () => _preferences.GridViewOptions,
            showSessionRefs: () => _preferences.ShowSessionRefs, showAheadBehind: true);
        _repositoryService = new GitRepositoryService(RefSorting);
        _commits = new CommitListViewModel(_history);
        _repository = new RepositoryViewModel(_repositoryService);
        _actions.EditorCommand = AppServices.EditorCommand;
        _fileManager = new SystemFileManager(_launcher, HostPlatform.Current);
        _plugins = new PluginHost(this, _actions, plugin => Run(() => ShowSettingsAsync(plugin, pluginsPage: true)),
            ShowCommitWindow) { NewCloneWindow = (url, changed) => NewCloneWindow(url, changed), Flows = this };
        _plugins.BrowseRepo = this;
        Toolbar = new BrowseToolbarViewModel(_commits, _repository, _actions, _recent, _preferences,
            gitAvailable: _git?.Status != GitDiscoveryStatus.NotFound, UpstreamTranslation.ByText, AppServices.DiffMergeTools)
        {
            Window = this, AccessKeyText = UpstreamTranslation.WithAccessKey,
        };
        GridViewMenu = NewGridViewMenu();
        InitializeComponent();
        if (commandLineVerb is not null)
        {
            HideAsCommandLineHost();
        }
        else
        {
            WindowPlacementTracker.Attach(this, "Xplat.MainWindow");
            BrowseWindows.Add(this);

            // On macOS the menus are in the system menu bar (PLAN.md section 9, question 15), copied from the window's,
            // with New Window first where the app keeps its windows in one process (BrowseWindows).
            if (OperatingSystem.IsMacOS())
            {
                SystemMenuBar.Show(this, MainMenu,
                    BrowseWindows.InProcess
                        ? [BrowseWindows.ViewModel.NewWindowEntry(BrowseWindows.NewWindowGesture)]
                        : null);
            }
        }

        // The parts bound to another view model get it before the window's is set, so their compiled bindings never see
        // the toolbar's (a binding of another type throws).
        ViewMenu.DataContext = GridViewMenu;
        DashboardRepositories.DataContext = Dashboard;

        // The commands' state, the toolstrip's texts and the title (PLAN.md section 12.6 step 4). A context menu and a
        // flyout's items get their data context only when they open (MVVM.md), so theirs are set here.
        DataContext = Toolbar;
        CommitContextMenu.DataContext = Toolbar;
        BranchTreeContextMenu.DataContext = Toolbar;
        Toolbar.TreeMenu.Attach(_actions, this);
        Toolbar.TreeMenu.Read = RepoObjectMenuState;
        if (PullButton.Flyout is MenuFlyout pullMenu)
        {
            foreach (Control item in pullMenu.Items.OfType<Control>())
            {
                item.DataContext = Toolbar;
            }
        }

        ShowSortMenus();
        ShowGridTooltips();
        ShowAvatarSettings();
        _ = _commits.ApplyFilterAsync(StoredRevisionFilter.Initial(_preferences));
        WireToolbar();
        WireMenus();
        WireLeftPanel();
        WireCommitList();
        WireGridView();

        _commits.PropertyChanged += (_, e) => OnCommitsChanged(e.PropertyName);
        _repository.PropertyChanged += (_, e) => OnRepositoryChanged(e.PropertyName);
        _actions.PropertyChanged += (_, e) => OnActionsChanged(e.PropertyName);
        _actions.RepositoryChanged += (_, e) => OnActionChangedRepository(e.RepositoryPath, e.OnlyFileStatus);
        _actions.RemoteOperationStarted += (_, _) => ShowProcessWindow();

        // Upstream FormRemoteProcess's questions after a plink failure, over the output window while it is open.
        _actions.PuttyPrompts = new PuttyPrompts(() => _processWindow ?? (Window)this);
        _actions.ConflictPrompts = this;
        _actions.OutputClosed = ProcessWindowClosedAsync;
        _actions.ShowsStagingErrors = () => _preferences.ShowErrorsWhenStagingFiles;
        _recent.PropertyChanged += (_, e) => OnRecentChanged(e.PropertyName);
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        PushButton.AddHandler(PointerReleasedEvent, (_, e) => _pushModifiers = e.KeyModifiers, RoutingStrategies.Tunnel);
        Opened += (_, _) => Run(OpenFirstAsync);
        Activated += (_, _) => RefreshStatusOnActivation();
        Closing += (_, _) => _preferences.Save();
        Closed += (_, _) =>
        {
            _plugins.Unregister();
            StopBuildServer();
        };
        WireBuildStatus();

        _plugins.PostRepositoryChanged += (_, _) => RefreshRepository();
        ShowGitProblem();
        Hotkeys.Load(_preferences.SerializedHotkeys);
        ShowHotkeys();
        ShowRepositoryPanels();
        ShowUserScripts();
        ShowGridScripts();
        UpdateBusyState();
    }

    private string? RepositoryPath => _commits.RepositoryPath;

    // The branch of the node selected in the left panel; null for a group or folder node.
    private BranchInfo? SelectedBranch => SelectedRepoObject?.Branch;

    private void WireToolbar()
    {
        WireMainToolStrip();
        TrackSplitters();
        WireFilterToolStrip();
    }

    private void WireMenus()
    {
        WireStartMenu();

        WireCommandsMenu();

        WireGraphStyles();
        WireOutputHistory();
        WireConsole();
        WireQuickSearch();
        WireMouseNavigation();
    }

    private void WireLeftPanel()
    {
        WireRepoObjectsTree();
        WireDashboard();
    }

    private void WireCommitList()
    {
        WireDiffFileList();
        DiffFilesFilterBox.WorkingDirectory = () => RepositoryPath;
        WireDiffGitGrep();
        WireFileTreeGitGrep();
        WireDiffFileSettings();
        DetailTabs.SelectionChanged += (_, _) =>
        {
            ShowGitGrepBoxOfTab();
            ShowFileTreeIfVisible();
        };
        WireCommitInfo();
        FileTreeView.SelectionChanged += (_, _) => Run(ShowSelectedTreeFileAsync);
        CommitList.SelectionChanged += (_, e) =>
        {
            TrackGridSelection(e);
            CommitDiff.Clear();

            // As upstream's OnGridViewSelectionChanged: the history follows a single selected commit.
            if (LatestSelectedItem is { } selected && SelectedRevisions.Count == 1)
            {
                _navigationHistory.Push(selected.Row.Hash);
            }

            Run(() => _commits.SelectAsync(LatestSelectedItem?.Row));
            ShowSelectionDiff();
            ShowMergedBranchesOfSelection();
        };
        CommitList.DoubleTapped += (_, _) => ViewSelectedRevision();
        WireGridMenu();
        WireDiffFileMenu();
        WireFileTreeMenu();
        WireDiffTabBlame();
        WireDiffLinePatching();
        CommitFilesList.SelectionChanged += (_, _) => ShowSelectedCommitFileDiff();

        // Upstream's DiffFiles_DoubleClick: the file's history at the selected commit.
        CommitFilesList.DoubleTapped += (_, _) =>
        {
            if (_preferences.OpenSubmoduleDiffInSeparateWindow
                && CommitFilesList.SelectedItem is CommitFile file &&
                (file.IsSubmodule || file.DiffFile?.IsSubmodule == true))
            {
                CommitFilesContextMenu.RunDoubleClick();
            }
            else
            {
                RunBrowseDiffHotkey(BrowseDiffCommand.ShowHistory);
            }
        };
    }

    // The File tree tab follows the selected commit (HEAD when none is selected), and is read only while it is on show.
    private void ShowFileTreeIfVisible()
    {
        string hash = _commits.Selected?.Hash ?? "HEAD";
        if (DetailTabs.SelectedItem != FileTreeTab || RepositoryPath is not { } path || hash == _fileTreeHash)
        {
            return;
        }

        _fileTreeHash = hash;
        int version = ++_fileTreeVersion;
        FileContentView.Clear();
        ShowFileTreeBlame(false);
        JoinableTask load = GitUI.ThreadHelper.JoinableTaskFactory.RunAsync(LoadFileTreeAsync);
        _fileTreeLoad = load;
        Run(() => load.JoinAsync());
        return;

        async Task LoadFileTreeAsync()
        {
            // Upstream's file tree mode with a git-grep search lists the files it matched, expanded while they are few.
            string grep = _fileTreeGrep;
            IReadOnlyList<string> files = grep.Length > 0
                ? await GitGrep.FilesAsync(GitModules.Open(path), hash, grep)
                : await _history.LoadTreeAsync(path, hash);
            IReadOnlySet<string> submodules = await _history.LoadTreeSubmodulesAsync(path, hash);
            if (version == _fileTreeVersion)
            {
                _fileTreeSubmodules = submodules;
                _fileTreeFiles = files;
                ShowFileTreeFiles(newFiles: true);
            }
        }
    }

    private async Task ShowSelectedTreeFileAsync()
    {
        // Upstream's ShowSelectedFolderAsync, before blame: a selected folder shows the files below it.
        if (FileTreeView.SelectedItems is { Count: 1 } &&
            FileTreeView.SelectedItem is FileTreeNode { IsFolder: true } folder)
        {
            ShowFileTreeBlame(false);
            (string title, string description) = FileStatusList.FolderDescription(folder.Path,
                [.. folder.Files().Select(node => node.Path)]);
            FileContentView.ShowText(title, description);
            return;
        }

        if (RepositoryPath is not { } path || _fileTreeHash is not { } hash ||
            FileTreeView.SelectedItem is not FileTreeNode { IsFolder: false } file)
        {
            return;
        }

        ShowFileTreeBlame(_fileTreeBlame);
        if (_fileTreeBlame)
        {
            await FileTreeBlame.LoadAsync(path, hash, file.Path);
            return;
        }

        // Upstream's viewer shows the file's matches while the list has a git-grep search (no forceFileView then).
        if (_fileTreeGrep is { Length: > 0 } grep)
        {
            await FileContentView.ShowGrepAsync(file.Path,
                options => TreeFileGrepAsync(path, hash, file.Path, grep, options));
            return;
        }

        await FileContentView.ShowFileAsync(path, hash, staged: false, file.Path);
    }

    private void ShowGitProblem()
    {
        GitProblemText.Text = _git?.Status switch
        {
            GitDiscoveryStatus.NotFound => OperatingSystem.IsMacOS()
                ? "git was not found. Install the Command Line Tools with 'xcode-select --install', then restart."
                : "git was not found. Install git, then restart.",
            GitDiscoveryStatus.TooOld =>
                $"git {_git.Version} is older than the supported minimum. Install a newer git, then restart.",
            _ => "",
        };
        GitProblemText.IsVisible = GitProblemText.Text.Length > 0;
    }

    private void ShowHotkeys()
    {
        OpenMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.OpenRepository);
        CloseRepositoryMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.CloseRepository);
        RefreshMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Refresh);
        TerminalMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Terminal);
        CommitMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Commit);
        PullDialogMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Pull);
        PullOpenDialogMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Pull);
        StashStagedMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.StashStaged);
        WorktreesMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.ManageWorkTrees);
        GridCommitMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Commit);
        RebaseAdvancedMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Rebase);
        PushDialogMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Push);
        StashChangesMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Stash);
        StashPopToolMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.StashPop);
        CreateBranchMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.CreateBranch);

        // Upstream's designers give these items fixed ShortcutKeys.
        ExitMenuItem.InputGesture = _exitGesture;
        CommandLogMenuItem.InputGesture = _commandLogGesture;
        FileExplorerMenuItem.InputGesture = _fileExplorerGesture;

        // Upstream's designer gives the grid's createNewBranchToolStripMenuItem and createTagToolStripMenuItem their own
        // ShortcutKeys, Ctrl+B and Ctrl+T.
        CreateBranchHereMenuItem.InputGesture = new KeyGesture(Key.B, Hotkeys.CommandModifier);
        CreateTagHereMenuItem.InputGesture = new KeyGesture(Key.T, Hotkeys.CommandModifier);
        CheckoutBranchMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.CheckoutBranch);
        MergeMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Merge);
        RebaseMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Rebase);
        CreateTagMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.CreateTag);
        SettingsMenuItem.InputGesture = Hotkeys.GestureFor(BrowseCommand.Settings);
        RevisionInfo.AddNotesGesture = Hotkeys.GestureFor(BrowseCommand.AddNotes);
        foreach ((MenuItem item, GridCommand command) in NavigateMenuCommands())
        {
            item.InputGesture = Hotkeys.Grid.GestureFor(command);
        }

        HighlightSelectedBranchMenuItem.InputGesture =
            Hotkeys.Grid.GestureFor(GridCommand.ToggleHighlightSelectedBranch);

        // Upstream's View menu shows the keys of these items (RevisionGridMenuCommands).
        ShowAllBranchesMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.ShowAllBranches);
        ShowCurrentBranchOnlyMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.ShowCurrentBranchOnly);
        ShowFilteredBranchesMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.ShowFilteredBranches);
        ShowReflogReferencesMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.ShowReflogReferences);
        AdvancedFilterViewMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.RevisionFilter);
        ShowRemoteBranchesMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.ShowRemoteBranches);
        ShowTagsMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.ToggleShowTags);
        FilterToolStrip.ShowHotkeys();
        ShowHotkeysInToolTips();
        FixupCommitMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.CreateFixupCommit);
        SquashCommitMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.CreateSquashCommit);
        AmendCommitMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.CreateAmendCommit);
        SelectAsBaseMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.SelectAsBaseToCompare);
        OpenCommitsWithDiffToolMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.OpenCommitsWithDifftool);
        CompareToBaseMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.CompareToBase);
        CompareToWorkingDirectoryMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.CompareToWorkingDirectory);
        CompareSelectedCommitsMenuItem.InputGesture = Hotkeys.Grid.GestureFor(GridCommand.CompareSelectedCommits);
    }

    // Event handlers start their async work through this, so an exception that escapes it is shown, not fatal.
    private void Run(Func<Task> action) => UiActions.Run(action, ex => ShowError(ex.Message));

    /// <inheritdoc />
    public override void Show()
    {
        // Before the window shows, so neither the dashboard nor the panels the filters hide flash up.
        if (InitialRepository() is { } path)
        {
            if (InitialFilters() is { } filters)
            {
                Run(() => ApplyFiltersAsync(filters));
            }

            ShowOpening(path);
        }

        base.Show();
    }

    // As upstream's Program: without a repository argument, the one used last when the setting asks for it. Null for the
    // dashboard.
    private string? InitialRepository()
    {
        if (_commandLineVerb is not null || _git?.Status == GitDiscoveryStatus.NotFound)
        {
            return null;
        }

        if (StartRepository is not null || IsAdditional)
        {
            return StartRepository;
        }

        if (Program.StartsWithClone)
        {
            return null;
        }

        return Program.InitialRepository ??
               (_preferences.StartWithRecentWorkingDir &&
                _preferences.RecentWorkingDir is { Length: > 0 } recent &&
                GitModule.IsValidGitWorkingDir(recent)
                   ? recent
                   : null);
    }

    private BrowseFilters? InitialFilters()
        => StartFilters ?? (!IsAdditional && Program.BrowseRequest is { } browse ? BrowseFilters.Of(browse) : null);

    // As upstream, the folder alone decides whether the dashboard or the repository shows, not what is read from it.
    private void ShowOpening(string path)
    {
        if (RepositoryPath is null && GitModule.IsValidGitWorkingDir(path))
        {
            Toolbar.StartOpening(path, GitModules.Open(path).GetSelectedBranch());
        }
    }

    private async Task OpenFirstAsync()
    {
        try
        {
            await OnOpenedAsync();
        }
        finally
        {
            if (_openings == 0)
            {
                Toolbar.EndOpening();
            }
        }
    }

    private async Task OnOpenedAsync()
    {
        // As upstream's Program at startup: without a language, the user chooses one first (FormChooseTranslation), and
        // the window takes it. Not for the screenshot aid, which is run on a fresh settings folder with no one to answer.
        if (string.IsNullOrEmpty(_preferences.Translation) && Screenshot.RequestedFile is null)
        {
            await new ChooseTranslationWindow(_preferences).ShowDialog(this);
            GitExtensions.Xplat.Ui.UpstreamTranslation.ApplyByText(this);
        }

        // Then, as upstream, the startup check, unless git is missing (which the dashboard reports) or a screenshot or
        // benchmark runs.
        if (CheckSettingsAtStartup && _git?.Status != GitDiscoveryStatus.NotFound && Screenshot.RequestedFile is null &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable(BenchmarkEnvironmentVariable)) &&
            await NewStartupSettingsCheck().RunAsync())
        {
            // Upstream's dialog opens on its first page, the Checklist, being the first in the process.
            await ShowSettingsAsync(page: SettingsPageTreeViewModel.ChecklistPage);
        }

        Run(ShowPluginsAsync);
        if (_commandLineVerb is { } verb)
        {
            await RunCommandLineVerbAsync(verb);
            return;
        }

        await _recent.LoadAsync();

        // As upstream's command line: the clone verb or a URL. Upstream shows the dialog alone; here it is over the dashboard.
        if (!IsAdditional && Program.StartsWithClone)
        {
            CloneWindow clone = NewCloneWindow(Program.CloneUrl, repositoryPath: Environment.CurrentDirectory);
            Task shown = clone.ShowDialog<bool>(this);
            if (Screenshot.RequestedFile is { } cloneScreenshot)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(1000));
                await Screenshot.SaveAsync(clone, cloneScreenshot);
                clone.Close();
                await shown;
                Close();
                return;
            }

            await shown;
            return;
        }

        if (InitialRepository() is not { } initial)
        {
            // The dashboard, after the history and the plugins' links show.
            if (Screenshot.RequestedFile is { } dashboardScreenshot)
            {
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                await Task.Delay(TimeSpan.FromMilliseconds(1000));
                await Screenshot.SaveAsync(this, dashboardScreenshot);
                Close();
            }

            return;
        }

        await (InitialFilters() is { } filters ? OpenOnCommitsAsync(initial, filters) : OpenRepositoryAsync(initial));

        if (Environment.GetEnvironmentVariable(BenchmarkEnvironmentVariable) is { Length: > 0 } benchmark)
        {
            await RunBenchmarkAsync(benchmark);
            return;
        }

        if (Screenshot.RequestedFile is { } screenshot)
        {
            // XPLAT_SCREENSHOT_WINDOW=commit: the commit window instead of the browse window.
            if (Screenshot.RequestedWindow == Screenshot.CommitWindow)
            {
                // The repository's status may still be read, which keeps the commit button off for a moment.
                for (int wait = 0; wait < 100 && !CommitDialogButton.IsEnabled; wait++)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100));
                }

                ShowCommitWindow();
                await Task.Delay(TimeSpan.FromMilliseconds(1500));
                if (_commitWindow is { } commit)
                {
                    await Screenshot.SaveAsync(commit, screenshot);
                    commit.Close();
                }

                Close();
                return;
            }

            // XPLAT_SCREENSHOT_WINDOW=overflow: the browse window narrow enough for its toolstrip to overflow.
            if (Screenshot.RequestedWindow == Screenshot.OverflowWindow)
            {
                WindowState = WindowState.Normal;
                Width = 700;
                await Task.Delay(TimeSpan.FromMilliseconds(1500));
                await Screenshot.SaveAsync(this, screenshot);
                Close();
                return;
            }

            // XPLAT_SCREENSHOT_WINDOW=<dialog>: one of upstream's dialogs on the open repository.
            if (await ScreenshotDialogAsync(Screenshot.RequestedWindow) is { } screenshotDialog)
            {
                screenshotDialog.Show(this);
                await Task.Delay(TimeSpan.FromMilliseconds(1500));

                // git fsck takes longer than the delay in a large repository.
                if (screenshotDialog is VerifyDatabaseWindow verify)
                {
                    while (!verify.ObjectsLoaded.IsCompleted)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(100));
                    }
                }

                await Screenshot.SaveAsync(screenshotDialog, screenshot);
                screenshotDialog.Close();
                Close();
                return;
            }

            // XPLAT_SCREENSHOT_WINDOW=settings[:search]: the settings window, with the text typed into its search box.
            if (Screenshot.RequestedWindow?.Split(':', 2) is [Screenshot.SettingsWindow, .. var search])
            {
                SettingsWindow settings = new(_preferences, RepositoryPath, await LoadPluginsAsync());
                settings.Show(this);
                if (search is [{ } text] && settings.FindControl<TextBox>("SettingsSearchBox") is { } searchBox)
                {
                    searchBox.Text = text;
                    searchBox.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyUpEvent, Key = Key.Enter });
                }

                await Task.Delay(TimeSpan.FromMilliseconds(1500));

                // The Checklist's checks ask git, which can take a few seconds.
                for (int wait = 0;
                     wait < 100 && settings.SelectedPage?.PageTitle == "Checklist" &&
                     settings.ChecklistEntries.Count == 0;
                     wait++)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100));
                }

                // The Git > Advanced page reads its values from git once git is found.
                for (int wait = 0; wait < 100 && !settings.ViewModel.GitConfigAdvancedPage.IsLoaded; wait++)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100));
                }

                await Screenshot.SaveAsync(settings, screenshot);
                settings.Close();
                Close();
                return;
            }

            if (CommitList.ItemCount > 0)
            {
                CommitList.SelectedIndex = 0;
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                await Task.Delay(TimeSpan.FromMilliseconds(500));
            }

            await Screenshot.SaveAsync(this, screenshot);
            Close();
        }
    }

    private async Task RunBenchmarkAsync(string outputFile)
    {
        int commits = int.TryParse(Environment.GetEnvironmentVariable(BenchmarkCommitsEnvironmentVariable),
            out int requested)
            ? requested
            : DefaultBenchmarkCommits;
        System.Diagnostics.Stopwatch load = System.Diagnostics.Stopwatch.StartNew();
        await _commits.LoadAtLeastAsync(commits);
        load.Stop();
        string result = await ScrollBenchmark.RunAsync(this, CommitList, _commits.Rows.Count, load.Elapsed);
        await File.WriteAllTextAsync(outputFile, result + Environment.NewLine);
        Close();
    }

    // The fixed keys of upstream's menu items that are no configurable hotkeys.
    private static readonly KeyGesture _exitGesture = new(Key.Q, Hotkeys.CommandModifier);
    private static readonly KeyGesture _commandLogGesture = new(Key.F12);
    private static readonly KeyGesture _fileExplorerGesture = new(Key.O, Hotkeys.CommandModifier | KeyModifiers.Shift);

    private bool RunMenuShortcut(KeyEventArgs e)
    {
        System.Windows.Input.ICommand? command = _exitGesture.Matches(e) ? Toolbar.ExitCommand
            : _commandLogGesture.Matches(e) ? Toolbar.ShowCommandLogCommand
            : _fileExplorerGesture.Matches(e) ? Toolbar.OpenFolderCommand
            : null;
        if (command?.CanExecute(null) != true)
        {
            return false;
        }

        command.Execute(null);
        return true;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        // Upstream's FileViewer handles its hotkeys before the controls around it.
        if (DiffView.Focused(e) is { } viewer && viewer.RunHotkey(e))
        {
            e.Handled = true;
            return;
        }

        if (RunTabHotkey(e))
        {
            e.Handled = true;
            return;
        }

        // As upstream, the grid's and the left panel's own hotkeys act while they have the focus.
        if (IsWithin(e.Source, CommitList) && Hotkeys.Grid.Match(e) is { } gridCommand)
        {
            e.Handled = RunGridHotkey(gridCommand);
            return;
        }

        // Upstream's RepoObjectsTree.ProcessHotkey: anywhere in the left panel, in its search box except on the keys that
        // edit the text.
        if (IsWithin(e.Source, LeftPanel) && Hotkeys.LeftPanel.Match(e) is { } leftPanelCommand
                                          && !(IsWithin(e.Source, LeftPanelSearchBox)
                                               && Hotkeys.LeftPanel.GestureFor(leftPanelCommand) is { } gesture
                                               && Hotkeys.IsTextEditKey(Hotkeys.ToWinFormsKeys(gesture))))
        {
            RunLeftPanelHotkey(leftPanelCommand, e.KeyModifiers);
            e.Handled = true;
            return;
        }

        if (Hotkeys.Match(e) is not { } command)
        {
            // As upstream's GitModuleForm, the scripts' hotkeys come after the window's own.
            if (RunMenuShortcut(e))
            {
                e.Handled = true;
            }
            else if (ScriptHost.MatchHotkey(e) is { } script)
            {
                e.Handled = true;
                RunOnRepository(path => Scripts.RunAsync(script, path, SelectedHashes, FileScriptOptions()));
            }

            return;
        }

        // Typing in a text box keeps its own keys (Ctrl+E, Ctrl+B and Ctrl+T are editing keys there too), except F5.
        if (e.Source is TextBox && command != BrowseCommand.Refresh)
        {
            return;
        }

        e.Handled = true;
        switch (command)
        {
            case BrowseCommand.OpenRepository:
                Run(PickAndOpenRepositoryAsync);
                break;
            case BrowseCommand.CloseRepository:
                CloseRepository();
                break;
            case BrowseCommand.Commit:
                ShowCommitWindow();
                break;
            case BrowseCommand.Refresh:
                RefreshRepository();
                break;
            case BrowseCommand.Pull:
                Run(ShowPullDialogAsync);
                break;
            case BrowseCommand.Push:
                Run(() => ShowPushDialogAsync());
                break;
            case BrowseCommand.QuickPull:
                Pull();
                break;
            case BrowseCommand.QuickPush:
                Run(() => PushAtOnceAsync());
                break;
            case BrowseCommand.QuickFetch:
                Run(() => PullAtOnceAsync(GitPullAction.Fetch));
                break;
            case BrowseCommand.Terminal:
                OpenTerminal(TerminalButton.Tag as TerminalChoice);
                break;
            case BrowseCommand.Settings:
                Run(() => ShowSettingsAsync());
                break;
            case BrowseCommand.FocusFilter:
                FilterToolStrip.FocusFilter();
                break;
            case BrowseCommand.FocusRevisionGrid:
                CommitList.Focus();
                break;
            case BrowseCommand.FocusLeftPanel:
                BranchTreeView.Focus();
                break;
            case BrowseCommand.FocusOutputHistoryAndToggleIfPanel:
                FocusOutputHistoryAndToggleIfPanel();
                break;
            case BrowseCommand.CreateBranch:
                Run(() => PromptCreateBranchAsync(_commits.Selected?.Hash));
                break;
            case BrowseCommand.CheckoutBranch:
                RunOnRepository(path => StartCheckoutBranchAsync(path));
                break;
            case BrowseCommand.CreateTag:
                Run(() => ShowCreateTagAsync(_commits.Selected?.Hash ?? "HEAD"));
                break;
            case BrowseCommand.Merge:
                RunOnRepository(path => ShowMergeAsync(path, branch: null));
                break;
            case BrowseCommand.Rebase:
                ShowRebaseOnSelectedCommit();
                break;
            case BrowseCommand.Stash:
                Run(() => StashAsync());
                break;
            case BrowseCommand.StashPop:
                PopTopStash();
                break;
            case BrowseCommand.FindFileInSelectedCommit:
                Run(FindFileInSelectedCommitAsync);
                break;
            case BrowseCommand.AddNotes:
                AddNotes();
                break;
            case BrowseCommand.FocusCommitInfo:
                FocusCommitInfo();
                break;
            case BrowseCommand.FocusDiff:
                FocusFilesTab(DiffTab, CommitFilesList, CommitDiff, DiffTabBlame);
                break;
            case BrowseCommand.FocusFileTree:
                FocusFilesTab(FileTreeTab, FileTreeView, FileContentView, FileTreeBlame);
                break;
            case BrowseCommand.FocusGpgInfo:
                FocusTab(GpgInfoTab, CommitGpgText);
                break;
            case BrowseCommand.FocusGitConsole:
                if (ConsoleTab.IsVisible)
                {
                    DetailTabs.SelectedItem = ConsoleTab;
                }

                break;
            case BrowseCommand.FocusBuildServerStatus:
                FocusTab(BuildReportTab, OpenBuildReportLink);
                break;
            case BrowseCommand.FocusNextTab:
                FocusNextTab(forward: true);
                break;
            case BrowseCommand.FocusPrevTab:
                FocusNextTab(forward: false);
                break;
            case BrowseCommand.ToggleLeftPanel:
                ToggleLeftPanel();
                break;
            case BrowseCommand.ManageWorkTrees:
                Toolbar.ManageWorktreesCommand.Execute(null);
                break;
            case BrowseCommand.GitGui when RepositoryPath is { } guiPath:
                GitModules.Open(guiPath).RunGui();
                break;
            case BrowseCommand.GitGitK when RepositoryPath is { } gitkPath:
                GitModules.Open(gitkPath).RunGitK();
                break;
            case BrowseCommand.QuickPullOrFetch:
                Toolbar.PullCommand.Execute(null);
                break;
            case BrowseCommand.StashStaged:
                Toolbar.StashStagedCommand.Execute(null);
                break;
            case BrowseCommand.GoToSuperproject:
                Toolbar.SubmodulesCommand.Execute(null);
                break;
            case BrowseCommand.GoToSubmodule:
                ((IBrowseWindow)this).ShowSubmodulesMenu();
                break;
            case BrowseCommand.OpenCommitsWithDifftool:
                RunGridHotkey(GridCommand.OpenCommitsWithDifftool);
                break;
            case BrowseCommand.ToggleBetweenArtificialAndHeadCommits:
                RunGridHotkey(GridCommand.ToggleBetweenArtificialAndHeadCommits);
                break;
            case BrowseCommand.GoToChild:
                RunGridHotkeyKeepingFileListFocus(GridCommand.GoToChild);
                break;
            case BrowseCommand.GoToParent:
                RunGridHotkeyKeepingFileListFocus(GridCommand.GoToParent);
                break;
            case BrowseCommand.OpenWithDifftool:
                RunShownFileListCommand(BrowseDiffCommand.OpenWithDifftool, inDiffTab: true, inFileTree: true);
                break;
            case BrowseCommand.OpenWithDifftoolFirstToLocal:
                RunShownFileListCommand(BrowseDiffCommand.OpenWithDifftoolFirstToLocal, inDiffTab: true, inFileTree: false);
                break;
            case BrowseCommand.OpenWithDifftoolSelectedToLocal:
                RunShownFileListCommand(BrowseDiffCommand.OpenWithDifftoolSelectedToLocal, inDiffTab: true,
                    inFileTree: false);
                break;
            case BrowseCommand.EditFile:
                RunShownFileListCommand(BrowseDiffCommand.EditFile, inDiffTab: true, inFileTree: true);
                break;
            case BrowseCommand.OpenAsTempFile:
                RunShownFileListCommand(BrowseDiffCommand.OpenAsTempFile, inDiffTab: false, inFileTree: true);
                break;
            case BrowseCommand.OpenAsTempFileWith:
                RunShownFileListCommand(BrowseDiffCommand.OpenAsTempFileWith, inDiffTab: false, inFileTree: true);
                break;
        }
    }

    // Upstream FormBrowse's OpenWithDifftool, EditFile and the like: from anywhere in the window, on the file of the tab
    // that shows.
    private void RunShownFileListCommand(BrowseDiffCommand command, bool inDiffTab, bool inFileTree)
    {
        if (inDiffTab && DiffTab.IsSelected)
        {
            RunBrowseDiffHotkey(command);
        }
        else if (inFileTree && FileTreeTab.IsSelected)
        {
            FileTreeContextMenu.ExecuteCommand(command);
        }
    }

    // Upstream's RestoreFileStatusListFocus: in the Diff tab the focus stays there as the grid's selection moves.
    private void RunGridHotkeyKeepingFileListFocus(GridCommand command)
    {
        bool restoreFocus = DiffSplitGrid.IsKeyboardFocusWithin;
        RunGridHotkey(command);
        if (restoreFocus)
        {
            CommitFilesList.Focus();
        }
    }

    // Upstream's Navigate menu items and the grid commands they run.
    private IEnumerable<(MenuItem Item, GridCommand Command)> NavigateMenuCommands() =>
    [
        (ToggleArtificialAndHeadMenuItem, GridCommand.ToggleBetweenArtificialAndHeadCommits),
        (GoToCurrentRevisionMenuItem, GridCommand.SelectCurrentRevision),
        (GoToCommitMenuItem, GridCommand.GoToCommit),
        (GoToChildMenuItem, GridCommand.GoToChild),
        (GoToParentMenuItem, GridCommand.GoToParent),
        (GoToFirstParentMenuItem, GridCommand.GoToFirstParent),
        (GoToLastParentMenuItem, GridCommand.GoToLastParent),
        (GoToMergeBaseMenuItem, GridCommand.GoToMergeBase),
        (NavigateBackwardMenuItem, GridCommand.NavigateBackward),
        (NavigateForwardMenuItem, GridCommand.NavigateForward),
        (PrevQuickSearchMenuItem, GridCommand.PrevQuickSearch),
        (NextQuickSearchMenuItem, GridCommand.NextQuickSearch),
    ];

    // The commands of upstream RevisionGridControl's hotkeys that the grid has; false when one cannot run now.
    private bool RunGridHotkey(GridCommand command)
    {
        CommitRow? selected = _commits.Selected;
        switch (command)
        {
            case GridCommand.GoToParent:
                return SelectGridRow(selected is null ? null : _commits.IndexOfParent(selected));
            case GridCommand.GoToChild:
                return SelectGridRow(selected is null ? null : _commits.IndexOfChild(selected));
            case GridCommand.SelectCurrentRevision:
                return SelectGridRow(_commits.IndexOfHead());
            case GridCommand.RevisionFilter:
                Run(EditRevisionFilterAsync);
                return true;
            case GridCommand.ResetRevisionFilter:
                ApplyFilter(_commits.Filter.ResetAll());
                return true;
            case GridCommand.ResetRevisionPathFilter:
                ApplyFilter(_commits.Filter with { PathFilter = "" });
                return true;
            case GridCommand.ShowAllBranches:
                ShowBranches(currentOnly: false, filtered: false);
                return true;
            case GridCommand.ShowCurrentBranchOnly:
                ShowBranches(currentOnly: true, filtered: false);
                return true;
            case GridCommand.ToggleHideMergeCommits:
                Run(() => ApplyRevisionFilterAsync(_commits.Filter with { NoMerges = !_commits.Filter.NoMerges }));
                return true;
            case GridCommand.ShowFirstParent:
                Run(() => ApplyRevisionFilterAsync(_commits.Filter with
                {
                    FirstParent = !_commits.Filter.FirstParent
                }));
                return true;
            case GridCommand.ToggleHighlightSelectedBranch when selected is not null:
                _commits.HighlightBranch(selected);
                return true;
            case GridCommand.NextQuickSearch:
                return QuickSearchNext(down: true);
            case GridCommand.PrevQuickSearch:
                return QuickSearchNext(down: false);
            case GridCommand.GoToFirstParent:
                return SelectGridRow(selected is null ? null : _commits.IndexOfParent(selected));
            case GridCommand.GoToLastParent:
                return SelectGridRow(selected is null ? null : _commits.IndexOfLastParent(selected));
            case GridCommand.ToggleBetweenArtificialAndHeadCommits:
                return SelectGridRow(_commits.IndexOfNextArtificialOrHead(selected));
            case GridCommand.NavigateBackward or GridCommand.NavigateBackwardAlternativeHotkey:
                return Navigate(_navigationHistory.NavigateBackward());
            case GridCommand.NavigateForward or GridCommand.NavigateForwardAlternativeHotkey:
                return Navigate(_navigationHistory.NavigateForward());
            case GridCommand.GoToCommit when RepositoryPath is not null:
                Run(GoToCommitAsync);
                return true;
            case GridCommand.GoToMergeBase when selected is not null:
                Run(GoToMergeBaseAsync);
                return true;
            case GridCommand.CreateFixupCommit:
                return StartSpecialCommit(CommitKind.Fixup);
            case GridCommand.CreateSquashCommit:
                return StartSpecialCommit(CommitKind.Squash);
            case GridCommand.CreateAmendCommit:
                return StartSpecialCommit(CommitKind.Amend);
            case GridCommand.SelectAsBaseToCompare:
                return SelectAsBaseToCompare();
            case GridCommand.CompareToBase:
                return CompareToBase();
            case GridCommand.CompareToWorkingDirectory:
                return CompareToWorkingDirectory();
            case GridCommand.CompareToCurrentBranch:
                return CompareWithCurrentBranch();
            case GridCommand.CompareToBranch:
                return CompareToBranch();
            case GridCommand.CompareSelectedCommits:
                return CompareSelectedCommits();
            case GridCommand.OpenCommitsWithDifftool:
                return DiffSelectedCommitsWithDifftool(tool: null);
            case GridCommand.ToggleRevisionGraph:
                return ToggleGridView(GridViewToggle.GraphColumn);
            case GridCommand.ToggleAuthorDateCommitDate:
                return ToggleGridView(GridViewToggle.AuthorDate);
            case GridCommand.ToggleShowRelativeDate:
                return ToggleGridView(GridViewToggle.RelativeDate);
            case GridCommand.ToggleDrawNonRelativesGray:
                return ToggleGridView(GridViewToggle.DrawNonRelativesGray);
            case GridCommand.ToggleShowGitNotes:
                return ToggleGridView(GridViewToggle.GitNotes);
            case GridCommand.ToggleShowGitNotesColumn:
                return ToggleGridView(GridViewToggle.NotesColumn);
            case GridCommand.ToggleShowTags:
                return ToggleGridView(GridViewToggle.Tags);
            case GridCommand.ShowRemoteBranches:
                return ToggleGridView(GridViewToggle.RemoteBranches);
            case GridCommand.ShowReflogReferences:
                return ToggleGridView(GridViewToggle.Reflog);
            case GridCommand.ShowFilteredBranches:
                ShowBranches(currentOnly: false, filtered: true);
                return true;
            case GridCommand.SelectNextForkPointAsDiffBase:
                return SelectNextForkPointAsDiffBase();
            case GridCommand.DeleteRef:
                return QuickRefAction(delete: true);
            case GridCommand.RenameRef:
                return QuickRefAction(delete: false);
            default:
                return false;
        }
    }

    private bool SelectGridRow(int? index)
    {
        if (index is not { } row)
        {
            return false;
        }

        CommitList.SelectedIndex = row;
        CommitList.ScrollIntoView(row);
        return true;
    }

    // Upstream's NavigateBackward and NavigateForward: the commit selected before or after, or upstream's message when the
    // filters hide it.
    private bool Navigate(string? hash)
    {
        if (hash is null)
        {
            return false;
        }

        if (!SelectGridRow(_commits.IndexOfHash(hash)))
        {
            ShowRevisionFiltered(hash);
        }

        return true;
    }

    private static bool IsWithin(object? source, Visual container)
        => source is Visual visual && (visual == container || container.IsVisualAncestorOf(visual));

    private void DeleteSelectedBranch() => RunOnSelectedBranch(DeleteSelectedBranchAsync);

    private void RefreshRepository()
    {
        if (RepositoryPath is { } path)
        {
            Run(() => OpenRepositoryAsync(path));
        }
    }

    private async Task EditRevisionFilterAsync()
    {
        if (await new FilterWindow(_commits.Filter, _preferences.MaxRevisionGraphCommits)
                .ShowDialog<RevisionFilter?>(this)
            is { } filter)
        {
            StoredRevisionFilter.StoreDialogChoice(filter, _preferences);
            await ApplyRevisionFilterAsync(filter);
        }
    }

    // Upstream's FilterInfo keeps its options in settings: hide merge commits, first parent and simplify by decoration are
    // stored on each change; the full history and merge simplification are the settings the file history shares, which
    // only the filter window changes from here.
    private Task ApplyRevisionFilterAsync(RevisionFilter filter)
    {
        StoredRevisionFilter.Store(filter, _preferences);
        return _commits.ApplyFilterAsync(StoredRevisionFilter.WithStoredHistory(filter, _preferences));
    }

    private async Task OpenRepositoryAsync(string path)
    {
        // A reload can move HEAD, so the tree is read again; another repository starts a new navigation history.
        _fileTreeHash = null;
        bool opensAnother = !string.Equals(path, RepositoryPath, StringComparison.Ordinal);
        if (opensAnother)
        {
            _navigationHistory.Clear();
        }

        _requestedPath = path;
        _openings++;
        _openingStarted = true;
        try
        {
            ShowOpening(path);

            // The repository's state is read while the commits are, as neither needs the other. A folder that is no
            // repository is left to the commit list, which reports it once.
            bool readsState = GitModule.IsValidGitWorkingDir(path);
            Task state = readsState ? _repository.RefreshAsync(path) : Task.CompletedTask;
            await _commits.OpenAsync(path);
            if (RepositoryPath is not { } repositoryPath)
            {
                // The commits could not be read: the state read meanwhile belongs to no open repository.
                if (readsState)
                {
                    _repository.Clear();
                }
            }
            else
            {
                Run(() => ShowSuperprojectLabelsAsync(repositoryPath));
                if (opensAnother)
                {
                    ConsoleTabViewModel.ChangeFolder(Terminal, repositoryPath);
                }

                ShowRepositoryPanels();
                await state;

                // The state can arrive before the commit list names the repository, and these read that name: the left
                // panel, the commit button (a clean image while no repository is open) and the stash count.
                ShowRepoObjects();
                LoadSubmoduleStructure();
                Toolbar.Refresh(RepositoryPath);
                UpdateBranchText();

                // Upstream's command line leaves the recent repositories alone (Program.GetWorkingDir).
                if (_commandLineVerb is null)
                {
                    await _recent.AddAsync(repositoryPath);
                    BrowseWindows.RecentChanged(this);
                }

                if (_showUntrackedReadFor != repositoryPath)
                {
                    _showUntrackedReadFor = repositoryPath;
                    await ReadShowUntrackedFilesAsync(repositoryPath);
                }

                // Upstream's RecentWorkingDir, which the next start can open.
                if (_commandLineVerb is null)
                {
                    _preferences.RecentWorkingDir = repositoryPath;
                }
            }

            RegisterPlugins();
        }
        finally
        {
            _openings--;
            if (_openings == 0)
            {
                Toolbar.EndOpening();
            }
        }

        await LaunchBuildServerAsync();
    }

    private void CloseRepository()
    {
        if (RepositoryPath is null)
        {
            return;
        }

        _commitWindow?.Close();
        _commits.Close();
        _repository.Clear();
        CommitDiff.Clear();
        _fileTreeHash = null;
        FileTreeView.ItemsSource = null;
        FileContentView.Clear();
        ShowRepositoryPanels();
        UpdateBusyState();
        RegisterPlugins();
        StopBuildServer();
    }

    // The dashboard of recent repositories stands in for the grid while no repository is open or opening, with its Dashboard menu
    // instead of the repository's menus (bound to the toolbar view model's IsRepositoryShown).
    private void ShowRepositoryPanels() => Toolbar.Refresh(RepositoryPath);

    private void OnRecentChanged(string? propertyName)
    {
        if (propertyName == nameof(RecentRepositoriesViewModel.Items))
        {
            ShowRecentMenu();
        }
    }

    // Upstream's FormOpenDirectory.OpenModule: the Start menu's and the dashboard's "Open repository".
    private async Task PickAndOpenRepositoryAsync()
    {
        OpenDirectoryWindow window = new(OpenDirectoryViewModel.ListDirectories(_preferences.DefaultCloneDestinationPath,
            RepositoryPath, [.. _recent.Items.Select(item => item.Path)], _preferences.RecentWorkingDir,
            EnvironmentConfiguration.GetHomeDir()));
        if (await window.ShowDialog<bool>(this) && window.ViewModel.ChosenRepository is { } folder)
        {
            await OpenRepositoryAsync(folder);
        }
    }

    // Upstream's "Create new repository...": FormInit, then the new repository opens (StartInitializeDialog's SetGitModule).
    private async Task PickAndInitRepositoryAsync()
    {
        if (await InitAsync(this, folder: null) is { } created)
        {
            await OpenRepositoryAsync(created);
        }
    }

    // Launching a file manager or terminal is a local action; a failure is shown like any other error.
    private void RunOnRepositoryFolder(Action<string> action)
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        try
        {
            action(path);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    // Upstream's StartCloneDialog from the browse window: the clone window asks whether to open the clone here.
    private Task CloneAsync() => NewCloneWindow().ShowDialog<bool>(this);

    // The repository whose remote and folder the dialog proposes is the open one, or for a verb the working directory's
    // (upstream's Module).
    private CloneWindow NewCloneWindow(string? url = null, EventHandler<GitModuleEventArgs>? gitModuleChanged = null,
        string? repositoryPath = null)
        => new(repositoryPath ?? RepositoryPath, _actions, _preferences, [.. _recent.Items.Select(item => item.Path)],
            _recent.AddAsync,
            async path =>
            {
                await OpenRepositoryAsync(path);
                gitModuleChanged?.Invoke(this, new GitModuleEventArgs(GitModules.Open(path)));
            },
            url);

    // Pull and push use the remote the branch tracks, falling back to origin for a branch without one.
    private string TrackingRemote() => _repository.TrackingRemote ?? RemoteName;

    // Upstream's toolbar pull runs the default pull action (Settings > General): the pull dialog, a merge or rebase pull, or
    // a fetch of the branch's remote or of all remotes (with prune). The Rebase box is the merge or rebase choice.
    private void Pull() => Run(() => PullAtOnceAsync(_preferences.DefaultPullAction));

    // The toolbar's Pull for an action (upstream's StartPullDialogAndPullImmediately): none or the default opens the pull
    // dialog, a fetch or pull runs at once; true when it ran.
    private async Task<bool> PullAtOnceAsync(GitPullAction action, string? remote = null, string? remoteBranch = null)
    {
        if (RepositoryPath is not { } path)
        {
            return false;
        }

        if (action is GitPullAction.None or GitPullAction.Default)
        {
            return await ShowPullDialogAsync(this, remoteBranch, remote);
        }

        // Upstream's PullAndShowDialogWhenFailed asks before the fetch that prunes.
        return (action != GitPullAction.FetchPruneAll || await ConfirmPruneAsync(remote ?? PullDialog.AllRemotes))
               && await PullWithDialogAsync(path, this, atOnce: true, remoteBranch, remote, action);
    }

    // The toolbar's Push, as upstream's: the push dialog, or with Shift the push at once.
    private void Push()
    {
        bool atOnce = _pushModifiers.HasFlag(KeyModifiers.Shift);
        _pushModifiers = KeyModifiers.None;
        Run(() => atOnce ? PushAtOnceAsync() : ShowPushDialogAsync());
    }

    // Upstream's StartPushDialog with pushOnShow on the open repository; true when it was pushed.
    private async Task<bool> PushAtOnceAsync(string? branch = null, bool forceWithLease = false)
        => RepositoryPath is { } path && await PushAtOnceAsync(this, path, branch, forceWithLease);

    private async Task<bool> PushAtOnceAsync(Window owner, string path, string? branch, bool forceWithLease)
        => await (await NewPushWindowAsync(path, branch, forceWithLease)).PushAtOnceAsync(owner);

    // What upstream's FormPush does once its checks passed: the remote's PuTTY key, the scripts, the push with the handling
    // of a rejected one, and the pull request; true when it was pushed.
    private async Task<bool> RunPushAsync(string path, PushDialog dialog, PushRequest request)
    {
        if ((!dialog.ToUrl && !await LoadPuttyKeysAsync(path, request.Remote))
            || !await WithScriptsAsync(path, ScriptEvent.BeforePush, ScriptEvent.AfterPush,
                () => PushFlow.PushAsync(ProcessOwner, path, request,
                    new PushOrigin(dialog.Branch, dialog.CurrentBranch, dialog.CurrentBranchRemote, dialog.ToUrl))))
        {
            return false;
        }

        if (dialog.CreatePullRequest)
        {
            CreatePullRequestAfterPush(dialog);
        }

        return true;
    }

    // The left panel's fetch of a remote, and with prune, which asks first.
    private void Fetch(string remote, bool prune = false) =>
        RunOnRepository(async path =>
            (!prune || await ConfirmPruneAsync(remote))
            && await LoadPuttyKeysAsync(path, remote)
            && await WithScriptsAsync(path, ScriptEvent.BeforeFetch, ScriptEvent.AfterFetch,
                () => _actions.FetchAsync(path, remote, prune)));

    // As upstream's pull dialog: a fetch that prunes remote-tracking branches asks first.
    private Task<bool> ConfirmPruneAsync(string remote)
        => ConfirmAsync(Confirmation.FetchAndPrune, Confirmations.FetchAndPruneQuestion,
            $"Prune remote branches from {remote}");

    private ScriptHost Scripts =>
        _scriptHost ??= new ScriptHost(this, _actions, SelectRefAsync, _plugins.ExecuteByName);

    // The commit selected in the grid, for the scripts' {s...} options.
    private IReadOnlyList<string> SelectedHashes => _commits.Selected is { } row ? [row.Hash] : [];

    // A script's questions show over the innermost open dialog. The selected commits are the shown repository's, not a
    // submodule's.
    private Task<bool> RunEventScriptsAsync(string path, ScriptEvent scriptEvent)
    {
        Window top = TopDialog();
        ScriptHost scripts = top == this
            ? Scripts
            : new ScriptHost(top, _actions, SelectRefAsync, _plugins.ExecuteByName);
        return scripts.RunEventAsync(scriptEvent, path, IsShown(path) ? SelectedHashes : []);
    }

    // As upstream's forms: the "before" scripts run first and can stop the operation; the "after" scripts run once it
    // succeeded. Around them, as upstream's DoActionOnRepo, a plugin can cancel the action, and hears how it ended.
    private async Task<bool> WithScriptsAsync(string path, ScriptEvent before, ScriptEvent after,
        Func<Task<bool>> operation, PluginEvent? pluginEvent = null)
    {
        if (pluginEvent is { } cancellable && !_plugins.RaisePre(cancellable))
        {
            return false;
        }

        bool done = false;
        try
        {
            if (!await RunEventScriptsAsync(path, before))
            {
                return false;
            }

            done = await operation();
            if (done)
            {
                await RunEventScriptsAsync(path, after);
            }

            return done;
        }
        finally
        {
            if (pluginEvent is { } finished)
            {
                _plugins.RaisePost(finished, done);
            }
        }
    }

    // Upstream's user menu bar: one button per enabled script whose event is "show in user menu bar".
    // Upstream's ShowAuthorAvatarColumn and ShowAuthorAvatarInCommitInfo; upstream needs a restart, here they apply when the
    // settings are saved.
    private void ShowAvatarSettings()
    {
        Resources["ShowAuthorAvatarColumn"] = _preferences.ShowAuthorAvatarColumn;
        RevisionInfo.ShowAvatar();
    }

    // Upstream's ShowRevisionGridTooltips; upstream needs a restart, here it applies when the settings are saved.
    private void ShowGridTooltips()
    {
        ToolTip.SetServiceEnabled(CommitList, _preferences.ShowRevisionGridTooltips);
        RefLabelView.SetShowRevisionTooltips(CommitList, _preferences.ShowRevisionGridTooltips);
    }

    // Upstream's branch sort (RefsSortBy, RefsSortOrder, done by git) and priorities, read at each refresh.
    private RefSorting RefSorting() => CommitInfoView.UserRefSorting(_preferences);

    // The left panel's sort menus are the view model's entries, checked again as the menu opens.
    private void ShowSortMenus()
    {
        FillSortMenus();
        BranchTreeContextMenu.Opening += (_, _) => FillSortMenus();
    }

    private void FillSortMenus()
    {
        MenuEntries.Fill(SortByMenuItem.Items, Toolbar.TreeMenu.SortByMenu(_preferences.RefsSortBy), this);
        MenuEntries.Fill(SortOrderMenuItem.Items, Toolbar.TreeMenu.SortOrderMenu(_preferences.RefsSortOrder), this);
    }

    private void ShowUserScripts()
    {
        UserScriptsPanel.Children.Clear();
        foreach (ScriptDefinition script in ScriptHost.ScriptsFor(ScriptEvent.ShowInUserMenuBar))
        {
            // As upstream's user menu bar: the script's icon before its name, when it has one.
            Button button = new() { Content = script.DisplayName };
            if (ScriptIcons.For(script) is { } icon)
            {
                button.Content = new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    Spacing = 4,
                    Children =
                    {
                        new Image { Source = icon, Width = 16, Height = 16 },
                        new TextBlock { Text = script.DisplayName }
                    },
                };
            }

            button.Command = Toolbar.RunUserScriptCommand;
            button.CommandParameter = script;
            button.Tag = new ScriptDefinitionName(script.DisplayName);
            ToolTip.SetTip(button, script.DisplayName);
            ToolTipKeys.Show(button, Hotkeys.Scripts.GestureFor(script.HotkeyCommandIdentifier));
            UserScriptsPanel.Children.Add(button);
        }

        _scriptsToolbar = NewToolbarItems(UserScriptsPanel);
        ShowToolbarItems();
        ShowToolbars();
    }

    // As upstream's FormBrowse.GetScriptOptionsProvider: the files of the tab on show, the File tree's or the Diff tab's, and
    // the line selected in its viewer; none on the other tabs.
    private IReadOnlyDictionary<string, IReadOnlyList<string>>? FileScriptOptions()
    {
        if (DetailTabs.SelectedItem == FileTreeTab)
        {
            return ScriptFileOptions.For(
                [.. FileTreeView.SelectedItems?.OfType<FileTreeNode>().Select(node => node.Path) ?? []],
                FileContentView.CurrentFileLine);
        }

        if (DetailTabs.SelectedItem == DiffTab)
        {
            return ScriptFileOptions.For(
                CommitFilesList.SelectedItems?.OfType<CommitFile>().Select(file => file.Path) ?? [],
                CommitDiff.CurrentFileLine);
        }

        return null;
    }

    // As upstream's grid menu, read when the menu opens: the scripts marked for the grid are items of the menu, every other
    // enabled script is under "Run script".
    private void ShowGridScripts()
        => ScriptMenus.Fill(CommitContextMenu, RunScriptMenuItem, script => script.AddToRevisionGridContextMenu,
            Toolbar.RunGridScriptCommand);

    // A script's navigateTo: output names a commit or ref; it is selected when it is among the loaded commits.
    private async Task SelectRefAsync(string target)
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        string? hash = await RepositoryScriptContext.ResolveCommitAsync(path, target);
        int index = _commits.VisibleRows.ToList().FindIndex(item => item.Row.Hash == hash);
        SelectGridRow(index < 0 ? null : index);
    }

    // Upstream's Ctrl+Up and the toolbar's Push open the push dialog; Ctrl+Shift+Up pushes at once.
    // The grid's "Push branch..." opens it on that local branch (upstream's StartPushDialog with a branch).
    private async Task<bool> ShowPushDialogAsync(string? branch = null, bool forceWithLease = false)
    {
        if (RepositoryPath is not { } path || !PushButton.IsEnabled)
        {
            return false;
        }

        // The window runs the push and closes once it succeeded.
        PushWindow window = await NewPushWindowAsync(path, branch, forceWithLease);
        return await window.ShowDialog<PushRequest?>(this) is not null;
    }

    // As upstream: the repository host's pull request window after the push, else the page of an Azure DevOps remote.
    public void CreatePullRequestAfterPush(PushDialog dialog)
    {
        if (_plugins.HasRepositoryHost)
        {
            _plugins.StartCreatePullRequest(_plugins.Owner);
        }
        else if (dialog.AzureDevOpsPullRequestUrl is { } page)
        {
            DialogHelp.Open(page);
        }
    }

    // Upstream's StartPushDialog: the dialog on the open repository; its Pull button opens the pull dialog over it.
    private async Task<PushWindow> NewPushWindowAsync(string path, string? branch = null, bool forceWithLease = false)
        => new(new PushDialog(await PushRepository.LoadAsync(path), branch) { ForceWithLease = forceWithLease }, _preferences,
            path.EnsureTrailingPathSeparator(),
            _plugins.HasRepositoryHost,
            owner => IsShown(path) ? ShowPullDialogAsync(owner) : PullSubmoduleAsync(owner, path),
            async (owner, remote) =>
            {
                await (IsShown(path) ? ShowRemotesAsync(owner, remote) : ShowSubmoduleRemotesAsync(owner, path, remote));
                return await PushRepository.LoadAsync(path);
            },
            remote => LoadPuttyKeysAsync(path, remote),
            await Task.Run(() => DetailedSettings.GetRemoteBranchesDirectlyFromRemote.ValueOrDefault(
                GitModules.Open(path).GetEffectiveSettings()))
                ? remote => ReadRemoteHeadsAsync(path, remote)
                : null,
            (dialog, request) => RunPushAsync(path, dialog, request));

    // Upstream's LoadMultiBranchViewData with "Get remote branches directly from the remote": Pageant for the remote's
    // key, git's ls-remote in the process window, and its refs; null after an error.
    private async Task<IReadOnlyList<IGitRef>?> ReadRemoteHeadsAsync(string path, string remote)
    {
        if (!await LoadPuttyKeysAsync(path, remote)
            || !await _actions.RunProgramAsync("git ls-remote", AppSettings.GitCommand,
                PushDialog.LsRemoteArguments(remote), path))
        {
            return null;
        }

        IReadOnlyList<string> output = _actions.OutputLines;
        return await Task.Run(() => PushDialog.RemoteHeadsFromLsRemote(GitModules.Open(path), output));
    }

    private async Task ShowPullDialogAsync() => await ShowPullDialogAsync(this);

    // Upstream's StartPullDialog, with the remote, remote branch and action a plugin can choose; true when it pulled.
    private async Task<bool> ShowPullDialogAsync(Window owner, string? remoteBranch = null, string? remote = null,
        GitPullAction action = GitPullAction.None)
    {
        return RepositoryPath is { } path && RefreshMenuItem.IsEnabled
               && await PullWithDialogAsync(path, owner, atOnce: false, remoteBranch, remote, action);
    }

    // The pull dialog's pull, after it was shown or, at once, with the choices it opens with (upstream's
    // StartPullDialogAndPullImmediately); true when it pulled.
    private async Task<bool> PullWithDialogAsync(string path, Window owner, bool atOnce, string? remoteBranch,
        string? remote, GitPullAction action)
    {
        PullWindow window = await NewPullWindowAsync(path, action, remote, remoteBranch);
        PullRequest? request = atOnce
            ? await window.RequestAtOnceAsync(owner)
            : await window.ShowDialog<PullRequest?>(owner);

        // As upstream's dialog, a fetch with prune chosen there runs without the question the quick fetch and prune asks.
        if (request is null || !await LoadPuttyKeysAsync(path, request.Remote))
        {
            return false;
        }

        return await RunPullAsync(path, request, () => owner) == PullOutcome.Pulled;
    }

    private async Task<Window?> ScreenshotDialogAsync(string? name)
        => (name, RepositoryPath) switch
        {
            (Screenshot.PullWindow, { } path) => await NewPullWindowAsync(path),
            (Screenshot.PushWindow, { } path) => await NewPushWindowAsync(path),
            (Screenshot.RemotesWindow, { } path) => new RemotesWindow(path, _preferences),
            (Screenshot.StashWindow, { } path) => new StashWindow(path, _actions, _preferences),
            (Screenshot.CreateBranchWindow, { } path) => new CreateBranchWindow(path, _actions, _preferences),
            (Screenshot.CheckoutBranchWindow, { } path) => await CheckoutFlow().NewWindowAsync(path),
            (Screenshot.CheckoutRevisionWindow, { } path) => NewCheckoutRevisionWindow(path, "HEAD~1"),
            (Screenshot.MergeBranchWindow, { } path) => NewMergeWindow(path, branch: null),
            (Screenshot.CloneWindow, _) => NewCloneWindow(),
            (Screenshot.ReflogWindow, { } path) => NewReflogWindow(path),
            (Screenshot.ConflictsWindow, { } path) => NewConflictsWindow(path),
            (Screenshot.MergeSubmoduleWindow, { } path) => new MergeSubmoduleWindow(path,
                Environment.GetEnvironmentVariable(Screenshot.FileEnvironmentVariable) ?? ""),
            (Screenshot.WorktreesWindow, { } path) => new WorktreesWindow(path, _repositoryService, WorktreeFlow()),
            (Screenshot.CreateWorktreeWindow, { } path) => new CreateWorktreeWindow(path,
                ManageWorktreeDialog.MainWorktreePath(_repository.Worktrees, path), _actions, _preferences),
            (Screenshot.FileHistoryWindow, { } path) => NewFileHistoryWindow(path,
                Environment.GetEnvironmentVariable(Screenshot.FileEnvironmentVariable) ?? "", revision: null,
                showBlame: false),
            (Screenshot.CommitDiffWindow, { } path) => new CommitDiffWindow(path, _commits.Selected?.Hash ?? "HEAD"),
            (Screenshot.BlameWindow, { } path) => new BlameWindow(path, "HEAD",
                Environment.GetEnvironmentVariable(Screenshot.FileEnvironmentVariable) ?? ""),
            (Screenshot.RecentRepositoriesSettingsWindow, _) => new RecentRepositoriesSettingsWindow(),
            (Screenshot.GoToCommitWindow, { } path) => new GoToCommitWindow(path),
            (Screenshot.DeleteBranchWindow, { } path) => new DeleteBranchWindow(
                [.. _repository.Branches.Where(branch => !branch.IsRemote).Select(branch => branch.Name)],
                _repository.CurrentBranch, [], (_, _) => Task.FromResult(false)),
            (Screenshot.ArchiveWindow, { } path) => new ArchiveWindow(path, "HEAD", "HEAD~1", null, _preferences, null),
            (Screenshot.FormatPatchWindow, { } path) => new FormatPatchWindow(path, _preferences),
            (Screenshot.ApplyPatchWindow, { } path) => new ApplyPatchWindow(path, _preferences, null, null, null),
            (Screenshot.ViewPatchWindow, { } path) => new ViewPatchWindow(path, null),
            (Screenshot.GitIgnoreWindow, { } path) => new GitIgnoreWindow(path),
            (Screenshot.CommandLogWindow, _) => new CommandLogWindow(),
            (Screenshot.AboutWindow, _) => new AboutWindow(_git?.Version?.ToString()),
            (Screenshot.ContributorsWindow, _) => new ContributorsWindow(),
            (Screenshot.ChooseTranslationWindow, _) => new ChooseTranslationWindow(new InMemoryAppPreferences()),
            (Screenshot.AddToGitIgnoreWindow, { } path) =>
                new AddToGitIgnoreWindow(path, localExclude: false, ["*.txt"]),
            (Screenshot.CherryPickWindow, { } path) => new CherryPickWindow(path, "HEAD", _preferences, null),
            (Screenshot.ChooseCommitWindow, { } path) => new ChooseCommitWindow(path, "HEAD~1", _preferences),
            (Screenshot.SearchWindow, { } path) => await NewScreenshotSearchWindowAsync(path),
            (Screenshot.CleanupRepositoryWindow, { } path) => NewCleanupWindow(path),
            (Screenshot.MailMapWindow, { } path) => new RepositoryTextFileWindow(path, RepositoryTextFiles.MailMap),
            (Screenshot.VerifyDatabaseWindow, { } path) => NewVerifyDatabaseWindow(path),
            (Screenshot.SubmodulesWindow, { } path) => NewSubmodulesWindow(path),
            (Screenshot.AddSubmoduleWindow, { } path) => new AddSubmoduleWindow(path, _ => Task.FromResult(false)),
            (Screenshot.SparseWorkingCopyWindow, { } path) =>
                new SparseWorkingCopyWindow(path, _ => Task.FromResult(false)),
            (Screenshot.ChangeLogWindow, _) => new ChangeLogWindow(),
            (Screenshot.DonateWindow, _) => new DonateWindow(OpenUrl),
            (Screenshot.RevisionDiffWindow, { } path) => new RevisionDiffWindow(path,
                GitModules.Open(path).RevParse("HEAD~1"), GitModules.Open(path).RevParse("HEAD"), "HEAD~1", "HEAD",
                _preferences),
            (Screenshot.CompareToBranchWindow, { } path) => new CompareToBranchWindow(path, default),
            (Screenshot.ResetAnotherBranchWindow, { } path) => new ResetAnotherBranchWindow(path, "HEAD", _preferences,
                (_, _) => Task.FromResult(false), (_, _) => Task.CompletedTask),
            (Screenshot.RevertCommitWindow, { } path) =>
                new RevertCommitWindow(path, "HEAD", (_, _, _) => Task.CompletedTask),
            (Screenshot.CreateTagWindow, { } path) => new CreateTagWindow(path, "HEAD", _ => Task.FromResult(false),
                (_, _) => Task.FromResult(false)),
            (Screenshot.DeleteTagWindow, { } path) => new DeleteTagWindow(null, _repository.Tags, _repository.Remotes,
                _repository.TrackingRemote ?? "", (_, _) => Task.CompletedTask),
            (Screenshot.ResetCurrentBranchWindow, { } path) => NewResetCurrentBranchWindow(path, "HEAD~1",
                ResetMode.Soft),
            (Screenshot.RebaseWindow, { } path) => NewRebaseWindow(path, "HEAD~1", interactive: false,
                immediately: false),
            _ => null,
        };

    // Upstream's StartPullDialog: the dialog on the open repository, its default action from Settings > General.
    private async Task<PullWindow> NewPullWindowAsync(string path, GitPullAction action = GitPullAction.None,
        string? remote = null, string? remoteBranch = null)
    {
        PullDialog dialog = new(_repository.Remotes, _repository.CurrentBranch, action,
            _preferences.DefaultPullAction, defaultRemote: remote, _repository.TrackingRemote);
        if (remoteBranch is not null)
        {
            dialog.RemoteBranch = remoteBranch;
        }

        PullWindowGit git = new(
            async branch => await AppServices.GitConfig.GetAsync(ConfigScope.Local, $"branch.{branch}.remote", path) is
                { Length: > 0 } remote
                ? remote
                : null,
            (remote, remoteBranch, currentBranch) =>
                _actions.RebasesMergeCommitAsync(path, remote, remoteBranch, currentBranch),
            async (owner, remote) =>
            {
                await ShowRemotesAsync(owner, remote);
                return await Task.Run(() => new ConfigFileRemoteSettingsManager(() => GitModules.Open(path))
                    .LoadRemotes(false).Select(loaded => loaded.Name ?? "").ToList());
            },
            owner => CheckoutFlow().StartAsync(owner, path),
            PullWindowGit.RemoteUrls(path));
        return new PullWindow(dialog, _preferences, PathUtil.GetDisplayPath(path.EnsureTrailingPathSeparator()),
            [.. _repository.Branches.Where(branch => branch.IsRemote).Select(branch => branch.Name)],
            [.. _repository.Branches.Where(branch => !branch.IsRemote).Select(branch => branch.Name)],
            await Task.Run(() => PullDialog.IsShallowRepository(path)), git, ShowConflicts,
            owner => ShowStashWindowAsync(owner));
    }

    // One commit window at a time, as upstream; asking again brings the open one forward.
    private void ShowCommitWindow() => OpenCommitWindow();

    // The commit window, brought to the front when it is open; null when none can be opened.
    private CommitWindow? OpenCommitWindow()
    {
        if (RepositoryPath is not { } path || !CommitDialogButton.IsEnabled)
        {
            return null;
        }

        if (_commitWindow is not null)
        {
            _commitWindow.Activate();
            return _commitWindow;
        }

        // As upstream's StartCommitDialog, the plugin events wrap the window, not each commit made in it.
        if (!_plugins.RaisePre(PluginEvent.Commit))
        {
            return null;
        }

        CommitWindow window = new(path, _repository, _actions, _repositoryService, _preferences,
            () => OpenRepositoryAsync(path),
            _commitMessages, _plugins.ExecuteByName,
            (owner, page) => ShowSettingsAsync(owner: owner, page: page))
        {
            Submodules = DiffFileSubmodules(() => _commitWindow ?? (Window)this),
            Push = PushAtOnceAsync,
            CheckoutBranch = (owner, commit) => CheckoutFlow().StartAsync(owner, path,
                containObjectIds: ObjectId.TryParse(commit, out ObjectId id) ? [id] : null),
        };
        _commitWindow = window;
        window.Closed += (_, _) =>
        {
            _commitDraftSaved = window.SavedDraft;
            _commitWindow = null;
            _plugins.RaisePost(PluginEvent.Commit, actionDone: true);
        };

        // The window reads the draft the previous one saved, so it waits for that save.
        JoinableTask? previousSave = _commitDraftSaved;
        Run(async () =>
        {
            if (previousSave is not null)
            {
                await previousSave;
            }

            window.Show(this);
        });
        return window;
    }

    // Upstream's handling of a rejected push, with its questions over the process window that shows git's output.
    private PushRejectedFlow PushFlow => new(_actions, _preferences, RunPullAsync);

    private Window ProcessOwner() => _processWindow ?? (Window)this;

    // Upstream's process dialog is modal, so what follows a run waits until it is closed.
    private Task ProcessWindowClosedAsync()
    {
        if (_processWindow is not { } process)
        {
            return Task.CompletedTask;
        }

        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Closed += (_, _) => closed.TrySetResult();
        return closed.Task;
    }

    // Upstream's process dialog, modal over the window that started the command; a run that follows while it is still open
    // (a rejected push tried again) goes on in it, as upstream's Retry does.
    private void ShowProcessWindow()
    {
        if (_processWindow is not null)
        {
            _processWindow.Activate();
            return;
        }

        _processWindow = new ProcessWindow(_actions, _preferences);
        _processWindow.Closed += (_, _) => _processWindow = null;
        _ = _processWindow.ShowDialog(ActiveOwnedWindow(this) ?? TopDialog());
    }

    // The active window among those <window> owns, at any depth.
    private static Window? ActiveOwnedWindow(Window window)
        => window.OwnedWindows.Where(owned => owned.IsVisible)
            .Select(owned => ActiveOwnedWindow(owned) ?? (owned.IsActive ? owned : null))
            .FirstOrDefault(active => active is not null);

    // Upstream's StartResolveConflictsDialog: the conflicts window, modal as upstream's.
    private void ShowConflicts()
    {
        if (RepositoryPath is { } path)
        {
            _ = NewConflictsWindow(path).ShowDialog(this);
        }
    }

    // Another repository's conflicts (a submodule's) have their own repository state, which leaves this window on its
    // repository, and their commit window is the submodule's.
    private ConflictsWindow NewConflictsWindow(string path, bool offerCommit = true)
        => new(path,
            IsShown(path) ? _repository : new RepositoryViewModel(_repositoryService),
            _actions, _preferences,
            (owner, file) => ShowFileHistory(owner, path, file, revision: null, showBlame: false),
            _ => Run(() => CommitSubmoduleAsync(path)), UpdateSubmodulesAfterCheckoutAsync, offerCommit,
            checkoutSubmoduleBranch: (owner, submodulePath, commits) =>
                CheckoutFlow().StartAsync(owner, submodulePath, containObjectIds: commits));

    // Upstream checks the settings without a repository (a GitModule on an empty folder).
    private StartupSettingsCheck NewStartupSettingsCheck()
    {
        bool isWindows = OperatingSystem.IsWindows();
        ChecklistFactsReader facts = new(_preferences, AppServices.GitConfig, AppServices.DiffMergeTools,
            repositoryPath: null, isWindows)
        {
            Installation = AppServices.WindowsInstallation,
        };
        return new StartupSettingsCheck(_preferences, facts.ReadAsync, facts.ReadEditorAsync, AppServices.EditorCommand,
            Environment.SetEnvironmentVariable)
        {
            SolveLinuxToolsDir = isWindows ? SolveLinuxToolsDir : null,
            SolveInstallDir = isWindows ? AppServices.WindowsInstallation.SolveInstallDir : null,
        };

        bool SolveLinuxToolsDir()
        {
            if (!OperatingSystem.IsWindows() ||
                Core.Platform.WindowsGit.SolveLinuxToolsDir(GitCommands.AppSettings.GitCommandValue,
                    _preferences.LinuxToolsDir, Core.Platform.WindowsGitLookup.System) is not { } folder)
            {
                return false;
            }

            _preferences.LinuxToolsDir = folder;
            _preferences.Save();
            return true;
        }
    }

    // Upstream's FileViewer settings button opens the settings dialog on its page, for the viewers of this window and of
    // the windows it owns.
    Task ISettingsWindowHost.ShowSettingsAsync(Window owner, string page) => ShowSettingsAsync(owner: owner, page: page);

    // As upstream's settings dialog, the plugins hear about the change (PostSettings) whether or not it was saved. A
    // window other than this one can open it over itself on one of upstream's pages (StartSettingsDialog with a page).
    private async Task ShowSettingsAsync(IGitPlugin? plugin = null, bool pluginsPage = false, Window? owner = null,
        string? page = null)
    {
        SettingsWindow settings = new(_preferences, RepositoryPath, await LoadPluginsAsync(), plugin, pluginsPage);
        if (page is not null)
        {
            settings.GoToPage(page);
        }

        bool saved = await settings.ShowDialog<bool>(owner ?? this);
        if (saved)
        {
            ThemeApplier.Apply(_preferences);
            FontApplier.Apply(_preferences);

            // Upstream's Colors page: the revision graph group; the Browse repository window page: the git-grep box and
            // the GPG tab.
            ShowGridView();
            ShowGitGrepBoxOfTab();
            ShowGpgTab();
            FilePathTrimming.Apply(_preferences);
            ShowGridTooltips();
            ShowAvatarSettings();
            AppServices.Avatars.Reload();

            // Upstream's FileStatusDiffCalculator reloads its groups after "Show file differences for all parents".
            ShowSelectionDiff();
            ShowHotkeys();
            ShowUserScripts();
            ShowGridScripts();
            FillTerminals();
            _console.Refresh();
            await _recent.LoadAsync();

            // The date and commit button settings show on the next read.
            GridViewMenu.Refresh();
            UpdateBranchText();
            _commits.MaxCommits = _preferences.MaxRevisionGraphCommits;
            ShowArtificialChangeCounts();
            Toolbar.Refresh(RepositoryPath);
            ShowBuildStatusColumn();
            RefreshRepository();
        }

        // Upstream 130f9ba7d (FileStatusList's PostSettings): "Show untracked files" follows git's
        // status.showuntrackedfiles again, which the settings may have changed, saved or not.
        if (RepositoryPath is { } repositoryPath)
        {
            _showUntrackedReadFor = repositoryPath;
            await ReadShowUntrackedFilesAsync(repositoryPath);
        }

        // Upstream's HandleSettingsChanged, saved or not: git's tool lists are read again, as a tool chosen in the
        // settings is now one git lists; the difftool menus read them the next time they open.
        await AppServices.DiffMergeTools.ClearAsync();

        _plugins.RaisePost(PluginEvent.Settings, saved);
    }

    private const string PluginManagerName = "Plugin Manager";

    // Loaded once, off the UI thread: scanning the plugin assemblies takes a while, as upstream's FormBrowse notes.
    private async Task<IReadOnlyList<IGitPlugin>> LoadPluginsAsync()
        => _loadedPlugins ??= await Task.Run(AppServices.Plugins.Load);

    // Upstream's Plugins menu: the plugins by name above the separator, "Plugins settings..." below it.
    private async Task ShowPluginsAsync()
    {
        IReadOnlyList<IGitPlugin> plugins = await LoadPluginsAsync();
        PluginsMenu.Items.Remove(PluginsLoadingMenuItem);
        ShowRepositoryHostsMenu(plugins);
        int index = 0;

        // Upstream's "Plugin Manager" (FormBrowse.PluginManagerName, a separately downloaded WinForms plugin) is left out
        // of the menu: it manages the WinForms app's plugins (decided with the user 2026-12-03).
        foreach (IGitPlugin plugin in plugins.Where(plugin => plugin.Name != PluginManagerName))
        {
            MenuItem item = new() { Header = plugin.Name, Tag = plugin };
            if (PluginHost.LoadIcon(plugin) is { } icon)
            {
                item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
            }

            item.Command = Toolbar.ExecutePluginCommand;
            item.CommandParameter = plugin;
            PluginsMenu.Items.Insert(index++, item);
        }

        RegisterPlugins();
        _plugins.RaisePostBrowseInitialize(_plugins.Owner);
    }

    /// <summary>
    ///  Unregisters the plugins, which another browse window takes (<see cref="BrowseWindows"/>).
    /// </summary>
    internal void ReleasePlugins()
    {
        _plugins.Unregister();
        _pluginRepository = null;
    }

    /// <summary>
    ///  Registers the plugins with this window's repository, as it becomes the active browse window.
    /// </summary>
    internal void TakePlugins() => RegisterPlugins();

    /// <summary>
    ///  The <see cref="BrowseWindows.RecentVersion"/> of the recent repositories this window shows.
    /// </summary>
    internal int RecentVersionSeen { get; set; }

    /// <summary>
    ///  Reads the recent repositories again, which another window changed.
    /// </summary>
    internal void ReloadRecentRepositories() => Run(_recent.LoadAsync);

    // As upstream's SetGitModule: the plugins move to the repository now shown, or to the dashboard. Upstream's plugins are
    // shared by the browse windows, so only the window holding them registers them (BrowseWindows).
    private void RegisterPlugins()
    {
        string repository = RepositoryPath ?? "";
        if (_loadedPlugins is null)
        {
            return;
        }

        if (_pluginRepository != repository && BrowseWindows.ClaimPlugins(this))
        {
            _pluginRepository = repository;
            _plugins.Register(_loadedPlugins, RepositoryPath);
        }

        // Plugins that work on a repository are off on the dashboard, as upstream's UpdatePluginMenu turns them off.
        foreach (MenuItem item in PluginsMenu.Items.OfType<MenuItem>())
        {
            if (item.Tag is IGitPlugin plugin)
            {
                item.IsEnabled = plugin is not IGitPluginForRepository || RepositoryPath is not null;
            }
        }
    }

    // Upstream's FailedPluginWrapper.Execute: the error, and OK copies it to the clipboard.
    private async Task ShowPluginLoadErrorAsync(FailedPlugin failed)
    {
        MessageBoxWindow box = new(
            string.Format(GitExtensions.Xplat.Ui.UpstreamTranslation.ByText(FailedPlugin.PopupTextFormat), failed.Error),
            GitExtensions.Xplat.Ui.UpstreamTranslation.ByText(FailedPlugin.FailedToLoadPlugin), MessageBoxButtons.OKCancel);
        await box.ShowDialog(this);
        if (box.Result == DialogResult.OK)
        {
            await CopyTextAsync(failed.Error);
        }
    }

    private void ExecutePlugin(IGitPlugin plugin)
    {
        if (plugin is FailedPlugin failed)
        {
            Run(() => ShowPluginLoadErrorAsync(failed));
            return;
        }

        try
        {
            if (_plugins.Execute(plugin))
            {
                RefreshRepository();
            }
        }
        catch (Exception ex)
        {
            // A plugin is someone else's code; its failure is shown, not fatal.
            ShowError(ex.Message);
        }
    }

    // Upstream's ConfirmSuppressible: asks unless the user turned the question off (Settings > Confirmations).
    private Task<bool> ConfirmAsync(Confirmation confirmation, string message, string caption, string? heading = null)
        => ConfirmWindow.AskAsync(this, _preferences, confirmation, message, caption, heading);

    // As upstream's left panel: asks first only when upstream's ConfirmBranchCheckout is on (it is off by default).
    private void CheckoutSelectedBranch() => RunOnSelectedBranch(async (path, branch) =>
        await ConfirmAsync(Confirmation.BranchCheckout,
            string.Format(Confirmations.BranchCheckoutQuestion, branch.Name), "Confirm checkout")
        && await StartCheckoutBranchAsync(path, branch.Name, branch.IsRemote));

    // Upstream's StartCheckoutBranch: the checkout window (or the checkout at once when it is not needed), between the
    // checkout scripts and plugin events, followed by the submodule update.
    private Task<bool> StartCheckoutBranchAsync(string path, string branch = "", bool remote = false)
        => CheckoutFlow().StartAsync(this, path, branch, remote);

    private CheckoutBranchFlow CheckoutFlow()
        => new(_actions, _preferences,
            (repository, checkout) => WithScriptsAsync(repository, ScriptEvent.BeforeCheckout,
                ScriptEvent.AfterCheckout,
                checkout, PluginEvent.CheckoutBranch),
            UpdateSubmodulesAfterCheckoutAsync);

    // Upstream's StartCheckoutRevisionDialog: the checkout revision window proposing <revision> (none from the menu).
    private async Task<bool> ShowCheckoutRevisionAsync(string path, string? revision)
        => await NewCheckoutRevisionWindow(path, revision).ShowDialog<bool>(this);

    private CheckoutRevisionWindow NewCheckoutRevisionWindow(string path, string? revision)
        => new(path, _actions, revision,
            (repository, checkout) => WithScriptsAsync(repository, ScriptEvent.BeforeCheckout,
                ScriptEvent.AfterCheckout,
                checkout, PluginEvent.CheckoutRevision),
            UpdateSubmodulesAfterCheckoutAsync);

    // Upstream's StartMergeBranchDialog: the merge window proposing <branch> (the tracked branch when null).
    private async Task<bool> ShowMergeAsync(string path, string? branch)
        => await NewMergeWindow(path, branch).ShowDialog<bool>(this);

    private MergeBranchWindow NewMergeWindow(string path, string? branch)
        => new(path, _actions, _preferences, branch,
            (repository, merge) => WithScriptsAsync(repository, ScriptEvent.BeforeMerge, ScriptEvent.AfterMerge, merge),
            (owner, offerCommit) => OfferToResolveConflictsAsync(owner, path, offerCommit),
            StartCommitWithMessage, UpdateSubmodulesAfterCheckoutAsync);

    // Upstream's StartCommitDialog(owner, commitMessage): the commit window, with the message when one is given.
    private void StartCommitWithMessage(string? message)
    {
        if (OpenCommitWindow() is { } window && message is not null)
        {
            window.ViewModel.Message = message;
        }
    }

    // Upstream's left panel "Rebase current branch on this branch...": the rebase window on it (StartRebaseDialog).
    private void RebaseOnSelectedBranch() =>
        RunOnSelectedBranch((path, branch) => ShowRebaseAsync(path, branch.Name));

    // Upstream's Commands > Rebase...: the rebase window on the selected commit, which must not be an artificial one.
    private void ShowRebaseOnSelectedCommit()
    {
        // Upstream's Rebase hotkey clicks its menu item, which a bare repository turns off.
        if (_commits.Selected is { } row && !ArtificialCommits.IsArtificial(row.Hash) && !_repository.IsBareRepository)
        {
            RunOnRepository(path => ShowRebaseAsync(path, row.Hash));
        }
    }

    // Upstream's StartRebaseDialog: the rebase window on the open repository.
    private Task<bool> ShowRebaseAsync(string path, string? onto, bool interactive = false, bool immediately = false,
        string from = "")
        => NewRebaseWindow(path, onto, interactive, immediately, from).ShowDialog<bool>(this);

    private RebaseWindow NewRebaseWindow(string path, string? onto, bool interactive, bool immediately,
        string from = "", string? to = null)
        => new(path, _actions, _preferences, from, to, onto, interactive, immediately,
            _ => Run(() => CommitSubmoduleAsync(path)),
            owner => _ = NewConflictsWindow(path).ShowDialog(owner))
        {
            RunGit = arguments => RunGitWithOutputAsync(path, arguments),
        };

    // Upstream's OnRebaseWithAdvOptionsClicked: with two commits selected, the other one is the range's start (excluded).
    private string RebaseRangeStart()
        => SelectedRevisions is [_, var other] ? ObjectId.Parse(other.Hash).ToShortString() : "";

    private void PopTopStash()
    {
        if (RepositoryPath is { } path && _repository.Stashes.Count > 0)
        {
            Run(() => _actions.PopStashAsync(path, _repository.Stashes[0].Name));
        }
    }

    // Upstream's StartCreateBranchDialog: the create branch window at the commit (HEAD when none or an artificial one), with
    // a proposed name; as upstream, the submodules are updated when the new branch is checked out at another commit.
    private async Task PromptCreateBranchAsync(string? startPoint, string? namePrefix = null)
    {
        // As upstream's StartCreateBranchDialog, which refuses a bare repository from every place that opens it.
        if (RepositoryPath is not { } path || _repository.IsBareRepository)
        {
            return;
        }

        CreateBranchWindow window = new(path, _actions, _preferences, startPoint, namePrefix);
        if (await window.ShowDialog<bool>(this) && window.CheckedOutOtherCommit)
        {
            await UpdateSubmodulesAfterCheckoutAsync(path);
        }
    }

    // Upstream's StartCreateTagDialog: FormCreateTag on the commit; its push runs between the push scripts, as upstream's
    // PushTag.
    private async Task<bool> ShowCreateTagAsync(string commit, Window? owner = null)
    {
        if (RepositoryPath is not { } path)
        {
            return false;
        }

        return await new CreateTagWindow(path, commit, arguments => RunGitWithOutputAsync(path, arguments),
                (remote, tag) => WithScriptsAsync(path, ScriptEvent.BeforePush, ScriptEvent.AfterPush,
                    () => _actions.PushAsync(path,
                        new PushRequest(remote, "", "", ForcePushOptions.DoNotForce, Track: false, PushKind.Tag, tag))))
            .ShowDialog<bool>(owner ?? this);
    }

    // Deleting a tag on the remote removes it for everyone who fetches, so it is confirmed first; the local tag stays.
    private async Task<bool> DeleteRemoteTagAfterConfirmAsync(string path, string tag)
    {
        string remote = TrackingRemote();
        string message = $"Delete the tag {tag} on {remote}? Everyone who fetches will lose it. The local tag is kept.";
        return await new ConfirmWindow(message, icon: MessageBoxIcon.Warning, defaultIsCancel: true)
                   .ShowDialog<bool>(this) &&
               await _actions.DeleteRemoteTagAsync(path, remote, tag);
    }

    private void ShowFileHistory(Window owner, string path, string file, string? revision, bool showBlame,
        bool filterByRevision = false)
        => BrowseWindows.ShowFileHistory(owner, _preferences, _launcher, path, file, revision,
            commit => NewFileHistoryWindow(path, file, commit, showBlame, filterByRevision));

    // Upstream's FormFileHistory on <file>, selecting <revision>, on its Blame tab for blame. Upstream starts it in a new
    // process; here it is a window of this one.
    private FileHistoryWindow NewFileHistoryWindow(string path, string file, string? revision, bool showBlame,
        bool filterByRevision = false)
        => new(path, _preferences, file, revision, showBlame,
            (repository, hash) => _actions.CherryPickAsync(repository, hash),
            (repository, hash) => RevertCommitAsync(ModalWindow.OwnerWindow(owner: null) ?? this, repository, hash),
            RelevantRepositoryHost, filterByRevision)
        {
            ShowSettings = () => ShowSettingsAsync(),
        };

    // Upstream's StartReflogDialog: its create branch and reset windows open over it.
    private async Task ShowReflogAsync()
    {
        if (RepositoryPath is { } path)
        {
            await NewReflogWindow(path).ShowDialog(this);
        }
    }

    private ReflogWindow NewReflogWindow(string path)
        => new(path,
            (owner, id) => new CreateBranchWindow(path, _actions, _preferences, id.ToString(),
                checkoutAfterCreation: false,
                userAbleToChangeRevision: false, couldBeOrphan: false).ShowDialog<bool>(owner),
            (owner, id, mode) => ShowResetCurrentBranchAsync(owner, path, id.ToString(), mode));

    // Upstream's FormResetCurrentBranch from the grid, the left panel and the reflog.
    private Task<bool> ShowResetCurrentBranchAsync(Window owner, string path, string target, ResetMode mode)
        => NewResetCurrentBranchWindow(path, target, mode).ShowDialog<bool>(owner);

    private ResetCurrentBranchWindow NewResetCurrentBranchWindow(string path, string target, ResetMode mode)
        => new(path, _actions, _preferences, target, mode, UpdateSubmodulesAfterCheckoutAsync);

    private void RunOnRepository(Func<string, Task<bool>> action)
    {
        if (RepositoryPath is { } path)
        {
            Run(() => action(path));
        }
    }

    // Checkout and delete never act on the checked-out branch; delete never acts on a remote branch.
    private void RunOnSelectedBranch(Func<string, BranchInfo, Task<bool>> action)
    {
        if (RepositoryPath is { } path && SelectedBranch is BranchInfo { IsCurrent: false } branch)
        {
            Run(() => action(path, branch));
        }
    }

    // Cherry-pick, revert and reset act on the commit selected in the list.
    private void RunOnSelectedCommit(Func<string, CommitRow, Task<bool>> action)
    {
        if (RepositoryPath is { } path && _commits.Selected is { } row)
        {
            Run(() => action(path, row));
        }
    }

    // Upstream's LocalBranchNode.Delete and RemoteBranchNode.Delete: upstream's delete branch or delete remote branch
    // window with the branch.
    private async Task<bool> DeleteSelectedBranchAsync(string path, BranchInfo branch)
    {
        if (!branch.IsRemote)
        {
            return await ShowDeleteBranchAsync(path, [branch.Name]);
        }

        return await ShowDeleteRemoteBranchAsync(path, branch.Name);
    }

    private void OnActionsChanged(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(RepositoryOperationsViewModel.IsBusy):
                UpdateBusyState();
                break;
            case nameof(RepositoryOperationsViewModel.ErrorMessage):
                // Upstream's process dialog stays open with what went wrong, so nothing else says it.
                if (_actions.ErrorMessage is { } message && !(_actions.IsErrorInOutput && _processWindow is not null))
                {
                    string details = ErrorReporter.Details(_actions.Error);
                    _actions.ClearError();
                    ShowError(message, details);
                }

                break;
        }
    }

    private void OnCommitsChanged(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(CommitListViewModel.Selected):
                ShowFileTreeIfVisible();
                UpdateBusyState();
                break;
            case nameof(CommitListViewModel.CommitFiles):
                // While the Diff tab shows upstream's diff groups (several commits, a merge), it lists their files instead.
                if (_diffGroups is null)
                {
                    _diffFiles?.Files = SelectedCommitFiles();
                }

                break;
            case nameof(CommitListViewModel.VisibleRows):
                ShowGridRows();
                break;

            case nameof(CommitListViewModel.Filter):
                ShowFilterState();
                break;
            case nameof(CommitListViewModel.RepositoryName):
                Toolbar.Refresh(RepositoryPath);
                break;

            case nameof(CommitListViewModel.IsLoading):
                UpdateBusyState();
                ShowHiddenRepoObjects();
                break;
            case nameof(CommitListViewModel.Rows):
                ShowHiddenRepoObjects();
                break;
            case nameof(CommitListViewModel.Details):
            case nameof(CommitListViewModel.DetailsError):
                ShowDetails();
                break;
            case nameof(CommitListViewModel.ErrorMessage):
                if (_commits.ErrorMessage is { } message)
                {
                    _commits.ClearError();
                    ShowError(message);
                }

                break;
        }
    }

    private void OnRepositoryChanged(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(RepositoryViewModel.CurrentBranch):
            case nameof(RepositoryViewModel.IsMerging):
            case nameof(RepositoryViewModel.IsRebasing):
            case nameof(RepositoryViewModel.IsApplyingPatch):
            case nameof(RepositoryViewModel.IsBisecting):
            case nameof(RepositoryViewModel.Sync):
                UpdateBranchText();
                UpdateStateBanner();
                UpdateBusyState();
                break;
            case nameof(RepositoryViewModel.Changes):
            case nameof(RepositoryViewModel.ChangesRead):
                Toolbar.Refresh(RepositoryPath);
                UpdateStateBanner();
                ShowArtificialChangeCounts();
                break;
            case nameof(RepositoryViewModel.Stashes):
                UpdateBranchText();
                UpdateBusyState();
                break;
            case nameof(RepositoryViewModel.Remotes):
                RefLabelView.SetRemoteNames(CommitList, _repository.Remotes);
                UpdateBusyState();
                break;
            case nameof(RepositoryViewModel.Branches):
            case nameof(RepositoryViewModel.Submodules):
                UpdateBusyState();
                break;
            case nameof(RepositoryViewModel.RemoteColors):
                RefLabelView.SetRemoteColors(CommitList, _repository.RemoteColors);
                break;
            case nameof(RepositoryViewModel.IsLoading):
                // The left panel is built once the whole snapshot is read (upstream refills its trees after a refresh). While a
                // repository opens, OpenRepositoryAsync builds it: the snapshot can arrive before the commit list names the
                // repository it belongs to.
                if (!_repository.IsLoading && _openings == 0)
                {
                    ShowRepoObjects();
                    LoadSubmoduleStructure();
                }

                UpdateBusyState();
                break;
            case nameof(RepositoryViewModel.ErrorMessage):
                if (_repository.ErrorMessage is { } message)
                {
                    _repository.ClearError();
                    ShowError(message);
                }

                break;
        }
    }

    // Upstream's FormBrowse refreshes both notification bars with the repository (RefreshBisect, RefreshGitAction); their
    // state is the toolbar view model's.
    private void UpdateStateBanner() => Toolbar.Refresh(RepositoryPath);

    // Upstream's FormBisect, from Commands > Bisect... or the bar's More...: the window starts the bisect itself and returns
    // the step to run next.
    private async Task ShowBisectAsync()
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        BisectWindow? window = null;
        window = new BisectWindow(_repository.IsBisecting, async () =>
        {
            // Upstream's Start_Click: with several commits selected, after a question the latest selected is marked good
            // and the earliest bad, and the window closes.
            IReadOnlyList<CommitRow> revisions = SelectedRevisions;
            bool started = await _actions.StartBisectAsync(path);
            if (started && revisions.Count > 1 && window is not null)
            {
                MessageBoxWindow question = new(Ui.UpstreamTranslation.ByText(BisectStartRange),
                    Ui.UpstreamTranslation.ByText(window.Title ?? ""), MessageBoxButtons.YesNo);
                await question.ShowDialog(window);
                if (question.Result == DialogResult.Yes)
                {
                    if (await _actions.MarkBisectAsync(path, GitBisectOption.Good, revisions[0].Hash, keepOutputOpen: false))
                    {
                        await _actions.MarkBisectAsync(path, GitBisectOption.Bad, revisions[^1].Hash, keepOutputOpen: false);
                    }

                    window.Close(null);
                }
            }

            return started;
        });
        BisectStep? step = await window.ShowDialog<BisectStep?>(this);
        if (step == BisectStep.Stop)
        {
            await _actions.StopBisectAsync(path);
        }
        else if (step is { } mark && BisectViewModel.OptionFor(mark) is { } option)
        {
            await _actions.MarkBisectAsync(path, option);
        }
    }

    // Upstream's grid bisect items mark the selected commit, not the checked-out one.
    private void MarkSelectedForBisect(GitBisectOption option)
    {
        if (_commits.Selected is { } row)
        {
            RunOnRepository(path => _actions.MarkBisectAsync(path, option, row.Hash));
        }
    }

    // Each control is enabled only when its action can run: nothing while a read or write is in progress, and the repository
    // actions only when a repository is open; clone and open need no repository, only git (Toolbar's state, bound in XAML).
    private void UpdateBusyState()
    {
        Toolbar.Refresh(RepositoryPath);
        ShowSubmodulesButton();
    }

    // Upstream's StashSave from the toolbar, menu and left panel: no message, untracked files as upstream's
    // includeUntrackedFilesInManualStash says.
    private async Task StashAsync()
    {
        if (RepositoryPath is { } path)
        {
            await _actions.StashAsync(path, "", _preferences.IncludeUntrackedFilesInManualStash, keepIndex: false);
        }
    }

    // As upstream's grid menu "Rebase current branch on": asks first unless upstream's DontConfirmRebase is set. The
    // interactive rebase opens this app's editor for the todo list (a separate process that git starts and waits for).
    private async Task RebaseOnSelectedCommitAsync(bool interactive)
    {
        if (RepositoryPath is not { } path || _commits.Selected is not { } row)
        {
            return;
        }

        if (!await ConfirmAsync(Confirmation.Rebase, Confirmations.RebaseQuestion, "Rebase Confirmation",
                interactive ? Confirmations.RebaseInteractiveHeading : null))
        {
            return;
        }

        await ShowRebaseAsync(path, row.Hash, interactive, immediately: true);
    }

    // Like upstream, coming back to the window picks up files edited in other programs: the status is read again (the
    // commit list is not, as it changes only through git).
    private void RefreshStatusOnActivation()
    {
        bool busy = _commits.IsLoading || _repository.IsLoading || _actions.IsBusy;
        if (RepositoryPath is not { } path || busy ||
            DateTime.UtcNow - _lastActivationRefresh < _activationRefreshInterval)
        {
            return;
        }

        _lastActivationRefresh = DateTime.UtcNow;
        Run(() => _repository.RefreshAsync(path));
    }

    // Upstream's StartRemotesDialog: the remotes window on the open repository; a saved remote is fetched, and the
    // repository is read again when the window closes.
    private async Task ShowRemotesAsync(Window owner, string? preselectRemote = null, string? preselectLocal = null)
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        await new RemotesWindow(path, _preferences, remote => _actions.FetchAsync(path, remote, prune: false),
            preselectRemote, preselectLocal).ShowDialog(owner);
        RefreshRepository();
    }

    // Upstream's StartStashDialog: the stash window on the open repository; the repository is read again after it.
    private async Task ShowStashWindowAsync(Window owner, bool manageStashes = true, string? initialStash = null)
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        await new StashWindow(path, _actions, _preferences, manageStashes, initialStash)
        {
            MenuServices = FileListMenuServices, Submodules = stashWindow => DiffFileSubmodules(() => stashWindow),
        }.ShowDialog(owner);
        RefreshRepository();
    }

    // Upstream's manageWorktreeToolStripMenuItem_Click: the worktree window, which opens a worktree in this window; the
    // repository is read again when a worktree was created there.
    private async Task ShowWorktreesAsync()
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        WorktreesWindow window = new(path, _repositoryService, WorktreeFlow());
        await window.ShowDialog(this);
        if (window.ShouldRefresh)
        {
            RefreshRepository();
        }
    }

    // Upstream's WorktreeTree.CreateWorktree and the drop-down's Create worktree...: starts at the main worktree.
    private async Task CreateWorktreeAsync()
    {
        if (RepositoryPath is { } path &&
            await WorktreeFlow().CreateAsync(this, path,
                ManageWorktreeDialog.MainWorktreePath(_repository.Worktrees, path)))
        {
            RefreshRepository();
        }
    }

    private WorktreeFlow WorktreeFlow() => new(_actions, _preferences, OpenRepositoryAsync);

    // Upstream's ResetToolStripMenuItem_Click: StartResetChangesDialog with the work tree's files, all changes reset.
    private async Task<bool> ResetChangesAsync(string path)
    {
        List<FileChange> workTree = [.. _repository.Changes.Where(change => !change.Staged)];
        ResetChangesAction action = await ResetChangesWindow.ShowResetDialogAsync(this,
            hasExistingFiles: workTree.Any(change => !IsNew(change)), hasNewFiles: workTree.Any(IsNew));
        return action != ResetChangesAction.Cancel
               && await _actions.ResetAllChangesAsync(path,
                   clean: action == ResetChangesAction.ResetAndDelete,
                   onlyWorkTree: false);

        static bool IsNew(FileChange change) => change.Kind is ChangeKind.Untracked or ChangeKind.Added;
    }

    // Upstream's StartEditGitIgnoreDialog, for .gitignore or .git/info/exclude.
    private async Task EditGitIgnoreAsync(bool localExclude)
    {
        if (RepositoryPath is not { } path)
        {
            return;
        }

        bool saved = await GitIgnoreWindow.ShowAsync(this, path, localExclude);
        _plugins.RaisePost(PluginEvent.EditGitIgnore, saved);
        if (saved)
        {
            await OpenRepositoryAsync(path);
        }
    }

    // Upstream's GitUICommands.UpdateSubmodules after a checkout: with submodules, they are updated as Settings > General's
    // "Update submodules on checkout" says, or after upstream's question, whose remembered answer sets that setting.
    private async Task<bool> UpdateSubmodulesAfterCheckoutAsync(string repositoryPath)
    {
        // A submodule's own submodules are not the shown repository's.
        if (IsShown(repositoryPath)
                ? _repository.Submodules.Count == 0
                : !await Task.Run(() => GitModules.Open(repositoryPath).HasSubmodules()))
        {
            return true;
        }

        bool update;
        if (_preferences.UpdateSubmodulesOnCheckout is { } setting)
        {
            update = setting;
        }
        else
        {
            ConfirmWindow question = new(UpdateSubmodulesQuestion, "Update submodules", offerDontShowAgain: true,
                dontShowAgainText: "Remember choice", icon: MessageBoxIcon.Information,
                heading: UpdateSubmodulesHeading);
            update = await question.ShowDialog<bool>(TopDialog());
            if (question.DontShowAgain)
            {
                _preferences.UpdateSubmodulesOnCheckout = update;
            }
        }

        return !update || await UpdateSubmodulesAsync(repositoryPath, null);
    }

    // Upstream's MessageBoxes texts of that question.
    private const string UpdateSubmodulesHeading = "Update submodules on checkout?";

    private const string UpdateSubmodulesQuestion =
        "Since this repository has submodules, it's necessary to update them on every "
        + "checkout.\n\nThis will just checkout on the submodule the commit determined by the superproject.";

    // Upstream's submodule dialogs raise PostUpdateSubmodules (the auto compile plugin builds after it).
    private async Task<bool> UpdateSubmodulesAsync(string repositoryPath, string? submodulePath)
    {
        bool done = await _actions.UpdateSubmodulesAsync(repositoryPath, submodulePath);
        _plugins.RaisePost(PluginEvent.UpdateSubmodules, done);
        return done;
    }

    // The configured diff tool; the file menu's "Open with difftool" lists the others.
    private async Task OpenCommitFileInDiffToolAsync()
    {
        if (RepositoryPath is { } path && CommitFilesList.SelectedItem is CommitFile groupItem
                                       && GroupFile(groupItem) is { } grouped)
        {
            if (!grouped.Group.IsCombinedDiff)
            {
                await OpenGroupFileInDiffToolAsync(path, grouped.Group, grouped.File, tool: null);
            }

            return;
        }

        if (RepositoryPath is { } repositoryPath && _commits.Selected is { } row &&
            CommitFilesList.SelectedItem is CommitFile file)
        {
            (string? hash, bool staged) = DiffSource(row);
            await _actions.RunDiffToolAsync(repositoryPath, file.Path, hash, staged, tool: null);
        }
    }

    // The diff of a commit file: the working tree's unstaged or staged change for the artificial rows, as upstream's grid.
    private static (string? Hash, bool Staged) DiffSource(CommitRow row)
        => row.Hash == ArtificialCommits.WorkTreeHash ? (null, false)
            : row.Hash == ArtificialCommits.IndexHash ? (null, true)
            : (row.Hash, false);

    private void ShowCommitDiff()
    {
        if (RepositoryPath is { } repositoryPath && CommitFilesList.SelectedItem is CommitFile groupItem
                                                 && GroupFile(groupItem) is { } grouped)
        {
            new DiffWindow(grouped.File.Path,
                view => ShowGroupFileDiffAsync(view, repositoryPath, grouped.Group, grouped.File)).Show(this);
            return;
        }

        if (RepositoryPath is { } path && _commits.Selected is { } row &&
            CommitFilesList.SelectedItem is CommitFile file)
        {
            (string? hash, bool staged) = DiffSource(row);
            new DiffWindow(path, hash, file.Path, staged).Show(this);
        }
    }

    private void ShowSelectedCommitFileDiff()
    {
        CommitDiff.LineAction = SelectedFileLineAction();
        if (ShowDiffTabBlame())
        {
            return;
        }

        // Upstream's ShowSelectedFolderAsync: a selected folder or group node shows the files below it.
        if (FileListNodes.SelectedNode(CommitFilesList) is { } node)
        {
            (string folder, string description) = FileStatusList.FolderDescription(node.Folder,
                [.. node.Files.OfType<CommitFile>().Select(folderFile => folderFile.Path)]);
            CommitDiff.ShowText(folder, description);
            return;
        }

        if (RepositoryPath is { } repositoryPath && CommitFilesList.SelectedItem is CommitFile groupItem
                                                 && GroupFile(groupItem) is { } grouped)
        {
            Run(() => ShowGroupFileDiffAsync(CommitDiff, repositoryPath, grouped.Group, grouped.File));
            return;
        }

        if (RepositoryPath is { } path && _commits.Selected is { } row &&
            CommitFilesList.SelectedItem is CommitFile file)
        {
            (string? hash, bool staged) = DiffSource(row);
            Run(() => CommitDiff.ShowAsync(path, hash, file.Path, staged, file.Path,
                FileStatusList.IsNew(file.Status)));
        }
    }

    // The status bar's branch and stash count are the toolbar view model's.
    private void UpdateBranchText() => Toolbar.Refresh(RepositoryPath);

    private void ShowFiles(string hash)
    {
        if (RepositoryPath is { } path)
        {
            new FileBrowserWindow(path, hash, RelevantRepositoryHost).Show(this);
        }
    }

    // Over the window that is active, as upstream shows an error over the form that ran the command: a modal window
    // (the stash window) runs operations whose errors arrive here, and an error owned by this window would open behind it.
    private void ShowError(string message, string details = "")
    {
        // Upstream's BugReportInvoker offers to trust a repository git refused, instead of git's message. Every read of the
        // repository fails the same way; the report is shown once.
        if (ErrorReports.DubiousOwnershipIn(message) is { } dubious)
        {
            string path = _requestedPath ?? dubious.Folder;
            Run(async () =>
            {
                if (await ErrorReporter.ReportDubiousOwnershipAsync(dubious))
                {
                    await OpenRepositoryAsync(path);
                }
            });
            return;
        }

        _ = new ErrorWindow(message, details).ShowDialog(OwnedWindows.FirstOrDefault(window => window.IsActive) ?? this);
    }
}
