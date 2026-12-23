using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Ui;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Shows the diff of one file, or of a whole commit, inside another window: the main window's Diff tab, the commit window
///  and the diff window all use it.
/// </summary>
public partial class DiffView : UserControl
{
    // Upstream's MonospaceSample: long enough that rounding the measured run's width is negligible per character.
    private const int CharWidthSampleLength = 100;

    // Upstream's line argument of ViewChangesAsync: the line to go to when the next lines are shown.
    private int? _lineToGoTo;

    /// <summary>
    ///  The viewer's state and commands; the view draws its lines. A view model that owns the viewer's (a window's) binds
    ///  it here; without one the viewer makes its own.
    /// </summary>
    public static readonly StyledProperty<DiffViewModel?> ViewModelProperty =
        AvaloniaProperty.Register<DiffView, DiffViewModel?>(nameof(ViewModel));

    private readonly List<Control> _addedMenuItems = [];
    private DiffViewModel _viewModel;

    public DiffView()
    {
        InitializeComponent();
        _viewModel = NewViewModel();
        Attach(_viewModel);
        WireMenu();
        WireContinuousScroll();
        WireFind();
        WireFileContent();
        DiffList.SizeChanged += (_, _) =>
        {
            ViewModel.ViewerWidth = DiffList.Bounds.Width;
            ViewModel.ViewerCharWidth = CharWidth();
            ShowVerticalRuler();
        };
        DiffList.ScrollChanged += (_, _) => ShowVerticalRuler();
        DiffList.TextReplaced += (_, _) => GoToFirstChange();
        DiffList.PropertyChanged += (_, e) =>
        {
            if (e.Property == FontSizeProperty || e.Property == FontFamilyProperty)
            {
                ViewModel.ViewerCharWidth = CharWidth();
                ShowVerticalRuler();
            }
        };
        ActualThemeVariantChanged += (_, _) => ShowLines();

        // A switch between two themes of the same variant (e.g. dark and dark+) changes only the colors.
        AttachedToVisualTree += (_, _) => ThemeApplier.Changed += OnThemeChanged;
        DetachedFromVisualTree += (_, _) => ThemeApplier.Changed -= OnThemeChanged;
        DiffList.SelectionChanged += (_, _) =>
        {
            SyncSelection();
            LineSelectionChanged?.Invoke(this, EventArgs.Empty);
        };
        DiffList.AddHandler(KeyDownEvent, OnDiffKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    /// <inheritdoc cref="ViewModelProperty"/>
    public DiffViewModel ViewModel
    {
        get => _viewModel;
        set => SetValue(ViewModelProperty, value);
    }

    /// <summary>
    ///  A viewer's view model with the app's preferences, git and translations, for a view model that owns a viewer.
    /// </summary>
    public static DiffViewModel NewViewModel()
        => new(new GitDiffService(), AppServices.Preferences, new DiffViewModelServices
        {
            Translate = UpstreamTranslation.ByText,
        });

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ViewModelProperty || change.NewValue is not DiffViewModel viewModel
                                                 || viewModel == _viewModel)
        {
            return;
        }

        Detach(_viewModel);
        _viewModel = viewModel;
        Attach(viewModel);
        ShowLines();
        ShowPicture();
    }

    /// <summary>
    ///  Raised when the selected lines change, e.g. so a window can enable staging of the selection.
    /// </summary>
    public event EventHandler? LineSelectionChanged;

    /// <summary>
    ///  Raised for upstream FileViewer's stage and unstage lines hotkeys and menu items; the window that can stage handles
    ///  them.
    /// </summary>
    public event EventHandler<DiffCommand>? LinesHotkey;

    /// <summary>
    ///  The lines on show, as the list displays them.
    /// </summary>
    public IReadOnlyList<DiffLineItem> Lines { get; private set; } = [];

    /// <summary>
    ///  Upstream's <c>ShowLineNumbers = false</c>, which its compare window sets: a file's text has no line numbers, a diff
    ///  keeps its own.
    /// </summary>
    public bool HidesTextLineNumbers { get; set; }

    /// <summary>
    ///  True while a diff is being read.
    /// </summary>
    public bool IsLoading => ViewModel.IsLoading;

    /// <summary>
    ///  The whitespace, context and entire file choices in effect.
    /// </summary>
    public DiffOptions Options => ViewModel.Options;

    /// <summary>
    ///  The line action the menu offers; it raises <see cref="LinesHotkey"/> as the hotkey does.
    /// </summary>
    public DiffLineAction LineAction
    {
        get => ViewModel.LineAction;
        set => ViewModel.LineAction = value;
    }

