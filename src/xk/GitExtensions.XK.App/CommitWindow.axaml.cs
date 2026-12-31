using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using GitExtensions.XK.Core.Diff;
using GitExtensions.XK.Core.Operations;
using GitExtensions.XK.Core.Presentation;
using GitExtensions.XK.Core.Repository;
using GitExtensions.XK.Core.Scripts;
using GitExtensions.XK.Core.Settings;
using GitExtensions.XK.Core.Spelling;
using GitExtensions.XK.Ui;
using GitUI.ScriptsEngine;
using Microsoft.VisualStudio.Threading;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;
using TaskDialogButton = System.Windows.Forms.TaskDialogButton;
using TaskDialogCommandLinkButton = System.Windows.Forms.TaskDialogCommandLinkButton;
using TaskDialogIcon = System.Windows.Forms.TaskDialogIcon;
using TaskDialogPage = System.Windows.Forms.TaskDialogPage;

namespace GitExtensions.XK.App;

/// <summary>
///  Stages files and commits them: the new shell's version of upstream <c>FormCommit</c>, bound to
///  <see cref="CommitViewModel"/>. It works on the main window's repository state and operations, so a change made here
///  refreshes both windows. The lists' trees and filters, the diff, line staging, auto-completion, the spelling check and
///  the message box's editing items stay here.
/// </summary>
public partial class CommitWindow : Window
{
    private readonly string _repositoryPath;
    private readonly RepositoryViewModel _repository;
    private readonly RepositoryOperationsViewModel _actions;
    private readonly IAppPreferences _preferences;
    private readonly Func<Task> _refresh;
    private readonly Func<string, bool>? _runPlugin;

    // The file whose diff is on show, and whether it is the staged or the unstaged diff.
    private FileChange? _diffChange;
    private bool _diffStaged;
    private bool _focusedFirstChanges;

    // True while the message is reformatted, so the change it makes is not formatted again.
    private bool _formatting;

    // Counts the openings of the "Commit message" menu, so a slow read does not fill a menu opened again since.
    private int _messageMenuOpenings;

    /// <summary>
    ///  The design-time constructor (<see cref="DesignTime"/>): the window's XAML only.
    /// </summary>
    [Obsolete(DesignTime.ConstructorOnly)]
#pragma warning disable CS8618 // The fields the window's data fills stay unset: no code of the window runs.
    public CommitWindow() => InitializeComponent();
#pragma warning restore CS8618

