using System.Globalization;
using System.Text;
using Avalonia.Input;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Scripts;
using GitExtensions.Xplat.Core.Settings;
using WinFormsKeys = System.Windows.Forms.Keys;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The main window's commands that have a hotkey.
/// </summary>
public enum BrowseCommand
{
    OpenRepository,
    CloseRepository,
    Commit,
    Refresh,
    Pull,
    Push,
    QuickPull,
    QuickPush,
    QuickFetch,
    Terminal,
    Settings,
    FocusFilter,
    FocusRevisionGrid,
    FocusLeftPanel,
    CreateBranch,
    CheckoutBranch,
    CreateTag,
    Merge,
    Rebase,
    Stash,
    StashPop,
    FindFileInSelectedCommit,
    AddNotes,
    FocusOutputHistoryAndToggleIfPanel,
    FocusCommitInfo,
    FocusDiff,
    FocusFileTree,
    FocusGpgInfo,
    FocusGitConsole,
    FocusBuildServerStatus,
    FocusNextTab,
    FocusPrevTab,
    ToggleLeftPanel,
    ManageWorkTrees,
    GitGui,
    GitGitK,
    QuickPullOrFetch,
    StashStaged,
    GoToSuperproject,
    GoToSubmodule,
    EditFile,
    GoToChild,
    GoToParent,
    OpenAsTempFile,
    OpenAsTempFileWith,
    OpenCommitsWithDifftool,
    OpenWithDifftool,
    OpenWithDifftoolFirstToLocal,
    OpenWithDifftoolSelectedToLocal,
    ToggleBetweenArtificialAndHeadCommits,
}

/// <summary>
///  The commit window's commands that have a hotkey (upstream <c>FormCommit.Command</c>).
/// </summary>
public enum CommitCommand
{
    FocusUnstagedFiles,
    FocusSelectedDiff,
    FocusStagedFiles,
    FocusCommitMessage,
    StageAll,
    OpenWithDifftool,
    Refresh,
    SelectNext,
    SelectNextAlternativeHotkey1,
    SelectNextAlternativeHotkey2,
    SelectPrevious,
    SelectPreviousAlternativeHotkey1,
    SelectPreviousAlternativeHotkey2,
    ConventionalCommitPrefixMessage,
    ConventionalCommitPrefixMessageWithScope,
    ToggleSelectionFilter,
    AddSelectionToCommitMessage,
    CreateBranch,
}

/// <summary>
///  The diff view's commands that have a hotkey (upstream <c>FileViewer.Command</c>); they act while the diff has the focus.
/// </summary>
public enum DiffCommand
{
    NextChange,
    PreviousChange,
    StageLines,
    UnstageLines,
    ResetLines,
    StageHunk,
    UnstageHunk,
    ResetHunk,
    IgnoreAllWhitespace,
    IncreaseContext,
    DecreaseContext,
    ShowEntireFile,
    Find,

    /// <summary>
    ///  Find and replace in a viewer that can be edited, as upstream's; plain find in one that cannot.
    /// </summary>
    Replace,
    FindNextOrOpenWithDifftool,
    FindPrevious,
    GoToLine,
    ShowSyntaxHighlighting,
    ShowGitWordColoring,
    ShowDifftastic,
    TreatFileAsText,
    NextOccurrence,
    PreviousOccurrence,
}

/// <summary>
///  The left panel's commands that have a hotkey (upstream <c>RepoObjectsTree.Command</c>).
/// </summary>
public enum LeftPanelCommand
{
    Delete,
    Rename,
    Search,
    MultiSelect,
    MultiSelectWithChildren,
}

/// <summary>
///  The commands of upstream's Diff tab file list (<c>RevisionDiffControl.Command</c>) that the browse window's Diff tab
///  has; they act while its file list has the focus.
/// </summary>
public enum BrowseDiffCommand
{
    DeleteSelectedFiles,
    ShowHistory,
    Blame,
    OpenWithDifftool,
    EditFile,
    ResetSelectedFiles,
    StageSelectedFile,
    UnStageSelectedFile,
    ShowFileTree,
    GoToFirstParent,
    GoToLastParent,
    OpenWorkingDirectoryFile,
    RenameMove,
    FindFile,
    FindInCommitFilesUsingGitGrepDiffTab,
    FindInCommitFilesUsingGitGrepFileTreeTab,
    OpenAsTempFile,
    OpenAsTempFileWith,
    OpenWithDifftoolFirstToLocal,
    OpenWithDifftoolSelectedToLocal,
    FilterFileInGrid,
    OpenWorkingDirectoryFileWith,
    AddFileToGitIgnore,
    SelectFirstGroupChanges,
    OpenInVisualStudio,
}

/// <summary>
///  Upstream <c>FormStash.Command</c>: in the new shell they act on the left panel's stash list.
/// </summary>
public enum StashCommand
{
    NextStash,
    PreviousStash,
    Refresh,
}

/// <summary>
///  The conflicts window's commands that have a hotkey (upstream <c>FormResolveConflicts.Commands</c>).
/// </summary>
public enum ConflictsCommand
{
    Merge,
    Rescan,
    ChooseRemote,
    ChooseLocal,
    ChooseBase,
}