    /// <summary>
    ///  Shows the diff of <paramref name="filePath"/> in <paramref name="commitHash"/>, or of the working tree (staged or
    ///  unstaged) when no commit is given. A null file shows the whole commit.
    /// </summary>
    /// <param name="isNew">The change adds the file: its content shows instead, as upstream's <c>ViewChangesAsync</c>.</param>
    /// <param name="oldPath">The name a renamed file had; null for no rename.</param>
    public Task ShowAsync(string repositoryPath, string? commitHash, string? filePath, bool staged, string title,
        bool isNew = false, string? oldPath = null)
        => ViewModel.ShowAsync(repositoryPath, commitHash, filePath, staged, title, isNew, oldPath);

    /// <summary>
    ///  Shows the diff <paramref name="read"/> returns for the view's options (upstream's <c>FormDiff</c>, a file between
    ///  two revisions); it is read again when the options change.
    /// </summary>
    /// <param name="revision">The revision the diff goes to, whose image or new file is shown instead, as upstream's
    ///  <c>ViewChangesAsync</c>.</param>
    /// <param name="isNew">The change adds the file to <paramref name="revision"/>.</param>
    public Task ShowDiffAsync(string repositoryPath, string? filePath, string title,
        Func<DiffOptions, Task<IReadOnlyList<DiffLine>>> read, FileRevision? revision = null, bool isNew = false)
        => ViewModel.ShowDiffAsync(repositoryPath, filePath, title, read, revision, isNew);

    /// <summary>
    ///  Shows a file's content with line numbers instead of a diff, as upstream's file viewer does for the File tree tab. A
    ///  null <paramref name="content"/> is a binary file, which is not shown.
    /// </summary>
    public void ShowText(string title, string? content) => ViewModel.ShowText(title, content);

    /// <summary>
    ///  Shows lines read elsewhere, in their colors, such as a range diff's.
    /// </summary>
    public void ShowDiffLines(string title, IReadOnlyList<DiffLine> lines) => ViewModel.ShowDiffLines(title, lines);

    /// <summary>
    ///  Shows a patch that is not in the repository (a pull request's file), as upstream's <c>ViewFixedPatch</c>.
    /// </summary>
    public void ShowPatch(string title, string patch) => ViewModel.ShowPatch(title, patch);

    /// <summary>
    ///  The file's line number at the selected line (upstream FileViewer's <c>CurrentFileLine</c>): the new number, or the old
    ///  one for a removed line; null when no numbered line is selected.
    /// </summary>
    public int? CurrentFileLine
    {
        get
        {
            SyncSelection();
            return ViewModel.CurrentFileLine;
        }
    }

    /// <summary>
    ///  The whole diff as git printed it, as upstream's <c>CherryPickAllChanges</c> applies it; null while no diff is shown.
    /// </summary>
    public (string Text, int Start, int Length)? WholeRange() => ViewModel.WholeRange();

    /// <summary>
    ///  The diff as git printed it and the character range of the selected lines in it, as upstream's <c>PatchManager</c>
    ///  takes them; null when no line is selected or a file's content is shown instead of a diff.
    /// </summary>
    public (string Text, int Start, int Length)? SelectedRange()
    {
        SyncSelection();
        return ViewModel.SelectedRange();
    }

    /// <summary>
    ///  The diff as git printed it and the range of the hunk at the caret (upstream's <c>GetPatchRange</c> for a hunk); null
    ///  when the caret is not in a hunk.
    /// </summary>
    public (string Text, int Start, int Length)? HunkRange()
    {
        SyncSelection();
        return ViewModel.HunkRange();
    }

    /// <summary>
    ///  The range a line command acts on: the hunk at the caret for upstream's hunk commands, else the selected lines.
    /// </summary>
    public (string Text, int Start, int Length)? RangeFor(DiffCommand command)
        => DiffLinePatching.IsHunk(command) ? HunkRange() : SelectedRange();

    /// <summary>
    ///  Shows a file's git-grep matches as upstream's viewer does (<c>ViewGrepAsync</c>, <c>GrepHighlightService</c>): each
    ///  line with its number in the file, the matches in git's match color, the function lines and the separators as
    ///  headers; git's error instead when it failed. <paramref name="read"/> reads them again when the context changes.
    /// </summary>
    public Task ShowGrepAsync(string title,
        Func<DiffOptions, Task<(IReadOnlyList<GrepLine> Lines, string? Error)>> read)
        => ViewModel.ShowGrepAsync(title, read);