    public CommitWindow(string repositoryPath, RepositoryViewModel repository, RepositoryOperationsViewModel actions,
        IRepositoryService repositoryService, IAppPreferences preferences, Func<Task> refresh,
        ICommitMessageStore messages, Func<string, bool>? runPlugin = null,
        Func<Window, string, Task>? showSettings = null)
    {
        // Runs a plugin named by a script's plugin command, as the browse window does.
        _runPlugin = runPlugin;
        _repositoryPath = repositoryPath;
        _repository = repository;
        _actions = actions;
        _preferences = preferences;
        _refresh = refresh;
        ViewModel = new CommitViewModel(new WindowDialogHost(this), repositoryPath, repository, actions,
            repositoryService, preferences, refresh, messages, new CommitViewModelServices
            {
                ConfirmSuppressible = (confirmation, text, caption)
                    => ConfirmWindow.AskAsync(this, preferences, confirmation, text, caption),
                AskValidation = (question, caption)
                    => new ConfirmWindow(question, caption, icon: MessageBoxIcon.Information).ShowDialog<bool>(this),
                AskNothingStaged = AskNothingStagedAsync,
                AskNotOnBranch = AskNotOnBranchAsync,
                CheckoutBranch = editedCommit => CheckoutBranch?.Invoke(this, editedCommit) ?? Task.FromResult(false),
                RunScripts = scriptEvent
                    => new ScriptHost(this, actions, runPlugin: runPlugin).RunEventAsync(scriptEvent,
                        repositoryPath, []),
                Push = forceWithLease => Push?.Invoke(this, repositoryPath, null, forceWithLease)
                                         ?? Task.FromResult(false),
                AskResetChanges = (hasExistingFiles, hasNewFiles)
                    => ResetChangesWindow.ShowResetDialogAsync(this, hasExistingFiles, hasNewFiles),
                CreateBranch = commit
                    => new CreateBranchWindow(repositoryPath, actions, preferences, commit).ShowDialog<bool>(this),
                ShowError = (message, caption) => _ = new ErrorWindow(message) { Title = caption }.ShowDialog(this),
                ReadModule = ReadModuleAsync,
                StageInSuperproject = StageInSuperprojectAsync,

                // The browse window's settings over this one, on the Git config page.
                ShowGitConfigSettings = showSettings is null ? null : () => showSettings(this, GitConfigSettingsPage),
                ShowRemotes = local => new RemotesWindow(repositoryPath, preferences,
                    remote => actions.FetchAsync(repositoryPath, remote, prune: false),
                    preselectLocal: local).ShowDialog(this),

                // Upstream's FormCommit opens the conflicts window without its offer to commit.
                ShowConflicts = () => new ConflictsWindow(repositoryPath, repository, actions, preferences,
                    (_, file) => ShowFileHistory(file, showBlame: false), offerCommit: false).ShowDialog(this),
                EditIgnoredFiles = localExclude => GitIgnoreWindow.ShowAsync(this, repositoryPath, localExclude),
                EditTemplates = () => new CommitTemplateSettingsWindow(preferences).ShowDialog(this),
                OpenUrl = async uri => await Launcher.LaunchUriAsync(uri),
                ReadWorkTreeChanges = (ignored, assumeUnchanged, skipWorktree)
                    => GitRepositoryService.GetWorkTreeChangesAsync(repositoryPath, ignored, assumeUnchanged, skipWorktree),
                ReadGitSetting = key => Task.Run(() => GitModules.Open(repositoryPath).GetEffectiveSetting(key)),
                LoadDictionary = () => SpellingDictionarySetting.LoadAsync(repositoryPath),
                SaveDictionary = dictionary => SpellingDictionarySetting.SaveLocalAsync(repositoryPath, dictionary),
            });
        DataContext = ViewModel;
        InitializeComponent();

        // A flyout's items get their data context only when it opens (MVVM.md, Context menus); the options bind to it.
        foreach (Control item in ((MenuFlyout)OptionsButton.Flyout!).Items.OfType<Control>())
        {
            item.DataContext = ViewModel;
        }

        WindowPlacementTracker.Attach(this, "XK.CommitWindow");

        // Upstream's RestoreSplitters ("CommitDialog"): the file lists beside the diff, unstaged above staged, and the diff
        // above the message.
        SplitterTracker splitters = new(this, AppServices.Splitters, "CommitDialog");
        splitters.Add("splitMain", SplitMainGrid, rows: false, SplitterFixedPanel.Panel1);
        splitters.Add("splitRight", SplitRightGrid, rows: true, SplitterFixedPanel.Panel2);
        splitters.Add("splitLeft", SplitLeftGrid, rows: true, SplitterFixedPanel.None, splitterWidth: 6);
        Opened += (_, _) =>
        {
            _ = ViewModel.LoadAsync();
            FocusFirstLoadedChanges();
        };
        Closing += (_, _) => SavedDraft = ViewModel.KeepsDraft
            ? GitUI.ThreadHelper.JoinableTaskFactory.RunAsync(ViewModel.SaveDraftAsync)
            : null;
        ViewModel.MessageFocusRequested += (_, _) => CommitMessageBox.Focus();
        ViewModel.CaretRequested += (_, caret) =>
        {
            CommitMessageBox.CaretIndex = Math.Min(caret, CommitMessageBox.Text?.Length ?? 0);
            CommitMessageBox.Focus();
        };
        ViewModel.ProgressReported += (_, count) => Dispatcher.UIThread.Post(() =>
            ViewModel.StageProgressValue =
                Math.Min(ViewModel.StageProgressMaximum - 1, ViewModel.StageProgressValue + count));
        ViewModel.PropertyChanged += OnViewModelChanged;
        CommitMessageBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
            {
                FormatMessage();
            }
        };
        AddMessageMenu();
        InitializeAutoCompletion();
        WireBottomPanel();
        WireStatusBar();