/// <summary>
///  The hotkeys of one window: upstream's defaults (<c>HotkeySettingsManager</c>, the window's section), replaced by what
///  the user stored in upstream's <c>SerializedHotkeys</c> setting under the same section, so a hotkey changed in either app
///  applies in both. Ctrl becomes Cmd on macOS, the platform's command modifier, and a key macOS keeps for itself has another
///  default there.
/// </summary>
public sealed class HotkeyTable<TCommand>
    where TCommand : struct
{
    private readonly string _section;
    private readonly IReadOnlyDictionary<TCommand, (int Code, string Name)> _upstreamCommands;
    private readonly IReadOnlyDictionary<TCommand, WinFormsKeys> _upstreamDefaults;
    private readonly IReadOnlyDictionary<TCommand, WinFormsKeys> _macOSDefaults;
    private readonly IReadOnlyDictionary<TCommand, WinFormsKeys> _defaults;
    private Dictionary<TCommand, WinFormsKeys> _current;

    /// <param name="section">Upstream's <c>HotkeySettingsName</c> of the window.</param>
    /// <param name="upstreamCommands">Upstream's command code and name of each command the user can change.</param>
    /// <param name="defaults">Upstream's default keys; a command missing from <paramref name="upstreamCommands"/> keeps its key.</param>
    /// <param name="macOSDefaults">The keys that differ on macOS, because the system or its conventions take upstream's.</param>
    /// <param name="windowsOnly">The commands whose feature only Windows has: elsewhere the page does not list them.</param>
    public HotkeyTable(string section, IReadOnlyDictionary<TCommand, (int Code, string Name)> upstreamCommands,
        IReadOnlyDictionary<TCommand, WinFormsKeys> defaults,
        IReadOnlyDictionary<TCommand, WinFormsKeys>? macOSDefaults = null, IReadOnlyList<TCommand>? windowsOnly = null)
    {
        _section = section;
        _upstreamCommands = windowsOnly is null || OperatingSystem.IsWindows()
            ? upstreamCommands
            : upstreamCommands.Where(command => !windowsOnly.Contains(command.Key)).ToDictionary();
        _upstreamDefaults = defaults;
        _macOSDefaults = macOSDefaults ?? new Dictionary<TCommand, WinFormsKeys>();
        _defaults = Defaults(OperatingSystem.IsMacOS());
        _current = new Dictionary<TCommand, WinFormsKeys>(_defaults);
    }

    /// <summary>
    ///  Upstream's <c>HotkeySettingsName</c> of the window, which its Hotkeys page lists.
    /// </summary>
    public string Section => _section;

    /// <summary>
    ///  The commands whose hotkey can be changed, i.e. those upstream stores, in upstream's order.
    /// </summary>
    public IReadOnlyList<TCommand> Configurable => [.. _upstreamCommands.Keys];

    /// <summary>
    ///  The default keys on macOS or on the other OSes, whichever OS this runs on, so a test on any OS can check both.
    /// </summary>
    public IReadOnlyDictionary<TCommand, WinFormsKeys> Defaults(bool macOS)
    {
        if (!macOS)
        {
            return _upstreamDefaults;
        }

        Dictionary<TCommand, WinFormsKeys> defaults = new(_upstreamDefaults);
        foreach ((TCommand command, WinFormsKeys keys) in _macOSDefaults)
        {
            defaults[command] = keys;
        }

        return defaults;
    }

    /// <summary>
    ///  Upstream's name of the command, which its Hotkeys page shows; a script's is its display name.
    /// </summary>
    public string NameOf(TCommand command) => _upstreamCommands[command].Name;

    /// <summary>
    ///  Upstream's keys of the command, also one this OS's shell cannot be pressed with; none for a command without keys.
    /// </summary>
    public WinFormsKeys KeysOf(TCommand command, bool byDefault = false)
        => (byDefault ? _defaults : _current).GetValueOrDefault(command);

    /// <summary>
    ///  Uses upstream's defaults, replaced by this section's hotkeys in <paramref name="serializedHotkeys"/>. A stored hotkey
    ///  is matched by its command code, as upstream matches it.
    /// </summary>
    public void Load(string? serializedHotkeys)
    {
        Dictionary<TCommand, WinFormsKeys> current = new(_defaults);
        IReadOnlyDictionary<int, UpstreamHotkey> stored = UpstreamHotkeys.ReadByCode(serializedHotkeys, _section);
        foreach ((TCommand command, (int code, _)) in _upstreamCommands)
        {
            if (stored.TryGetValue(code, out UpstreamHotkey? hotkey))
            {
                current[command] = hotkey.KeyData;
            }
        }

        _current = current;
    }

    /// <summary>
    ///  <paramref name="serializedHotkeys"/> with the given commands' keys changed, ready to store in the upstream setting.
    /// </summary>
    public string Save(string? serializedHotkeys, IReadOnlyDictionary<TCommand, KeyGesture?> changes)
        => UpstreamHotkeys.Write(serializedHotkeys, _section,
            changes.Where(change => _upstreamCommands.ContainsKey(change.Key))
                .Select(change => new UpstreamHotkey(_upstreamCommands[change.Key].Code,
                    _upstreamCommands[change.Key].Name,
                    change.Value is { } gesture ? Hotkeys.ToWinFormsKeys(gesture) : WinFormsKeys.None)));

    /// <summary>
    ///  The command's default hotkey on this OS, or null when it has none.
    /// </summary>
    public KeyGesture? DefaultGestureFor(TCommand command)
        => _defaults.TryGetValue(command, out WinFormsKeys keys) ? Hotkeys.ToGesture(keys) : null;

    /// <summary>
    ///  The command's hotkey, or null when it has none.
    /// </summary>
    public KeyGesture? GestureFor(TCommand command)
        => _current.TryGetValue(command, out WinFormsKeys keys) ? Hotkeys.ToGesture(keys) : null;

    /// <summary>
    ///  The command whose hotkey is <paramref name="e"/>, or null.
    /// </summary>
    public TCommand? Match(KeyEventArgs e)
    {
        foreach (TCommand command in _current.Keys)
        {
            if (GestureFor(command) is { } gesture && gesture.Matches(e))
            {
                return command;
            }
        }

        return null;
    }
}