    public void Clear() => ViewModel.Clear();

    // What the view does for its view model: decoding pictures, the clipboard, drawing and selecting the lines, and the line
    // actions it raises as hotkeys.
    private void Attach(DiffViewModel viewModel)
    {
        viewModel.DecodeImage = bytes => DecodeImage(bytes);
        viewModel.SetClipboard = text => TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard
            ? clipboard.SetTextAsync(text)
            : Task.CompletedTask;
        viewModel.ViewerWidth = DiffList.Bounds.Width;
        viewModel.ViewerCharWidth = CharWidth();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.SelectLineRequested += OnSelectLineRequested;
        viewModel.LinesRequested += OnLinesRequested;
        LayoutRoot.DataContext = viewModel;

        // A context menu gets its data context only when it opens (MVVM.md).
        DiffContextMenu.DataContext = viewModel;
        DiffContextMenu.Opening += (_, _) => ShowHotkeys();
        viewModel.AddedMenuEntries.CollectionChanged += OnAddedMenuEntriesChanged;
        ShowAddedMenuEntries(viewModel);
    }

    private void Detach(DiffViewModel viewModel)
    {
        viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        viewModel.SelectLineRequested -= OnSelectLineRequested;
        viewModel.LinesRequested -= OnLinesRequested;
        viewModel.AddedMenuEntries.CollectionChanged -= OnAddedMenuEntriesChanged;
    }

    private void OnAddedMenuEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => ShowAddedMenuEntries(ViewModel);

    // Upstream's ReloadHotkeys: the viewer's keys beside the items.
    private void ShowHotkeys()
    {
        Show(StageLinesMenuItem, DiffCommand.StageLines);
        Show(UnstageLinesMenuItem, DiffCommand.UnstageLines);
        Show(ResetLinesMenuItem, DiffCommand.ResetLines);
        Show(StageHunkMenuItem, DiffCommand.StageHunk);
        Show(UnstageHunkMenuItem, DiffCommand.UnstageHunk);
        Show(ResetHunkMenuItem, DiffCommand.ResetHunk);
        Show(IgnoreAllWhitespaceMenuItem, DiffCommand.IgnoreAllWhitespace);
        Show(IncreaseContextMenuItem, DiffCommand.IncreaseContext);
        Show(DecreaseContextMenuItem, DiffCommand.DecreaseContext);
        Show(EntireFileMenuItem, DiffCommand.ShowEntireFile);
        Show(SyntaxHighlightingMenuItem, DiffCommand.ShowSyntaxHighlighting);
        Show(ShowGitWordColoringMenuItem, DiffCommand.ShowGitWordColoring);
        Show(ShowDifftasticMenuItem, DiffCommand.ShowDifftastic);
        Show(TreatAllFilesAsTextMenuItem, DiffCommand.TreatFileAsText);
        Show(FindMenuItem, DiffCommand.Find);
        Show(GoToLineMenuItem, DiffCommand.GoToLine);

        // Upstream's designer gives Copy a fixed key.
        CopyMenuItem.InputGesture = new KeyGesture(Key.C, Hotkeys.CommandModifier);
        return;

        static void Show(MenuItem item, DiffCommand command) => item.InputGesture = Hotkeys.Diff.GestureFor(command);
    }