        WireFileLists();
        ((PopulatingMenuFlyout)CommitTemplatesFlyout).Populating += (_, _) => ShowCommitTemplates();
        ((PopulatingMenuFlyout)CommitMessageFlyout).PopulateAsync = ShowPreviousMessagesAsync;
        ((PopulatingMenuFlyout)CommitMessageFlyout).ReportError = ex => ShowError(ex.Message);
        UnstagedList.SelectionChanged += (_, _) => OnFileSelected(UnstagedList, StagedList, staged: false);
        StagedList.SelectionChanged += (_, _) => OnFileSelected(StagedList, UnstagedList, staged: true);

        // Upstream's FileViewer_TopScrollReached and FileViewer_BottomScrollReached: in the list of the shown file.
        Diff.TopScrollReached += (_, _) =>
        {
            FileListNodes.SelectNeighbourFile(_diffStaged ? StagedList : UnstagedList, next: false,
                item => item is FileChange);
            Diff.ScrollToBottom();
        };
        Diff.BottomScrollReached += (_, _) =>
        {
            FileListNodes.SelectNeighbourFile(_diffStaged ? StagedList : UnstagedList, next: true,
                item => item is FileChange);
            Diff.ScrollToTop();
        };
        Diff.LinesHotkey += (_, command) =>
        {
            // Upstream's hunk commands act on the hunk at the caret as the line commands on the selected lines.
            bool hunk = DiffLinePatching.IsHunk(command);
            if (ViewModel.IsIdle && Diff.RangeFor(command) is { } range)
            {
                RunLinesCommand(DiffLinePatching.LinesCommand(command), range, hunk);
            }
        };
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);

        // Upstream's _addSelectionToCommitMessageToolStripMenuItem, at the end of the diff's menu with its key; it replaces
        // the message's selection, which the view model is told as it changes.
        Diff.ViewModel.AddedMenuEntries.Add(MenuEntry.Separator());
        Diff.ViewModel.AddedMenuEntries.Add(new MenuEntry(
            GitExtensions.XK.Ui.UpstreamTranslation.ByText(AddSelectionToCommitMessageText),
            ViewModel.AddSelectionToCommitMessageCommand, Diff.ViewModel)
        {
            Gesture = Hotkeys.Commit.GestureFor(CommitCommand.AddSelectionToCommitMessage),
        });
        CommitMessageBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.SelectionStartProperty || e.Property == TextBox.SelectionEndProperty)
            {
                ViewModel.MessageSelection = (CommitMessageBox.SelectionStart, CommitMessageBox.SelectionEnd);
            }
        };
        ViewModel.MessageCaretMoved += (_, caret)
            => CommitMessageBox.CaretIndex = Math.Min(caret, CommitMessageBox.Text?.Length ?? 0);

        _repository.PropertyChanged += OnRepositoryChanged;
        Closed += (_, _) =>
        {
            _repository.PropertyChanged -= OnRepositoryChanged;
            ViewModel.Detach();
        };

        ShowChanges();
        SelectFirstWhenNoneSelected();
        ShowCommitButtons();
    }

    public CommitViewModel ViewModel { get; }

    /// <summary>
    ///  Completes when the lists show the changed files read as the window opened, for tests; null until it opens.
    /// </summary>
    public Task? ChangesLoaded => ViewModel.ChangesLoaded;

    /// <summary>
    ///  The save of the typed message when the window closed, so the next commit window can wait for it before it reads;
    ///  null while there is nothing to wait for.
    /// </summary>
    public JoinableTask? SavedDraft { get; private set; }

    /// <summary>
    ///  Upstream's <c>StartFixupCommitDialog</c>, <c>StartSquashCommitDialog</c> and <c>StartAmendCommitDialog</c>: the
    ///  window makes a <paramref name="kind"/> commit for the commit whose <paramref name="subject"/> and
    ///  <paramref name="fullMessage"/> are given, starting from upstream's message for it instead of the draft.
    /// </summary>
    public void StartSpecialCommit(CommitKind kind, string editedCommit, string subject, string fullMessage)
        => ViewModel.StartSpecialCommit(kind, editedCommit, subject, fullMessage);

    /// <summary>
    ///  The browse window's push at once for "Commit &amp; push" (the owner, the repository, the branch or null for the
    ///  current one, force with lease); true once pushed.
    /// </summary>
    internal Func<Window, string, string?, bool, Task<bool>>? Push { get; init; }

    /// <summary>
    ///  Upstream's <c>StartCheckoutBranch</c> (the owner, and the commit the branches must contain or null); true once a
    ///  branch is checked out.
    /// </summary>
    internal Func<Window, string?, Task<bool>>? CheckoutBranch { get; init; }

    private void Run(Func<Task> action) => UiActions.Run(action, ex => ShowError(ex.Message));

    // As upstream FormCommit's script options: the files selected in the list last used and the line selected in the diff.
    private Task<bool> RunScriptAsync(ScriptDefinition script)
        => new ScriptHost(this, _actions, runPlugin: _runPlugin).RunAsync(script, _repositoryPath, [],
            ScriptFileOptions.For(
                SelectedChanges(_diffStaged ? StagedList : UnstagedList).Select(change => change.Path),
                Diff.CurrentFileLine));

    private void ShowError(string message) => _ = new ErrorWindow(message).ShowDialog(this);

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (HandleAutoCompleteKey(e))
        {
            e.Handled = true;
            return;
        }

        // Upstream's FileViewer handles its hotkeys before FormCommit's.
        if (DiffView.Focused(e) is { } viewer && viewer.RunHotkey(e))
        {
            e.Handled = true;
            return;
        }

        bool command = e.KeyModifiers.HasFlag(Hotkeys.CommandModifier);
        if (e.Key == Key.Enter && command && e.Source == CommitMessageBox && CommitButton.IsEnabled)
        {
            ViewModel.CommitCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (Hotkeys.Commit.Match(e) is { } hotkey)
        {
            e.Handled = RunHotkey(hotkey);
        }
        else if (ScriptHost.MatchHotkey(e) is { } script)
        {
            e.Handled = true;
            Run(() => RunScriptAsync(script));
        }
    }

    // The commands of upstream FormCommit's hotkeys; false when the command cannot run now, so the key goes on.
    private bool RunHotkey(CommitCommand command)
    {
        switch (command)
        {
            case CommitCommand.FocusUnstagedFiles:
                return UnstagedList.Focus();
            case CommitCommand.FocusSelectedDiff:
                return Diff.FocusText();
            case CommitCommand.FocusStagedFiles:
                return StagedList.Focus();
            case CommitCommand.FocusCommitMessage:
                return CommitMessageBox.Focus();
            case CommitCommand.StageAll when StageAllButton.IsEnabled:
                ViewModel.StageAllFilesCommand.Execute(false);
                return true;
            case CommitCommand.OpenWithDifftool when CanOpenDiffTool:
                Run(OpenDiffToolAsync);
                return true;
            case CommitCommand.Refresh:
                ViewModel.RefreshCommand.Execute(null);
                return true;
            case CommitCommand.CreateBranch:
                // Upstream's createBranchToolStripButton.PerformClick.
                ViewModel.CreateBranchCommand.Execute(null);
                return true;
            case CommitCommand.SelectNext:
            case CommitCommand.SelectNextAlternativeHotkey1:
            case CommitCommand.SelectNextAlternativeHotkey2:
                return MoveSelection(1);
            case CommitCommand.SelectPrevious:
            case CommitCommand.SelectPreviousAlternativeHotkey1:
            case CommitCommand.SelectPreviousAlternativeHotkey2:
                return MoveSelection(-1);
            case CommitCommand.ConventionalCommitPrefixMessage:
                return OpenConventionalCommitMenu(insertScope: false);
            case CommitCommand.ConventionalCommitPrefixMessageWithScope:
                return OpenConventionalCommitMenu(insertScope: true);
            case CommitCommand.ToggleSelectionFilter:
                ToggleSelectionFilter();
                return true;
            case CommitCommand.AddSelectionToCommitMessage:
                return Diff.IsKeyboardFocusWithin && ViewModel.TryAddSelectionToCommitMessage(Diff.SelectedText);
            default:
                return false;
        }
    }

    // Upstream FormCommit's _addSelectionToCommitMessage.
    private const string AddSelectionToCommitMessageText = "Add selection to commit message";

    // Upstream's ToggleSelectionFilter: the box takes the focus as it shows, and gives it to the list as it hides.
    private void ToggleSelectionFilter()
    {
        if (ViewModel.SelectionFilter.Toggle())
        {
            Dispatcher.UIThread.Post(() => selectionFilter.Focus());
        }
        else if (selectionFilter.IsKeyboardFocusWithin)
        {
            UnstagedList.Focus();
        }
    }

    // As upstream, next and previous move through the list whose file is shown in the diff.
    private bool MoveSelection(int step)
    {
        ListBox list = _diffStaged ? StagedList : UnstagedList;
        int index = list.SelectedIndex + step;
        if (list.ItemCount == 0 || index < 0 || index >= list.ItemCount)
        {
            return false;
        }

        list.SelectedIndex = index;
        return true;
    }

    // Auto-completion follows the repository's changes; the view model follows the rest.
    private void OnRepositoryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RepositoryViewModel.Changes))
        {
            RefreshAutoCompleteWords();
        }
    }

    // What the view shows itself from the view model: the buttons whose content is an upstream image and text, the lists'
    // trees, the spelling marks and auto-completion.
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(CommitViewModel.CommitIcon) or nameof(CommitViewModel.CommitAndPushContent):
                ShowCommitButtons();
                break;
            case nameof(CommitViewModel.ListedChanges):
                _headId = null;
                ListBox? focused = UnstagedList.IsKeyboardFocusWithin ? UnstagedList
                    : StagedList.IsKeyboardFocusWithin ? StagedList : null;
                ShowChanges();
                SelectNextAfterMove();
                SelectFirstWhenNoneSelected();

                // The rows are new, so the focus on one of them is gone; upstream's list keeps it. An empty list has none to
                // give it to: then it goes where a window just opened has it.
                if (focused is { ItemCount: > 0 })
                {
                    InitialFocus.FocusSelectedRow(this, focused);
                }
                else if (focused is not null)
                {
                    _focusedFirstChanges = false;
                }

                FocusFirstLoadedChanges();
                break;
            case nameof(CommitViewModel.ShowUntracked):
                ShowChanges();
                break;
            case nameof(CommitViewModel.SpellingDictionary) or nameof(CommitViewModel.MarkIllFormedLines):
                CheckSpellingNow();
                break;
            case nameof(CommitViewModel.ProvideAutoCompletion):
                CloseAutoComplete();
                RefreshAutoCompleteWords();
                break;
        }
    }

    // Upstream's LoadUnstagedOutput, the first time (_loadUnstagedOutputFirstTime): with nothing focused yet, the unstaged
    // files get the focus, without any the message, and without staged files either "Amend commit". The window can open
    // before the changes are read, so "Amend commit" hands the focus on to the first files that arrive.
    private void FocusFirstLoadedChanges()
    {
        if (_focusedFirstChanges || !IsVisible)
        {
            return;
        }

        bool hasUnstaged = UnstagedList.ItemCount > 0;
        bool hasStaged = StagedList.ItemCount > 0;
        _focusedFirstChanges = hasUnstaged || hasStaged;
        if (InitialFocus.FocusedIn(this) is { } focused and not Window && focused != AmendCheck)
        {
            _focusedFirstChanges = true;
        }
        else if (hasUnstaged)
        {
            FocusFirstUnstagedFile();
        }
        else if (hasStaged)
        {
            CommitMessageBox.Focus();
        }
        else
        {
            AmendCheck.Focus();
        }
    }

    // The row gets the focus once it is laid out. The window opens with the changes the browse window read last, and git's
    // newer ones can arrive before that and leave the list empty: then the focus is chosen again.
    private void FocusFirstUnstagedFile()
        => Dispatcher.UIThread.Post(() =>
        {
            if (UnstagedList.ItemCount > 0)
            {
                (UnstagedList.ContainerFromIndex(Math.Max(0, UnstagedList.SelectedIndex)) ?? UnstagedList).Focus();
                return;
            }

            _focusedFirstChanges = false;
            FocusFirstLoadedChanges();
        }, DispatcherPriority.Loaded);

    // Upstream shows one diff at a time, so selecting in one list clears the other.
    private void OnFileSelected(ListBox list, ListBox other, bool staged)
    {
        List<FileChange> selected = SelectedChanges(list);
        if (staged)
        {
            ViewModel.SelectedStaged = selected;
        }
        else
        {
            ViewModel.SelectedUnstaged = selected;
        }

        if (list.SelectedItems is not { Count: 1 } || list.SelectedItem is not FileChange change)
        {
            return;
        }

        other.SelectedItems?.Clear();
        _diffChange = change;
        _diffStaged = staged;

        // Upstream FileViewer's menu stages lines of the working directory's diff and unstages lines of the index's.
        Diff.LineAction = staged ? DiffLineAction.Unstage : DiffLineAction.Stage;
        Run(() => ShowDiffAsync(change));
    }

    private Task ShowDiffAsync(FileChange change)
        => Diff.ShowAsync(_repositoryPath, commitHash: null, change.Path, _diffStaged, change.Label,
            FileStatusList.IsNew(FileStatusList.StatusLetter(change.Kind)), change.OldPath);

    // As upstream, lines can be staged from an edited or untracked file and unstaged from an edited or added one.
    private bool CanStageLines => !_diffStaged && _diffChange is { Kind: ChangeKind.Modified or ChangeKind.Untracked };

    private bool CanUnstageLines => _diffStaged && _diffChange is { Kind: ChangeKind.Modified or ChangeKind.Added };

    // Upstream's StageSelectedLines, UnstageSelectedLines and ResetSelectedLines (reset after its question; here for an
    // edited file's lines), on the selected lines or the hunk at the caret.
    private void RunLinesCommand(DiffCommand command, (string Text, int Start, int Length) range, bool hunk)
    {
        if (command == DiffCommand.ResetLines)
        {
            if (_diffChange is { Kind: ChangeKind.Modified } change)
            {
                Run(async () =>
                {
                    if (await DiffLinePatching.ResetAsync(this, _actions, _repositoryPath, range, _diffStaged, hunk))
                    {
                        await ShowDiffAsync(change);
                    }
                });
            }

            return;
        }

        bool unstage = command == DiffCommand.UnstageLines;
        if (unstage ? CanUnstageLines : CanStageLines)
        {
            Run(() => StageLinesAsync(unstage, range));
        }
    }

    private bool CanOpenDiffTool
        => ViewModel.IsIdle && _diffChange is { Kind: not (ChangeKind.Untracked or ChangeKind.Conflict) };

    private static List<FileChange> SelectedChanges(ListBox list) =>
        list.SelectedItems?.OfType<FileChange>().ToList() ?? [];

    private async Task OpenDiffToolAsync() => await OpenDiffToolAsync(tool: null);

    private async Task OpenDiffToolAsync(string? tool)
    {
        if (_diffChange is { } change)
        {
            await _actions.RunDiffToolAsync(_repositoryPath, change.Path, commit: null, _diffStaged, tool);
        }
    }

    private async Task StageLinesAsync(bool unstage, (string Text, int Start, int Length) range)
    {
        if (_diffChange is not { } change)
        {
            return;
        }

        if (await _actions.StageLinesAsync(_repositoryPath, range.Text, range.Start, range.Length, unstage,
                isNewFile: change.Kind == ChangeKind.Added))
        {
            // The same file's diff, read again, now without the lines that moved.
            await ShowDiffAsync(change);
        }
    }

    private void StageSelected(bool staged)
        => (staged ? ViewModel.UnstageCommand : ViewModel.StageCommand).Execute(null);

    private MenuFlyout CommitTemplatesFlyout => (MenuFlyout)CommitTemplatesButton.Flyout!;

    private MenuFlyout CommitMessageFlyout => (MenuFlyout)CommitMessageMenuButton.Flyout!;

    // Upstream's CommitMessageToolStripMenuItemDropDownOpening, read each time the menu opens: the view model's fixed items
    // show at once, and its earlier messages are put before them when git has listed them.
    private async Task ShowPreviousMessagesAsync()
    {
        int opening = ++_messageMenuOpenings;
        MenuEntries.Fill(CommitMessageFlyout.Items, ViewModel.MessageMenuEntries(), this);
        IReadOnlyList<MenuEntry> messages = await ViewModel.PreviousMessageEntriesAsync();
        if (opening != _messageMenuOpenings)
        {
            return;
        }

        int index = 0;
        foreach (MenuEntry message in messages)
        {
            CommitMessageFlyout.Items.Insert(index++, MenuEntries.Item(message, this));
        }
    }

    // Upstream's commitTemplatesToolStripMenuItem_DropDownOpening: the view model's items, read each time it opens; the
    // "feat" type shows its hotkey.
    private void ShowCommitTemplates()
        => MenuEntries.Fill(CommitTemplatesFlyout.Items, ViewModel.TemplateMenuEntries(), this, (item, entry) =>
        {
            if (entry.CommandParameter is ConventionalCommits.Feat)
            {
                UpstreamGestureText.SetAlso(item, UpstreamGestureText.Format(
                    Hotkeys.Commit.GestureFor(CommitCommand.ConventionalCommitPrefixMessageWithScope)));
                item.InputGesture = Hotkeys.Commit.GestureFor(CommitCommand.ConventionalCommitPrefixMessage);
            }
        });

    // Upstream's OpenConventionalCommitMenu (Ctrl+T, and Ctrl+Shift+T with a scope): the menu opens at its "feat" item.
    private bool OpenConventionalCommitMenu(bool insertScope)
    {
        ViewModel.InsertScopeParentheses = insertScope;
        CommitTemplatesFlyout.ShowAt(CommitTemplatesButton);
        if (CommitTemplatesFlyout.Items.OfType<MenuItem>()
                .FirstOrDefault(item => item.Name == CommitViewModel.ConventionalCommitsName) is not { } conventional)
        {
            return true;
        }

        conventional.Open();
        conventional.Items.OfType<MenuItem>()
            .FirstOrDefault(item => item.Header is TextBlock { Text: ConventionalCommits.Feat })?.Focus();
        return true;
    }

    private void SetMessage(string message, int caret)
    {
        CommitMessageBox.Text = message;
        CommitMessageBox.CaretIndex = Math.Min(caret, message.Length);
        CommitMessageBox.Focus();
    }

    // Upstream FormCommit_FormatAllText: the commit message settings shape the message while it is typed, at the caret.
    private void FormatMessage()
    {
        CommitValidationOptions options = _preferences.CommitValidation;
        if (_formatting || !(options.SecondLineMustBeEmpty || (options.AutoWrap && options.MaxLineLength > 0)))
        {
            return;
        }

        string text = CommitMessageBox.Text ?? "";
        (string formatted, int caret) = CommitMessageValidation.Format(text, CommitMessageBox.CaretIndex, options);
        if (formatted == text)
        {
            return;
        }

        _formatting = true;
        CommitMessageBox.Text = formatted;
        CommitMessageBox.CaretIndex = caret;
        _formatting = false;
    }

    // Upstream's ConfirmAndStageAllUnstaged task dialog.
    private async Task<NothingStagedChoice> AskNothingStagedAsync(bool filtered, bool canStage)
    {
        TaskDialogCommandLinkButton stageAll = new(UpstreamTranslation.ByText(
            filtered ? CommitViewModel.StageFilteredAndCommitText : CommitViewModel.StageAllAndCommitText), enabled: canStage);
        TaskDialogCommandLinkButton emptyCommit = new(UpstreamTranslation.ByText(CommitViewModel.MakeEmptyCommitText));
        TaskDialogPage page = new()
        {
            AllowCancel = true,
            Caption = UpstreamTranslation.ByText(CommitViewModel.NothingStagedCaption),
            Icon = TaskDialogIcon.Error,
            Heading = UpstreamTranslation.ByText(CommitViewModel.NothingStagedHeading),
            Buttons = { TaskDialogButton.Cancel, stageAll, emptyCommit },
            SizeToContent = true,
        };
        MessageBoxWindow box = new(page);
        await box.ShowDialog(this);
        return box.ChosenButton == stageAll ? NothingStagedChoice.StageAllAndCommit
            : box.ChosenButton == emptyCommit ? NothingStagedChoice.MakeEmptyCommit
            : NothingStagedChoice.Cancel;
    }

    // Upstream's question before a commit that no branch has: check out or create a branch first, go on, or cancel.
    private async Task<NotOnBranchChoice> AskNotOnBranchAsync()
    {
        TaskDialogCommandLinkButton checkout = new(UpstreamTranslation.ByText(PullDialog.CheckoutBranchText));
        TaskDialogCommandLinkButton create = new(UpstreamTranslation.ByText(CommitViewModel.CreateBranchText));
        TaskDialogCommandLinkButton goOn = new(UpstreamTranslation.ByText(PullDialog.ContinueText));
        MessageBoxWindow box = new(new TaskDialogPage
        {
            Text = UpstreamTranslation.ByText(Confirmations.NotOnBranchQuestion),
            Heading = UpstreamTranslation.ByText(PullDialog.NotOnBranchHeading),
            Caption = UpstreamTranslation.ByText(PullDialog.NotOnBranchCaption),
            Icon = TaskDialogIcon.Error,
            Buttons = { TaskDialogButton.Cancel, checkout, create, goOn },
            AllowCancel = true,
            SizeToContent = true,
        });
        await box.ShowDialog(this);
        return box.ChosenButton == checkout ? NotOnBranchChoice.CheckoutBranch
            : box.ChosenButton == create ? NotOnBranchChoice.CreateBranch
            : box.ChosenButton == goOn ? NotOnBranchChoice.Continue
            : NotOnBranchChoice.Cancel;
    }

    // Upstream's message box menu, made each time it opens (see FillMessageMenu), before the flyout starts to open: items
    // set in Opening are not shown (PopulatingMenuFlyout), which left a thin empty strip under the pointer.
    private void AddMessageMenu()
    {
        PopulatingMenuFlyout menu = new();
        menu.Populating += (_, _) => FillMessageMenu(menu);
        CommitMessageBox.ContextFlyout = menu;
        InitializeSpelling();
    }
}