/// <summary>
///  The hotkey tables of the windows that have upstream hotkeys, and the key conversions between Avalonia and the WinForms
///  values upstream stores. The members without a table name act on the browse window's table.
/// </summary>
public static class Hotkeys
{
    /// <summary>
    ///  The browse window (upstream FormBrowse). Refresh is not a FormBrowse command upstream (F5 is handled by the grid),
    ///  so it keeps its fixed key.
    /// </summary>
    public static HotkeyTable<BrowseCommand> Browse { get; } = new(UpstreamHotkeys.BrowseFormName,
        new Dictionary<BrowseCommand, (int, string)>
        {
            [BrowseCommand.AddNotes] = (8, "AddNotes"),
            [BrowseCommand.CheckoutBranch] = (10, "CheckoutBranch"),
            [BrowseCommand.CloseRepository] = (15, "CloseRepository"),
            [BrowseCommand.Commit] = (7, "Commit"),
            [BrowseCommand.CreateBranch] = (41, "CreateBranch"),
            [BrowseCommand.CreateTag] = (43, "CreateTag"),
            [BrowseCommand.EditFile] = (22, "EditFile"),
            [BrowseCommand.FindFileInSelectedCommit] = (9, "FindFileInSelectedCommit"),
            [BrowseCommand.FocusLeftPanel] = (25, "FocusLeftPanel"),
            [BrowseCommand.FocusRevisionGrid] = (3, "FocusRevisionGrid"),
            [BrowseCommand.FocusCommitInfo] = (4, "FocusCommitInfo"),
            [BrowseCommand.FocusDiff] = (5, "FocusDiff"),
            [BrowseCommand.FocusFileTree] = (6, "FocusFileTree"),
            [BrowseCommand.FocusGpgInfo] = (26, "FocusGpgInfo"),
            [BrowseCommand.FocusGitConsole] = (29, "FocusGitConsole"),
            [BrowseCommand.FocusBuildServerStatus] = (30, "FocusBuildServerStatus"),
            [BrowseCommand.FocusOutputHistoryAndToggleIfPanel] = (47, "FocusOutputHistoryAndToggleIfPanel"),
            [BrowseCommand.FocusNextTab] = (31, "FocusNextTab"),
            [BrowseCommand.FocusPrevTab] = (32, "FocusPrevTab"),
            [BrowseCommand.FocusFilter] = (18, "FocusFilter"),
            [BrowseCommand.Terminal] = (0, "GitBash"),
            [BrowseCommand.GitGui] = (1, "GitGui"),
            [BrowseCommand.GitGitK] = (2, "GitGitK"),
            [BrowseCommand.GoToChild] = (37, "GoToChild"),
            [BrowseCommand.GoToParent] = (38, "GoToParent"),
            [BrowseCommand.GoToSubmodule] = (28, "GoToSubmodule"),
            [BrowseCommand.GoToSuperproject] = (27, "GoToSuperproject"),
            [BrowseCommand.ManageWorkTrees] = (49, "ManageWorkTrees"),
            [BrowseCommand.Merge] = (42, "MergeBranches"),
            [BrowseCommand.OpenAsTempFile] = (23, "OpenAsTempFile"),
            [BrowseCommand.OpenAsTempFileWith] = (24, "OpenAsTempFileWith"),
            [BrowseCommand.OpenCommitsWithDifftool] = (35, "OpenCommitsWithDifftool"),
            [BrowseCommand.OpenRepository] = (45, "OpenRepo"),
            [BrowseCommand.Settings] = (20, "OpenSettings"),
            [BrowseCommand.OpenWithDifftool] = (19, "OpenWithDifftool"),
            [BrowseCommand.OpenWithDifftoolFirstToLocal] = (33, "OpenWithDifftoolFirstToLocal"),
            [BrowseCommand.OpenWithDifftoolSelectedToLocal] = (34, "OpenWithDifftoolSelectedToLocal"),
            [BrowseCommand.Pull] = (39, "PullOrFetch"),
            [BrowseCommand.Push] = (40, "Push"),
            [BrowseCommand.QuickFetch] = (11, "QuickFetch"),
            [BrowseCommand.QuickPull] = (12, "QuickPull"),
            [BrowseCommand.QuickPullOrFetch] = (48, "QuickPullOrFetch"),
            [BrowseCommand.QuickPush] = (13, "QuickPush"),
            [BrowseCommand.Rebase] = (44, "Rebase"),
            [BrowseCommand.Stash] = (16, "Stash"),
            [BrowseCommand.StashPop] = (17, "StashPop"),
            [BrowseCommand.StashStaged] = (46, "StashStaged"),
            [BrowseCommand.ToggleBetweenArtificialAndHeadCommits] = (36, "ToggleBetweenArtificialAndHeadCommits"),
            [BrowseCommand.ToggleLeftPanel] = (21, "ToggleLeftPanel"),
        },
        new Dictionary<BrowseCommand, WinFormsKeys>
        {
            [BrowseCommand.OpenRepository] = WinFormsKeys.Control | WinFormsKeys.O,
            [BrowseCommand.CloseRepository] = WinFormsKeys.Control | WinFormsKeys.W,
            [BrowseCommand.Commit] = WinFormsKeys.Control | WinFormsKeys.Space,
            [BrowseCommand.Refresh] = WinFormsKeys.F5,
            [BrowseCommand.Pull] = WinFormsKeys.Control | WinFormsKeys.Down,
            [BrowseCommand.Push] = WinFormsKeys.Control | WinFormsKeys.Up,
            [BrowseCommand.QuickPull] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.P,
            [BrowseCommand.QuickPush] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.Up,
            [BrowseCommand.QuickFetch] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.Down,
            [BrowseCommand.Terminal] = WinFormsKeys.Control | WinFormsKeys.G,
            [BrowseCommand.Settings] = WinFormsKeys.Control | WinFormsKeys.Oemcomma,
            [BrowseCommand.FocusFilter] = WinFormsKeys.Control | WinFormsKeys.E,
            [BrowseCommand.FocusRevisionGrid] = WinFormsKeys.Control | WinFormsKeys.D1,
            [BrowseCommand.FocusLeftPanel] = WinFormsKeys.Control | WinFormsKeys.D0,
            [BrowseCommand.CreateBranch] = WinFormsKeys.Control | WinFormsKeys.B,
            [BrowseCommand.CheckoutBranch] = WinFormsKeys.Control | WinFormsKeys.OemPeriod,
            [BrowseCommand.CreateTag] = WinFormsKeys.Control | WinFormsKeys.T,
            [BrowseCommand.Merge] = WinFormsKeys.Control | WinFormsKeys.M,
            [BrowseCommand.Rebase] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.E,
            [BrowseCommand.Stash] = WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.Up,
            [BrowseCommand.StashPop] = WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.Down,
            [BrowseCommand.FindFileInSelectedCommit] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.F,
            [BrowseCommand.AddNotes] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.N,
            [BrowseCommand.FocusOutputHistoryAndToggleIfPanel] = WinFormsKeys.Control | WinFormsKeys.D9,
            [BrowseCommand.FocusCommitInfo] = WinFormsKeys.Control | WinFormsKeys.D2,
            [BrowseCommand.FocusDiff] = WinFormsKeys.Control | WinFormsKeys.D3,
            [BrowseCommand.FocusFileTree] = WinFormsKeys.Control | WinFormsKeys.D4,
            [BrowseCommand.FocusGpgInfo] = WinFormsKeys.Control | WinFormsKeys.D5,
            [BrowseCommand.FocusGitConsole] = WinFormsKeys.Control | WinFormsKeys.D6,
            [BrowseCommand.FocusBuildServerStatus] = WinFormsKeys.Control | WinFormsKeys.D7,
            [BrowseCommand.FocusNextTab] = WinFormsKeys.Control | WinFormsKeys.Tab,
            [BrowseCommand.FocusPrevTab] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.Tab,
            [BrowseCommand.ToggleLeftPanel] = WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.C,
            [BrowseCommand.ManageWorkTrees] = WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.W,
            [BrowseCommand.QuickPullOrFetch] = WinFormsKeys.F8,
            [BrowseCommand.StashStaged] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.Alt | WinFormsKeys.Up,
            [BrowseCommand.EditFile] = WinFormsKeys.F4,
            [BrowseCommand.GoToChild] = WinFormsKeys.Control | WinFormsKeys.N,
            [BrowseCommand.GoToParent] = WinFormsKeys.Control | WinFormsKeys.P,
            [BrowseCommand.OpenAsTempFile] = WinFormsKeys.Control | WinFormsKeys.F3,
            [BrowseCommand.OpenAsTempFileWith] = WinFormsKeys.Shift | WinFormsKeys.Control | WinFormsKeys.F3,
            [BrowseCommand.OpenWithDifftool] = WinFormsKeys.F3,
            [BrowseCommand.OpenWithDifftoolFirstToLocal] = WinFormsKeys.Alt | WinFormsKeys.F3,
            [BrowseCommand.OpenWithDifftoolSelectedToLocal] = WinFormsKeys.Shift | WinFormsKeys.Alt | WinFormsKeys.F3,
            [BrowseCommand.ToggleBetweenArtificialAndHeadCommits] = WinFormsKeys.Control | WinFormsKeys.OemBackslash,
        },
        macOSDefaults: new Dictionary<BrowseCommand, WinFormsKeys>
        {
            // Spotlight's key, so upstream's never arrives. The same key commits in the commit window it opens.
            [BrowseCommand.Commit] = WinFormsKeys.Control | WinFormsKeys.Return,

            // Minimize's key. Cmd+Shift+M is the grid's "hide merge commits".
            [BrowseCommand.Merge] = WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.M,

            // The application switcher's keys; Cmd+Shift+] and Cmd+Shift+[ switch tabs in macOS apps.
            [BrowseCommand.FocusNextTab] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.OemCloseBrackets,
            [BrowseCommand.FocusPrevTab] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.OemOpenBrackets,
        },
        windowsOnly: [BrowseCommand.FocusGitConsole]);