    // Upstream's AddContextMenuEntry: the window's items at the end of the menu, as the view model lists them.
    private void ShowAddedMenuEntries(DiffViewModel viewModel)
    {
        foreach (Control item in _addedMenuItems)
        {
            DiffContextMenu.Items.Remove(item);
        }

        _addedMenuItems.Clear();
        foreach (MenuEntry entry in viewModel.AddedMenuEntries)
        {
            Control item = MenuEntries.Item(entry, this);
            _addedMenuItems.Add(item);
            DiffContextMenu.Items.Add(item);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        => OnViewModelChanged(e.PropertyName);

    private void OnSelectLineRequested(object? sender, int index) => SelectLine(index);

    private void OnLinesRequested(object? sender, DiffLinesCommand command)
        => LinesHotkey?.Invoke(this, command switch
        {
            DiffLinesCommand.Stage => DiffCommand.StageLines,
            DiffLinesCommand.Unstage => DiffCommand.UnstageLines,
            DiffLinesCommand.StageHunk => DiffCommand.StageHunk,
            DiffLinesCommand.UnstageHunk => DiffCommand.UnstageHunk,
            DiffLinesCommand.ResetHunk => DiffCommand.ResetHunk,
            _ => DiffCommand.ResetLines,
        });

    /// <summary>
    ///  Upstream's <c>GetSelectedText</c>: the text selected in the viewer.
    /// </summary>
    public string SelectedText => DiffList.SelectedText;

    /// <summary>
    ///  Gives the viewer's text the focus (upstream's FocusSelectedDiff and FocusDiff).
    /// </summary>
    public bool FocusText() => DiffList.Editor.TextArea.Focus();

    // The list's selection, which the view model's menu, copy and line range read.
    private void SyncSelection()
        => ViewModel.SetSelection(DiffList.SelectedIndex, DiffList.SelectedIndexes, DiffList.SelectedText);

    private void SelectLine(int index)
    {
        DiffList.SelectedIndex = index;
        DiffList.ScrollIntoView(index);
    }

    private void OnViewModelChanged(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(DiffViewModel.Content):
                ShowLines();
                break;

            // A search waiting for the next file's lines goes on after its error too.
            case nameof(DiffViewModel.ErrorMessage) when ViewModel.ErrorMessage is not null:
                _linesShown?.TrySetResult();
                break;
            case nameof(DiffViewModel.Picture):
                ShowPicture();
                break;
        }
    }

    // Brushes follow the theme, so a theme switch rebuilds the items. As upstream's FileViewer, a diff is highlighted only
    // while "Show syntax highlighting" is on, a file's text always.
    private void ShowLines()
    {
        DiffContent content = ViewModel.Content;
        if (content.Grep is { } grep)
        {
            Lines = [.. grep.Select(GrepItem)];
            ResetFind();
            DiffList.ItemsSource = Lines;
            ShowVerticalRuler();
            return;
        }

        SyntaxHighlighter? highlighter = (ViewModel.Options.ShowSyntaxHighlighting || !content.IsDiff)
                                         && content.SyntaxPath is { } path
            && SyntaxDefinitions.ForFile(path) is { } syntax
                ? new SyntaxHighlighter(syntax)
                : null;
        Lines =
        [
            .. content.Lines.Select(line => WithAnchors(line, WithDimmedRuns(line, WithMarkColors(line, line.ColorRuns is null
                ? new DiffLineItem(DisplayText(line),
                    ThemeBrushes.LineForeground, ThemeBrushes.BackgroundFor(line.Kind),
                    line.OldNumber?.ToString(CultureInfo.InvariantCulture) ?? "",
                    line.NewNumber?.ToString(CultureInfo.InvariantCulture) ?? "")
                {
                    Runs = Highlight(highlighter, line),
                    Kind = line.Kind,
                }
                : ColoredItem(highlighter, line)))))
        ];
        ResetFind();
        DiffList.ShowsNumbers = content.IsDiff || !HidesTextLineNumbers;
        DiffList.ItemsSource = Lines;
        ShowVerticalRuler();
        ApplyPendingScroll();
        if (_lineToGoTo is { } lineToGoTo && Lines.Count > 0)
        {
            _lineToGoTo = null;
            GoToLine(lineToGoTo);
        }
    }

    // Upstream's AddInlineDifferenceMarkers: what the line shares with the one it replaces goes dimmed over its other colors.
    // Upstream's anchors where the paired line has text this one does not, at their display columns.
    private DiffLineItem WithAnchors(DiffLine line, DiffLineItem item)
        => line.Anchors is { Count: > 0 } anchors
            ? item with
            {
                Anchors =
                [
                    .. anchors.Select(anchor => (DisplayOffset(line, anchor.Column),
                        (IBrush)new SolidColorBrush(Color.FromArgb(anchor.Color.A, anchor.Color.R, anchor.Color.G,
                            anchor.Color.B))))
                ],
            }
            : item;

    // Upstream's editor draws the nonprinting marks in their own grays. A color laid over the text (an added or removed
    // line's, or git's) also takes its spaces and tabs, never the line's end.
    private DiffLineItem WithMarkColors(DiffLine line, DiffLineItem item)
    {
        if (!ViewModel.Options.ShowNonPrintingChars || line.Kind is DiffLineKind.Header or DiffLineKind.Hunk
            || item.Text.Length == 0)
        {
            return item;
        }

        IReadOnlyList<DiffTextRun> runs = item.Runs is { } own && string.Concat(own.Select(run => run.Text)) == item.Text
            ? own
            : [new DiffTextRun(item.Text, null, false, false)];
        IBrush?[] markAt = new IBrush?[item.Text.Length];
        int endOfLine = item.Text.Length - EndOfLineMark(line).Length;
        Array.Fill(markAt, ThemeBrushes.Current.EndOfLineMark, endOfLine, item.Text.Length - endOfLine);
        bool isGitColored = line.ColorRuns is { Count: > 0 };
        List<DiffTextRun> endOnly = Split();
        if (line.ColorRuns is null && line.Kind is (DiffLineKind.Added or DiffLineKind.Removed))
        {
            return item with { Runs = endOnly };
        }

        int prefix = ViewModel.Content.IsDiff && line.Text.Length > 0 ? 1 : 0;
        int tabs = 0;
        for (int i = prefix; i < line.Text.Length; i++)
        {
            if (line.Text[i] is ' ' or '\t')
            {
                markAt[i + tabs] = ThemeBrushes.Current.SpaceMark;
            }

            // A tab's mark is put before it.
            if (line.Text[i] == '\t')
            {
                tabs++;
            }
        }

        // Too many parts would cost the line all its colors, so such a line keeps its syntax colors instead.
        List<DiffTextRun> all = Split();
        return item with { Runs = all.Count <= DiffTextView.MaxColoredPartsPerLine ? all : endOnly };

        List<DiffTextRun> Split()
        {
            List<DiffTextRun> result = [];
            int position = 0;
            foreach (DiffTextRun run in runs)
            {
                int partStart = 0;
                for (int i = 1; i <= run.Text.Length; i++)
                {
                    if (i == run.Text.Length || markAt[position + i] != markAt[position + partStart])
                    {
                        IBrush? mark = isGitColored && run.Foreground is not null ? null : markAt[position + partStart];
                        result.Add(run with { Text = run.Text[partStart..i], Foreground = mark ?? run.Foreground });
                        partStart = i;
                    }
                }

                position += run.Text.Length;
            }

            return result;
        }
    }

    private DiffLineItem WithDimmedRuns(DiffLine line, DiffLineItem item)
    {
        if (line.DimRuns is not { Count: > 0 } dims)
        {
            return item;
        }

        DiffColorRun?[] dimAt = new DiffColorRun?[item.Text.Length];
        foreach (DiffColorRun dim in dims)
        {
            int start = DisplayOffset(line, dim.Start);
            int end = Math.Min(DisplayOffset(line, dim.Start + dim.Length), dimAt.Length);
            for (int i = start; i < end; i++)
            {
                dimAt[i] = dim;
            }
        }

        IReadOnlyList<DiffTextRun> runs = item.Runs is { } own && string.Concat(own.Select(run => run.Text)) == item.Text
            ? own
            : [new DiffTextRun(item.Text, null, false, false)];
        List<DiffTextRun> result = [];
        int position = 0;
        foreach (DiffTextRun run in runs)
        {
            int partStart = 0;
            for (int i = 1; i <= run.Text.Length; i++)
            {
                if (i == run.Text.Length || dimAt[position + i] != dimAt[position + partStart])
                {
                    DiffColorRun? dim = dimAt[position + partStart];
                    result.Add(dim is null
                        ? run with { Text = run.Text[partStart..i] }
                        : run with
                        {
                            Text = run.Text[partStart..i],
                            Foreground = dim.Foreground is { } fore ? ThemeBrushes.OfColor(fore) : run.Foreground,
                            Background = dim.Background is { } back ? ThemeBrushes.OfColor(back) : run.Background,
                        });
                    partStart = i;
                }
            }

            position += run.Text.Length;
        }

        return item with { Runs = result };
    }

    // Where a position of a line's text is on show: the non-printing marks put a mark before each tab.
    private int DisplayOffset(DiffLine line, int offset)
    {
        if (!ViewModel.Options.ShowNonPrintingChars)
        {
            return offset;
        }

        int prefix = ViewModel.Content.IsDiff && line.Text.Length > 0 ? 1 : 0;
        int tabs = 0;
        for (int i = prefix; i < offset && i < line.Text.Length; i++)
        {
            if (line.Text[i] == '\t')
            {
                tabs++;
            }
        }

        return offset + tabs;
    }

    // Upstream's git coloring: the colors are git's, not the line's kind's. The file's syntax colors show where git colored
    // nothing, such as on a context line, which is where upstream's show through too: a change's foreground overrides them.
    private DiffLineItem ColoredItem(SyntaxHighlighter? highlighter, DiffLine line)
    {
        IReadOnlyList<DiffTextRun>? syntax = Highlight(highlighter, line);
        return new DiffLineItem(DisplayText(line), ThemeBrushes.LineForeground, Background: null,
            line.OldNumber?.ToString(CultureInfo.InvariantCulture) ?? "",
            line.NewNumber?.ToString(CultureInfo.InvariantCulture) ?? "")
        {
            Runs = line.ColorRuns is { Count: > 0 } colors ? GitColorRuns(line, colors) : syntax,
            Kind = line.Kind,
        };
    }

    private List<DiffTextRun> GitColorRuns(DiffLine line, IReadOnlyList<DiffColorRun> colors)
    {
        bool marks = ViewModel.Options.ShowNonPrintingChars;
        List<DiffTextRun> runs = [];
        int position = 0;
        foreach (DiffColorRun color in colors)
        {
            if (color.Start > position)
            {
                runs.Add(Run(line.Text[position..color.Start], null, null));
            }

            runs.Add(Run(line.Text.Substring(color.Start, color.Length), color.Foreground, color.Background));
            position = color.Start + color.Length;
        }

        if (position < line.Text.Length)
        {
            runs.Add(Run(line.Text[position..], null, null));
        }

        if (marks)
        {
            runs.Add(new DiffTextRun(EndOfLineMark(line), null, false, false));
        }

        return runs;

        DiffTextRun Run(string text, System.Drawing.Color? foreground, System.Drawing.Color? background)
            => new(marks ? NonPrintingCharacters.Mark(text) : text,
                foreground is { } fore ? ThemeBrushes.OfColor(fore) : null, false, false)
            {
                Background = background is { } back ? ThemeBrushes.OfColor(back) : null,
            };
    }

    // Upstream's GetDiffLineInfo for grep: a function line and a separator as headers, the matches marked.
    private static DiffLineItem GrepItem(GrepLine line)
    {
        string number = line.Number?.ToString(CultureInfo.InvariantCulture) ?? "";
        return line.Kind switch
        {
            GrepLineKind.Function => new DiffLineItem(line.Text, ThemeBrushes.LineForeground,
                ThemeBrushes.BackgroundFor(DiffLineKind.Hunk), NewNumber: number),
            GrepLineKind.Separator => new DiffLineItem(line.Text, ThemeBrushes.LineForeground),
            _ => new DiffLineItem(line.Text, ThemeBrushes.LineForeground, NewNumber: number)
            {
                Runs = MatchRuns(line)
            },
        };
    }

    // The line in parts, git's matches bold in the theme's match color (upstream's red of git's "color.grep.match").
    private static IReadOnlyList<DiffTextRun>? MatchRuns(GrepLine line)
    {
        if (line.Matches.Count == 0)
        {
            return null;
        }

        List<DiffTextRun> runs = [];
        int position = 0;
        foreach ((int start, int length) in line.Matches)
        {
            if (start > position)
            {
                runs.Add(new DiffTextRun(line.Text[position..start], null, false, false));
            }

            runs.Add(new DiffTextRun(line.Text.Substring(start, length), ThemeBrushes.Current.Removed, true, false));
            position = start + length;
        }

        if (position < line.Text.Length)
        {
            runs.Add(new DiffTextRun(line.Text[position..], null, false, false));
        }

        return runs;
    }

    // Upstream's nonprinting characters mark a line's spaces, tabs and end, not a diff line's +, - or space.
    private string DisplayText(DiffLine line)
    {
        if (!ViewModel.Options.ShowNonPrintingChars || line.Kind is DiffLineKind.Header or DiffLineKind.Hunk)
        {
            return line.Text;
        }

        int prefix = ViewModel.Content.IsDiff && line.Text.Length > 0 ? 1 : 0;
        return line.Text[..prefix] + NonPrintingCharacters.Mark(line.Text[prefix..]) + EndOfLineMark(line);
    }

    private static string EndOfLineMark(DiffLine line)
        => NonPrintingCharacters.EndOfLineMark(line.Ending, AppServices.Preferences.ShowEolMarkerAsGlyph);

    // Upstream's ruler at the column the setting gives, counted from the line's start as upstream's editor counts it.
    // Upstream's DifftasticWidth.MeasureCharWidth: a long run of one digit, divided, so a monospace font's advance is exact.
    private double CharWidth()
        => new FormattedText(new string('0', CharWidthSampleLength), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(DiffList.FontFamily, DiffList.FontStyle, DiffList.FontWeight), DiffList.FontSize, null)
            .WidthIncludingTrailingWhitespace / CharWidthSampleLength;

    private void ShowVerticalRuler()
    {
        int column = AppServices.Preferences.DiffVerticalRulerPosition;
        VerticalRuler.IsVisible = column > 0 && Lines.Count > 0;
        if (!VerticalRuler.IsVisible)
        {
            return;
        }

        FormattedText digit = new("0", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(DiffList.FontFamily, DiffList.FontStyle, DiffList.FontWeight), DiffList.FontSize, null);
        double x = DiffList.NumbersWidth + (column * digit.WidthIncludingTrailingWhitespace)
                   - DiffList.HorizontalOffset;
        VerticalRuler.StartPoint = new Point(x, 0);
        VerticalRuler.EndPoint = new Point(x, DiffList.Bounds.Height);
    }

    private void OnThemeChanged(object? sender, EventArgs e) => ShowLines();

    // Upstream's GoToFirstChange, for each new text: the caret goes to the first change, which scrolls into view with the
    // lines around it.
    private void GoToFirstChange()
    {
        DiffContent content = ViewModel.Content;
        if (content.IsDiff && DiffNavigation.FindChange(content.Lines, from: -1, forward: true) is { } line)
        {
            DiffList.PutCaret(line, Math.Max(line - ViewModel.Options.ContextLines - 1, 0));
        }
    }

    // The syntax colors of a line's code (after the +, - or space of a diff line); a hunk starts the highlighting again, as
    // its first line may be in the middle of a comment. Upstream's editor colors git's own lines by the file's type too.
    private IReadOnlyList<DiffTextRun>? Highlight(SyntaxHighlighter? highlighter, DiffLine line)
    {
        if (highlighter is null)
        {
            return null;
        }

        bool isGitLine = line.Kind is DiffLineKind.Header or DiffLineKind.Hunk;
        if (isGitLine)
        {
            highlighter.Reset();
        }

        int prefix = ViewModel.Content.IsDiff && line.Text.Length > 0 && !isGitLine ? 1 : 0;
        List<DiffTextRun> runs = prefix > 0 ? [new DiffTextRun(line.Text[..prefix], null, false, false)] : [];
        string code = line.Text[prefix..];
        bool marks = ViewModel.Options.ShowNonPrintingChars;

        // Upstream's marker of an added or removed line has its own text color; git's colors are laid over the syntax's.
        bool isMarked = line.ColorRuns is null && line.Kind is (DiffLineKind.Added or DiffLineKind.Removed);
        foreach (SyntaxRun run in highlighter.HighlightLine(code))
        {
            string text = code.Substring(run.Start, run.Length);
            runs.Add(new DiffTextRun(marks ? NonPrintingCharacters.Mark(text) : text,
                !isMarked && run.Style?.Color is { } color ? ThemeBrushes.Syntax(color) : null,
                run.Style?.Bold == true, run.Style?.Italic == true));
        }

        if (marks)
        {
            runs.Add(new DiffTextRun(EndOfLineMark(line), null, false, false));
        }

        if (isGitLine)
        {
            highlighter.Reset();
        }

        return runs;
    }

    // Upstream FileViewer's hotkeys, while the diff has the focus.
    private void OnDiffKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (RunHotkey(e))
        {
            e.Handled = true;
        }
    }