    /// <summary>
    ///  The commit window (upstream FormCommit): the commands the new shell's commit window has, with upstream's codes and
    ///  defaults.
    /// </summary>
    public static HotkeyTable<CommitCommand> Commit { get; } = new(UpstreamHotkeys.CommitFormName,
        new Dictionary<CommitCommand, (int, string)>
        {
            [CommitCommand.AddSelectionToCommitMessage] = (16, "AddSelectionToCommitMessage"),
            [CommitCommand.ConventionalCommitPrefixMessage] = (25, "ConventionalCommit_PrefixMessage"),
            [CommitCommand.ConventionalCommitPrefixMessageWithScope] =
                (26, "ConventionalCommit_PrefixMessageWithScope"),
            [CommitCommand.CreateBranch] = (17, "CreateBranch"),
            [CommitCommand.FocusUnstagedFiles] = (2, "FocusUnstagedFiles"),
            [CommitCommand.FocusSelectedDiff] = (3, "FocusSelectedDiff"),
            [CommitCommand.FocusStagedFiles] = (4, "FocusStagedFiles"),
            [CommitCommand.FocusCommitMessage] = (5, "FocusCommitMessage"),
            [CommitCommand.OpenWithDifftool] = (12, "OpenWithDifftool"),
            [CommitCommand.Refresh] = (18, "Refresh"),
            [CommitCommand.SelectNext] = (19, "SelectNext"),
            [CommitCommand.SelectNextAlternativeHotkey1] = (20, "SelectNext_AlternativeHotkey1"),
            [CommitCommand.SelectNextAlternativeHotkey2] = (21, "SelectNext_AlternativeHotkey2"),
            [CommitCommand.SelectPrevious] = (22, "SelectPrevious"),
            [CommitCommand.SelectPreviousAlternativeHotkey1] = (23, "SelectPrevious_AlternativeHotkey1"),
            [CommitCommand.SelectPreviousAlternativeHotkey2] = (24, "SelectPrevious_AlternativeHotkey2"),
            [CommitCommand.StageAll] = (11, "StageAll"),
            [CommitCommand.ToggleSelectionFilter] = (10, "ToggleSelectionFilter"),
        },
        new Dictionary<CommitCommand, WinFormsKeys>
        {
            [CommitCommand.FocusUnstagedFiles] = WinFormsKeys.Control | WinFormsKeys.D1,
            [CommitCommand.FocusSelectedDiff] = WinFormsKeys.Control | WinFormsKeys.D2,
            [CommitCommand.FocusStagedFiles] = WinFormsKeys.Control | WinFormsKeys.D3,
            [CommitCommand.FocusCommitMessage] = WinFormsKeys.Control | WinFormsKeys.D4,
            [CommitCommand.StageAll] = WinFormsKeys.Control | WinFormsKeys.S,
            [CommitCommand.OpenWithDifftool] = WinFormsKeys.F3,
            [CommitCommand.Refresh] = WinFormsKeys.F5,
            [CommitCommand.SelectNext] = WinFormsKeys.Control | WinFormsKeys.N,
            [CommitCommand.SelectNextAlternativeHotkey1] = WinFormsKeys.Alt | WinFormsKeys.Down,
            [CommitCommand.SelectNextAlternativeHotkey2] = WinFormsKeys.Alt | WinFormsKeys.Right,
            [CommitCommand.SelectPrevious] = WinFormsKeys.Control | WinFormsKeys.P,
            [CommitCommand.SelectPreviousAlternativeHotkey1] = WinFormsKeys.Alt | WinFormsKeys.Up,
            [CommitCommand.SelectPreviousAlternativeHotkey2] = WinFormsKeys.Alt | WinFormsKeys.Left,
            [CommitCommand.ConventionalCommitPrefixMessage] = WinFormsKeys.Control | WinFormsKeys.T,
            [CommitCommand.ConventionalCommitPrefixMessageWithScope] =
                WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.T,
            [CommitCommand.ToggleSelectionFilter] = WinFormsKeys.Control | WinFormsKeys.F,
            [CommitCommand.AddSelectionToCommitMessage] = WinFormsKeys.C,
            [CommitCommand.CreateBranch] = WinFormsKeys.Control | WinFormsKeys.B,
        });

    /// <summary>
    ///  The revision grid (upstream RevisionGridControl, section "RevisionGrid"): the commands the new shell's grid has.
    /// </summary>
    public static HotkeyTable<GridCommand> Grid { get; } = new(UpstreamHotkeys.RevisionGridName,
        new Dictionary<GridCommand, (int, string)>
        {
            [GridCommand.CompareSelectedCommits] = (30, "CompareSelectedCommits"),
            [GridCommand.CompareToBase] = (24, "CompareToBase"),
            [GridCommand.CompareToBranch] = (29, "CompareToBranch"),
            [GridCommand.CompareToCurrentBranch] = (28, "CompareToCurrentBranch"),
            [GridCommand.CompareToWorkingDirectory] = (27, "CompareToWorkingDirectory"),
            [GridCommand.CreateAmendCommit] = (44, "CreateAmendCommit"),
            [GridCommand.CreateFixupCommit] = (25, "CreateFixupCommit"),
            [GridCommand.CreateSquashCommit] = (43, "CreateSquashCommit"),
            [GridCommand.DeleteRef] = (41, "DeleteRef"),
            [GridCommand.GoToChild] = (15, "GoToChild"),
            [GridCommand.GoToCommit] = (20, "GoToCommit"),
            [GridCommand.GoToFirstParent] = (45, "GoToFirstParent"),
            [GridCommand.GoToLastParent] = (46, "GoToLastParent"),
            [GridCommand.GoToMergeBase] = (31, "GoToMergeBase"),
            [GridCommand.GoToParent] = (14, "GoToParent"),
            [GridCommand.NavigateBackward] = (21, "NavigateBackward"),
            [GridCommand.NavigateBackwardAlternativeHotkey] = (39, "NavigateBackward_AlternativeHotkey"),
            [GridCommand.NavigateForward] = (22, "NavigateForward"),
            [GridCommand.NavigateForwardAlternativeHotkey] = (40, "NavigateForward_AlternativeHotkey"),
            [GridCommand.NextQuickSearch] = (17, "NextQuickSearch"),
            [GridCommand.OpenCommitsWithDifftool] = (32, "OpenCommitsWithDifftool"),
            [GridCommand.PrevQuickSearch] = (18, "PrevQuickSearch"),
            [GridCommand.RenameRef] = (42, "RenameRef"),
            [GridCommand.ResetRevisionPathFilter] = (37, "ResetRevisionPathFilter"),
            [GridCommand.ResetRevisionFilter] = (36, "ResetRevisionFilter"),
            [GridCommand.RevisionFilter] = (1, "RevisionFilter"),
            [GridCommand.SelectAsBaseToCompare] = (23, "SelectAsBaseToCompare"),
            [GridCommand.SelectCurrentRevision] = (19, "SelectCurrentRevision"),
            [GridCommand.SelectNextForkPointAsDiffBase] = (38, "SelectNextForkPointAsDiffBase"),
            [GridCommand.ShowAllBranches] = (9, "ShowAllBranches"),
            [GridCommand.ShowCurrentBranchOnly] = (10, "ShowCurrentBranchOnly"),
            [GridCommand.ShowFilteredBranches] = (11, "ShowFilteredBranches"),
            [GridCommand.ShowFirstParent] = (13, "ShowFirstParent"),
            [GridCommand.ShowReflogReferences] = (34, "ShowReflogReferences"),
            [GridCommand.ShowRemoteBranches] = (12, "ShowRemoteBranches"),
            [GridCommand.ToggleAuthorDateCommitDate] = (2, "ToggleAuthorDateCommitDate"),
            [GridCommand.ToggleBetweenArtificialAndHeadCommits] = (33, "ToggleBetweenArtificialAndHeadCommits"),
            [GridCommand.ToggleDrawNonRelativesGray] = (5, "ToggleDrawNonRelativesGray"),
            [GridCommand.ToggleHighlightSelectedBranch] = (16, "ToggleHighlightSelectedBranch"),
            [GridCommand.ToggleOrderRevisionsByDate] = (3, "ToggleOrderRevisionsByDate"),
            [GridCommand.ToggleRevisionGraph] = (0, "ToggleRevisionGraph"),
            [GridCommand.ToggleShowGitNotes] = (6, "ToggleShowGitNotes"),
            [GridCommand.ToggleShowGitNotesColumn] = (47, "ToggleShowGitNotesColumn"),
            [GridCommand.ToggleHideMergeCommits] = (8, "ToggleHideMergeCommits"),
            [GridCommand.ToggleShowRelativeDate] = (4, "ToggleShowRelativeDate"),
            [GridCommand.ToggleShowTags] = (26, "ToggleShowTags"),
        },
        new Dictionary<GridCommand, WinFormsKeys>
        {
            [GridCommand.GoToParent] = WinFormsKeys.Control | WinFormsKeys.P,
            [GridCommand.GoToChild] = WinFormsKeys.Control | WinFormsKeys.N,
            [GridCommand.SelectCurrentRevision] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.C,
            [GridCommand.RevisionFilter] = WinFormsKeys.Control | WinFormsKeys.I,
            [GridCommand.ResetRevisionPathFilter] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.H,
            [GridCommand.ResetRevisionFilter] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.I,
            [GridCommand.ShowAllBranches] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.A,
            [GridCommand.ShowCurrentBranchOnly] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.U,
            [GridCommand.ToggleHideMergeCommits] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.M,
            [GridCommand.ShowFirstParent] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.S,
            [GridCommand.ToggleHighlightSelectedBranch] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.B,
            [GridCommand.NextQuickSearch] = WinFormsKeys.Alt | WinFormsKeys.Down,
            [GridCommand.PrevQuickSearch] = WinFormsKeys.Alt | WinFormsKeys.Up,
            [GridCommand.GoToFirstParent] = WinFormsKeys.Control | WinFormsKeys.Left,
            [GridCommand.GoToLastParent] = WinFormsKeys.Control | WinFormsKeys.Right,
            [GridCommand.ToggleBetweenArtificialAndHeadCommits] = WinFormsKeys.Control | WinFormsKeys.OemBackslash,
            [GridCommand.NavigateBackward] = WinFormsKeys.Alt | WinFormsKeys.Left,
            [GridCommand.NavigateForward] = WinFormsKeys.Alt | WinFormsKeys.Right,
            [GridCommand.GoToCommit] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.G,
            [GridCommand.GoToMergeBase] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.K,
            [GridCommand.CreateFixupCommit] = WinFormsKeys.Control | WinFormsKeys.X,
            [GridCommand.CreateSquashCommit] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.X,
            [GridCommand.SelectAsBaseToCompare] = WinFormsKeys.Control | WinFormsKeys.L,
            [GridCommand.CompareToBase] = WinFormsKeys.Control | WinFormsKeys.R,
            [GridCommand.CompareToWorkingDirectory] = WinFormsKeys.Control | WinFormsKeys.D,
            [GridCommand.ShowFilteredBranches] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.T,
            [GridCommand.ShowRemoteBranches] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.R,
            [GridCommand.ToggleShowTags] = WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.T,
            [GridCommand.ShowReflogReferences] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.L,
            [GridCommand.SelectNextForkPointAsDiffBase] = WinFormsKeys.Control | WinFormsKeys.K,
            [GridCommand.NavigateBackwardAlternativeHotkey] = WinFormsKeys.BrowserBack,
            [GridCommand.NavigateForwardAlternativeHotkey] = WinFormsKeys.BrowserForward,
            [GridCommand.DeleteRef] = WinFormsKeys.Delete,
            [GridCommand.RenameRef] = WinFormsKeys.F2,
        });