    /// <summary>
    ///  Upstream FileViewer's <c>ExecuteCommand</c> for a key: true when the viewer took it. A window that reads its own
    ///  hotkeys before its controls asks the viewer first while it has the focus, as upstream's inner controls come first.
    /// </summary>
    public bool RunHotkey(Avalonia.Input.KeyEventArgs e)
    {
        if (Hotkeys.Diff.Match(e) is not { } command)
        {
            return false;
        }

        switch (command)
        {
            case DiffCommand.NextChange:
            case DiffCommand.PreviousChange:
                SyncSelection();
                ViewModel.GoToChangeCommand.Execute(command == DiffCommand.NextChange);
                return true;
            case DiffCommand.IgnoreAllWhitespace:
                ViewModel.IgnoreAllWhitespace = !ViewModel.IgnoreAllWhitespace;
                return true;
            case DiffCommand.IncreaseContext:
                ViewModel.IncreaseContextCommand.Execute(null);
                return true;
            case DiffCommand.DecreaseContext:
                ViewModel.DecreaseContextCommand.Execute(null);
                return true;
            case DiffCommand.ShowEntireFile:
                ViewModel.ShowEntireFile = !ViewModel.ShowEntireFile;
                return true;
            case DiffCommand.StageLines:
            case DiffCommand.UnstageLines:
            case DiffCommand.ResetLines:
            case DiffCommand.StageHunk:
            case DiffCommand.UnstageHunk:
            case DiffCommand.ResetHunk:
                if (LinesHotkey is { } handler)
                {
                    handler(this, command);
                    return true;
                }

                return false;

            // Upstream's replace item finds in a viewer that cannot be edited, and every viewer here is such a one.
            case DiffCommand.Find:
            case DiffCommand.Replace:
                Find();
                return true;

            // Upstream's FindNextAsync(searchForwardOrOpenWithDifftool): with nothing to look for, F3 is the window's
            // "open with difftool".
            case DiffCommand.FindNextOrOpenWithDifftool:
                if (_findWindow is not { LookFor.Length: > 0 })
                {
                    return false;
                }

                UiActions.Run(() => FindNextAsync(viaF3: true, searchBackward: false, TextNotFoundText),
                    ex => ViewModel.ReportError(ex.Message));
                return true;
            case DiffCommand.FindPrevious:
                UiActions.Run(() => FindNextAsync(viaF3: true, searchBackward: true, TextNotFoundText),
                    ex => ViewModel.ReportError(ex.Message));
                return true;
            case DiffCommand.GoToLine:
                UiActions.Run(GoToLineAsync, ex => ViewModel.ReportError(ex.Message));
                return true;

            // Upstream's PerformClickIfAvailable: only while the menu offers the item.
            case DiffCommand.TreatFileAsText:
                return ViewModel.TryToggleTreatAllFilesAsText();
            case DiffCommand.ShowGitWordColoring:
                return ViewModel.TryToggleGitWordDiff();
            case DiffCommand.ShowDifftastic:
                return ViewModel.TryToggleDifftastic();
            case DiffCommand.ShowSyntaxHighlighting:
                return ViewModel.TryToggleSyntaxHighlighting();

            // Upstream's GoToNextOccurrence and GoToPreviousOccurrence take the key whether or not there is one.
            case DiffCommand.NextOccurrence:
                DiffList.GoToNextOccurrence();
                return true;
            case DiffCommand.PreviousOccurrence:
                DiffList.GoToPreviousOccurrence();
                return true;
            default:
                return false;
        }
    }
}