    /// <summary>
    ///  The diff view (upstream FileViewer, section "FileViewer").
    /// </summary>
    public static HotkeyTable<DiffCommand> Diff { get; } = new(UpstreamHotkeys.FileViewerName,
        new Dictionary<DiffCommand, (int, string)>
        {
            [DiffCommand.Find] = (0, "Find"),
            [DiffCommand.Replace] = (16, "Replace"),
            [DiffCommand.FindNextOrOpenWithDifftool] = (8, "FindNextOrOpenWithDifftool"),
            [DiffCommand.FindPrevious] = (9, "FindPrevious"),
            [DiffCommand.GoToLine] = (1, "GoToLine"),
            [DiffCommand.IncreaseContext] = (2, "IncreaseNumberOfVisibleLines"),
            [DiffCommand.DecreaseContext] = (3, "DecreaseNumberOfVisibleLines"),
            [DiffCommand.NextChange] = (6, "NextChange"),
            [DiffCommand.PreviousChange] = (7, "PreviousChange"),
            [DiffCommand.ShowEntireFile] = (4, "ShowEntireFile"),
            [DiffCommand.ShowSyntaxHighlighting] = (17, "ShowSyntaxHighlighting"),
            [DiffCommand.ShowGitWordColoring] = (18, "ShowGitWordColoring"),
            [DiffCommand.ShowDifftastic] = (19, "ShowDifftastic"),
            [DiffCommand.TreatFileAsText] = (5, "TreatFileAsText"),
            [DiffCommand.NextOccurrence] = (10, "NextOccurrence"),
            [DiffCommand.PreviousOccurrence] = (11, "PreviousOccurrence"),
            [DiffCommand.StageLines] = (12, "StageLines"),
            [DiffCommand.UnstageLines] = (13, "UnstageLines"),
            [DiffCommand.ResetLines] = (14, "ResetLines"),
            [DiffCommand.StageHunk] = (20, "StageHunk"),
            [DiffCommand.UnstageHunk] = (21, "UnstageHunk"),
            [DiffCommand.ResetHunk] = (22, "ResetHunk"),
            [DiffCommand.IgnoreAllWhitespace] = (15, "IgnoreAllWhitespace"),
        },
        new Dictionary<DiffCommand, WinFormsKeys>
        {
            [DiffCommand.NextChange] = WinFormsKeys.Alt | WinFormsKeys.Down,
            [DiffCommand.PreviousChange] = WinFormsKeys.Alt | WinFormsKeys.Up,
            [DiffCommand.StageLines] = WinFormsKeys.S,
            [DiffCommand.UnstageLines] = WinFormsKeys.U,
            [DiffCommand.ResetLines] = WinFormsKeys.R,
            [DiffCommand.StageHunk] = WinFormsKeys.Shift | WinFormsKeys.S,
            [DiffCommand.UnstageHunk] = WinFormsKeys.Shift | WinFormsKeys.U,
            [DiffCommand.ResetHunk] = WinFormsKeys.Shift | WinFormsKeys.R,
            [DiffCommand.IgnoreAllWhitespace] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.W,
            [DiffCommand.IncreaseContext] = WinFormsKeys.Control | WinFormsKeys.Oemplus,
            [DiffCommand.DecreaseContext] = WinFormsKeys.Control | WinFormsKeys.OemMinus,
            [DiffCommand.ShowEntireFile] = WinFormsKeys.Control | WinFormsKeys.E,
            [DiffCommand.Find] = WinFormsKeys.Control | WinFormsKeys.F,
            [DiffCommand.Replace] = WinFormsKeys.Control | WinFormsKeys.H,
            [DiffCommand.FindNextOrOpenWithDifftool] = WinFormsKeys.F3,
            [DiffCommand.FindPrevious] = WinFormsKeys.Shift | WinFormsKeys.F3,
            [DiffCommand.GoToLine] = WinFormsKeys.Control | WinFormsKeys.G,
            [DiffCommand.ShowSyntaxHighlighting] = WinFormsKeys.X,
            [DiffCommand.ShowGitWordColoring] = WinFormsKeys.Control | WinFormsKeys.D,
            [DiffCommand.ShowDifftastic] = WinFormsKeys.Control | WinFormsKeys.T,
            [DiffCommand.NextOccurrence] = WinFormsKeys.Alt | WinFormsKeys.Right,
            [DiffCommand.PreviousOccurrence] = WinFormsKeys.Alt | WinFormsKeys.Left,
        },
        macOSDefaults: new Dictionary<DiffCommand, WinFormsKeys>
        {
            // Hide's key. This is macOS's own for find and replace.
            [DiffCommand.Replace] = WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.F,
        });

    /// <summary>
    ///  The left panel (upstream RepoObjectsTree, section "LeftPanel").
    /// </summary>
    public static HotkeyTable<LeftPanelCommand> LeftPanel { get; } = new(UpstreamHotkeys.LeftPanelName,
        new Dictionary<LeftPanelCommand, (int, string)>
        {
            [LeftPanelCommand.Delete] = (0, "Delete"),
            [LeftPanelCommand.MultiSelect] = (3, "MultiSelect"),
            [LeftPanelCommand.MultiSelectWithChildren] = (4, "MultiSelectWithChildren"),
            [LeftPanelCommand.Rename] = (1, "Rename"),
            [LeftPanelCommand.Search] = (2, "Search"),
        },
        new Dictionary<LeftPanelCommand, WinFormsKeys>
        {
            [LeftPanelCommand.Delete] = WinFormsKeys.Delete,
            [LeftPanelCommand.Rename] = WinFormsKeys.F2,
            [LeftPanelCommand.Search] = WinFormsKeys.F3,
            [LeftPanelCommand.MultiSelect] = WinFormsKeys.Control | WinFormsKeys.Space,
            [LeftPanelCommand.MultiSelectWithChildren] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.Space,
        },
        macOSDefaults: new Dictionary<LeftPanelCommand, WinFormsKeys>
        {
            // Spotlight's key. Option, as no text is typed while the tree has the focus.
            [LeftPanelCommand.MultiSelect] = WinFormsKeys.Alt | WinFormsKeys.Space,
        });

    /// <summary>
    ///  The Diff tab's file list (upstream RevisionDiffControl, section "BrowseDiff"): upstream's codes and defaults of the
    ///  commands the tab has.
    /// </summary>
    public static HotkeyTable<BrowseDiffCommand> BrowseDiff { get; } = new(UpstreamHotkeys.BrowseDiffName,
        new Dictionary<BrowseDiffCommand, (int, string)>
        {
            [BrowseDiffCommand.AddFileToGitIgnore] = (22, "AddFileToGitIgnore"),
            [BrowseDiffCommand.Blame] = (2, "Blame"),
            [BrowseDiffCommand.DeleteSelectedFiles] = (0, "DeleteSelectedFiles"),
            [BrowseDiffCommand.EditFile] = (4, "EditFile"),
            [BrowseDiffCommand.FilterFileInGrid] = (13, "FilterFileInGrid"),
            [BrowseDiffCommand.FindFile] = (15, "FindFile"),
            [BrowseDiffCommand.FindInCommitFilesUsingGitGrepDiffTab] = (17, "FindInCommitFilesUsingGitGrep_DiffTab"),
            [BrowseDiffCommand.FindInCommitFilesUsingGitGrepFileTreeTab] = (24, "FindInCommitFilesUsingGitGrep_FileTreeTab"),
            [BrowseDiffCommand.GoToFirstParent] = (18, "GoToFirstParent"),
            [BrowseDiffCommand.GoToLastParent] = (19, "GoToLastParent"),
            [BrowseDiffCommand.OpenAsTempFile] = (5, "OpenAsTempFile"),
            [BrowseDiffCommand.OpenAsTempFileWith] = (6, "OpenAsTempFileWith"),
            [BrowseDiffCommand.OpenInVisualStudio] = (21, "OpenInVisualStudio"),
            [BrowseDiffCommand.OpenWithDifftool] = (3, "OpenWithDifftool"),
            [BrowseDiffCommand.OpenWithDifftoolFirstToLocal] = (7, "OpenWithDifftoolFirstToLocal"),
            [BrowseDiffCommand.OpenWithDifftoolSelectedToLocal] = (8, "OpenWithDifftoolSelectedToLocal"),
            [BrowseDiffCommand.OpenWorkingDirectoryFile] = (20, "OpenWorkingDirectoryFile"),
            [BrowseDiffCommand.OpenWorkingDirectoryFileWith] = (16, "OpenWorkingDirectoryFileWith"),
            [BrowseDiffCommand.RenameMove] = (23, "RenameMove"),
            [BrowseDiffCommand.ResetSelectedFiles] = (9, "ResetSelectedFiles"),
            [BrowseDiffCommand.SelectFirstGroupChanges] = (14, "SelectFirstGroupChanges"),
            [BrowseDiffCommand.ShowFileTree] = (12, "ShowFileTree"),
            [BrowseDiffCommand.ShowHistory] = (1, "ShowHistory"),
            [BrowseDiffCommand.StageSelectedFile] = (10, "StageSelectedFile"),
            [BrowseDiffCommand.UnStageSelectedFile] = (11, "UnStageSelectedFile"),
        },
        new Dictionary<BrowseDiffCommand, WinFormsKeys>
        {
            [BrowseDiffCommand.DeleteSelectedFiles] = WinFormsKeys.Delete,
            [BrowseDiffCommand.ShowHistory] = WinFormsKeys.H,
            [BrowseDiffCommand.Blame] = WinFormsKeys.B,
            [BrowseDiffCommand.OpenWithDifftool] = WinFormsKeys.F3,
            [BrowseDiffCommand.EditFile] = WinFormsKeys.F4,
            [BrowseDiffCommand.ResetSelectedFiles] = WinFormsKeys.R,
            [BrowseDiffCommand.StageSelectedFile] = WinFormsKeys.S,
            [BrowseDiffCommand.UnStageSelectedFile] = WinFormsKeys.U,
            [BrowseDiffCommand.ShowFileTree] = WinFormsKeys.T,
            [BrowseDiffCommand.GoToFirstParent] = WinFormsKeys.Control | WinFormsKeys.Left,
            [BrowseDiffCommand.GoToLastParent] = WinFormsKeys.Control | WinFormsKeys.Right,
            [BrowseDiffCommand.OpenWorkingDirectoryFile] = WinFormsKeys.Shift | WinFormsKeys.F4,
            [BrowseDiffCommand.RenameMove] = WinFormsKeys.F2,
            [BrowseDiffCommand.FindInCommitFilesUsingGitGrepDiffTab] =
                WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.F,
            [BrowseDiffCommand.OpenAsTempFile] = WinFormsKeys.Control | WinFormsKeys.F3,
            [BrowseDiffCommand.OpenAsTempFileWith] = WinFormsKeys.Shift | WinFormsKeys.Control | WinFormsKeys.F3,
            [BrowseDiffCommand.OpenWithDifftoolFirstToLocal] = WinFormsKeys.Alt | WinFormsKeys.F3,
            [BrowseDiffCommand.OpenWithDifftoolSelectedToLocal] = WinFormsKeys.Shift | WinFormsKeys.Alt | WinFormsKeys.F3,
            [BrowseDiffCommand.FilterFileInGrid] = WinFormsKeys.F,
            [BrowseDiffCommand.OpenWorkingDirectoryFileWith] = WinFormsKeys.Shift | WinFormsKeys.Control | WinFormsKeys.F4,
            [BrowseDiffCommand.SelectFirstGroupChanges] = WinFormsKeys.Control | WinFormsKeys.A,
            [BrowseDiffCommand.OpenInVisualStudio] = WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.S,
        });

    /// <summary>
    ///  Upstream's stash window (FormStash, section "Stash"), for the left panel's stash list.
    /// </summary>
    public static HotkeyTable<StashCommand> Stash { get; } = new(UpstreamHotkeys.StashName,
        new Dictionary<StashCommand, (int, string)>
        {
            [StashCommand.NextStash] = (0, "NextStash"),
            [StashCommand.PreviousStash] = (1, "PreviousStash"),
            [StashCommand.Refresh] = (2, "Refresh"),
        },
        new Dictionary<StashCommand, WinFormsKeys>
        {
            [StashCommand.NextStash] = WinFormsKeys.Control | WinFormsKeys.N,
            [StashCommand.PreviousStash] = WinFormsKeys.Control | WinFormsKeys.P,
            [StashCommand.Refresh] = WinFormsKeys.F5,
        });

    /// <summary>
    ///  The conflicts window (upstream FormResolveConflicts, section "FormMergeConflicts").
    /// </summary>
    public static HotkeyTable<ConflictsCommand> Conflicts { get; } = new(UpstreamHotkeys.ResolveConflictsName,
        new Dictionary<ConflictsCommand, (int, string)>
        {
            [ConflictsCommand.ChooseBase] = (4, "ChooseBase"),
            [ConflictsCommand.ChooseLocal] = (3, "ChooseLocal"),
            [ConflictsCommand.ChooseRemote] = (2, "ChooseRemote"),
            [ConflictsCommand.Merge] = (0, "Merge"),
            [ConflictsCommand.Rescan] = (1, "Rescan"),
        },
        new Dictionary<ConflictsCommand, WinFormsKeys>
        {
            [ConflictsCommand.Merge] = WinFormsKeys.M,
            [ConflictsCommand.Rescan] = WinFormsKeys.F5,
            [ConflictsCommand.ChooseRemote] = WinFormsKeys.R,
            [ConflictsCommand.ChooseLocal] = WinFormsKeys.L,
            [ConflictsCommand.ChooseBase] = WinFormsKeys.B,
        });

    /// <summary>
    ///  The user scripts (upstream section "Scripts"): one command per named script, its <c>HotkeyCommandIdentifier</c>, with
    ///  no key by default. Upstream appends these to every window's hotkeys; rebuilt by <see cref="Load"/> from the stored
    ///  scripts.
    /// </summary>
    public static HotkeyTable<int> Scripts { get; private set; } = ScriptTable([]);

    /// <summary>
    ///  Ctrl, or Cmd on macOS.
    /// </summary>
    public static KeyModifiers CommandModifier => OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    /// <summary>
    ///  The command modifier's name in a text.
    /// </summary>
    public static string CommandModifierName => OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";