/// <summary>
///  A diff line as the list shows it, with its old and new line numbers (empty where the line has none). As upstream's
///  diff viewer, added, removed and hunk lines are marked by their background.
/// </summary>
public sealed record DiffLineItem(
    string Text,
    IBrush Foreground,
    IBrush? Background = null,
    string OldNumber = "",
    string NewNumber = "")
{
    /// <summary>
    ///  The line in parts with their syntax colors, or null when the file has no syntax definition.
    /// </summary>
    public IReadOnlyList<DiffTextRun>? Runs { get; init; }

    /// <summary>
    ///  The diff line's kind, which colors its line numbers as upstream's; also set where git's colors are shown instead of
    ///  <see cref="Background"/>.
    /// </summary>
    public DiffLineKind Kind { get; init; } = DiffLineKind.Context;

    /// <summary>
    ///  Upstream's zero-width marks before these columns, where the paired line has text this one does not.
    /// </summary>
    public IReadOnlyList<(int Column, IBrush Brush)>? Anchors { get; init; }
}

/// <summary>
///  A part of a line with its syntax color (null for the line's color), bold and italic.
/// </summary>
public sealed record DiffTextRun(string Text, IBrush? Foreground, bool Bold, bool Italic)
{
    /// <summary>
    ///  The part's background, e.g. a found occurrence's mark; null for the line's.
    /// </summary>
    public IBrush? Background { get; init; }
}

/// <summary>
///  A text block that shows <see cref="Runs"/> in their colors when there are any, otherwise its text.
/// </summary>
public sealed class SyntaxTextBlock : TextBlock
{
    public static readonly StyledProperty<IReadOnlyList<DiffTextRun>?> RunsProperty =
        AvaloniaProperty.Register<SyntaxTextBlock, IReadOnlyList<DiffTextRun>?>(nameof(Runs));

    public IReadOnlyList<DiffTextRun>? Runs
    {
        get => GetValue(RunsProperty);
        set => SetValue(RunsProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != RunsProperty)
        {
            return;
        }

        if (Runs is not { } runs)
        {
            Inlines = null;
            return;
        }

        InlineCollection inlines = [];
        foreach (DiffTextRun run in runs)
        {
            Run inline = new(run.Text);
            if (run.Foreground is not null)
            {
                inline.Foreground = run.Foreground;
            }

            if (run.Bold)
            {
                inline.FontWeight = FontWeight.Bold;
            }

            if (run.Italic)
            {
                inline.FontStyle = FontStyle.Italic;
            }

            if (run.Background is not null)
            {
                inline.Background = run.Background;
            }

            inlines.Add(inline);
        }

        Inlines = inlines;
    }
}