    /// <summary>
    ///  Keys that macOS or its conventions take, in the stored form where Control stands for Cmd. A default on one of these
    ///  would never reach the app or would surprise the user. Cmd+W is not here on purpose: closing the repository is close
    ///  enough to closing the window, and Cmd+, already opens the settings as macOS expects.
    /// </summary>
    public static IReadOnlyList<WinFormsKeys> MacOSReservedKeys { get; } =
    [
        WinFormsKeys.Control | WinFormsKeys.Space, // Spotlight
        WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.Space, // Finder search
        WinFormsKeys.Control | WinFormsKeys.Tab, // Switch application
        WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.Tab,
        WinFormsKeys.Control | WinFormsKeys.Oemtilde, // Switch window
        WinFormsKeys.Control | WinFormsKeys.H, // Hide
        WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.H, // Hide others
        WinFormsKeys.Control | WinFormsKeys.M, // Minimize
        WinFormsKeys.Control | WinFormsKeys.Q, // Quit
        WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.Q, // Log out
        WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.D3, // Screenshots
        WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.D4,
        WinFormsKeys.Control | WinFormsKeys.Shift | WinFormsKeys.D5,
        WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.D, // Show the Dock
        WinFormsKeys.Control | WinFormsKeys.Alt | WinFormsKeys.Escape, // Force quit
        WinFormsKeys.F11, // Show the desktop
    ];

    /// <summary>
    ///  The browse window's commands whose hotkey can be changed.
    /// </summary>
    public static IReadOnlyList<BrowseCommand> Configurable => Browse.Configurable;

    /// <summary>
    ///  Loads every window's hotkeys from upstream's setting, and the scripts' hotkeys for the stored scripts.
    /// </summary>
    public static void Load(string? serializedHotkeys)
    {
        Browse.Load(serializedHotkeys);
        Commit.Load(serializedHotkeys);
        Grid.Load(serializedHotkeys);
        Diff.Load(serializedHotkeys);
        LeftPanel.Load(serializedHotkeys);
        Conflicts.Load(serializedHotkeys);
        BrowseDiff.Load(serializedHotkeys);
        Stash.Load(serializedHotkeys);
        Scripts = ScriptTable(AppServices.Scripts.Load());
        Scripts.Load(serializedHotkeys);
    }

    /// <summary>
    ///  The scripts' hotkey table as upstream's <c>LoadScriptHotkeys</c> builds it: every script with a name, enabled or
    ///  not, under its display name.
    /// </summary>
    public static HotkeyTable<int> ScriptTable(IReadOnlyList<ScriptDefinition> scripts)
    {
        Dictionary<int, (int, string)> commands = [];
        Dictionary<int, WinFormsKeys> defaults = [];
        foreach (ScriptDefinition script in scripts.Where(script => !string.IsNullOrEmpty(script.Name)))
        {
            commands[script.HotkeyCommandIdentifier] = (script.HotkeyCommandIdentifier, script.DisplayName);
            defaults[script.HotkeyCommandIdentifier] = WinFormsKeys.None;
        }

        return new HotkeyTable<int>(UpstreamHotkeys.ScriptsName, commands, defaults);
    }

    /// <summary>
    ///  <paramref name="serializedHotkeys"/> with the given browse commands' keys changed.
    /// </summary>
    public static string Save(string? serializedHotkeys, IReadOnlyDictionary<BrowseCommand, KeyGesture?> changes)
        => Browse.Save(serializedHotkeys, changes);

    public static KeyGesture? GestureFor(BrowseCommand command) => Browse.GestureFor(command);

    public static BrowseCommand? Match(KeyEventArgs e) => Browse.Match(e);

    /// <summary>
    ///  A WinForms key value as an Avalonia gesture, or null when the key has no Avalonia equivalent (or is none).
    /// </summary>
    public static KeyGesture? ToGesture(WinFormsKeys keys)
    {
        WinFormsKeys code = keys & WinFormsKeys.KeyCode;
        if (code == WinFormsKeys.None || !Enum.TryParse(code.ToString(), ignoreCase: true, out Key key))
        {
            return null;
        }

        KeyModifiers modifiers = KeyModifiers.None;
        if (keys.HasFlag(WinFormsKeys.Control))
        {
            modifiers |= CommandModifier;
        }

        if (keys.HasFlag(WinFormsKeys.Shift))
        {
            modifiers |= KeyModifiers.Shift;
        }

        if (keys.HasFlag(WinFormsKeys.Alt))
        {
            modifiers |= KeyModifiers.Alt;
        }

        return new KeyGesture(key, modifiers);
    }

    /// <summary>
    ///  Upstream's <c>GitExtensionsControl.IsTextEditKey</c>: whether <paramref name="keys"/> types or edits text by default,
    ///  so that a hotkey on it must not act while a text box has the focus; with <paramref name="multiLine"/> the vertical
    ///  movement keys too.
    /// </summary>
    public static bool IsTextEditKey(WinFormsKeys keys, bool multiLine = false)
    {
        keys &= ~WinFormsKeys.Shift;
        switch (keys)
        {
            case WinFormsKeys key when key is
                (>= WinFormsKeys.A and <= WinFormsKeys.Z)
                or (>= WinFormsKeys.D0 and <= WinFormsKeys.D9)
                or (>= WinFormsKeys.Oem1 and <= WinFormsKeys.Oem102):
            case WinFormsKeys.Space:
            case WinFormsKeys.Insert:
                return true;
        }

        keys &= ~WinFormsKeys.Control;
        switch (keys)
        {
            case WinFormsKeys.A:
            case WinFormsKeys.C:
            case WinFormsKeys.V:
            case WinFormsKeys.X:
            case WinFormsKeys.Y:
            case WinFormsKeys.Z:
            case WinFormsKeys.Back:
            case WinFormsKeys.Delete:
            case WinFormsKeys.Left:
            case WinFormsKeys.Right:
            case WinFormsKeys.Home:
            case WinFormsKeys.End:
                return true;
            case WinFormsKeys.Up:
            case WinFormsKeys.Down:
            case WinFormsKeys.PageUp:
            case WinFormsKeys.PageDown:
                return multiLine;
        }

        return false;
    }

    /// <summary>
    ///  An Avalonia gesture as the WinForms key value upstream stores; the command modifier is stored as Control.
    /// </summary>
    public static WinFormsKeys ToWinFormsKeys(KeyGesture gesture)
    {
        if (!Enum.TryParse(gesture.Key.ToString(), ignoreCase: true, out WinFormsKeys keys))
        {
            return WinFormsKeys.None;
        }

        if (gesture.KeyModifiers.HasFlag(CommandModifier))
        {
            keys |= WinFormsKeys.Control;
        }

        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            keys |= WinFormsKeys.Shift;
        }

        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            keys |= WinFormsKeys.Alt;
        }

        return keys;
    }
}
