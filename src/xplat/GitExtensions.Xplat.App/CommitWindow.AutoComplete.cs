using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitExtensions.Xplat.Core.Repository;
using GitUI.AutoCompletion;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream <c>EditNetSpell</c>'s auto-completion of the commit message (setting <c>ProvideAutocompletion</c>): typing a word
///  lists the words of the changed files that complete it, Ctrl+Space asks for the list (taking the only match at once),
///  Tab or Enter takes the selected word and Escape closes the list.
/// </summary>
public partial class CommitWindow
{
    // Upstream's AutoCompleteTimer: the list follows typing after this pause.
    private static readonly TimeSpan _autoCompleteDelay = TimeSpan.FromMilliseconds(200);

    // Upstream's AutoCompleteToolTipTimer: how long the "not available yet" tooltip shows.
    private static readonly TimeSpan _autoCompleteToolTipTime = TimeSpan.FromSeconds(2);

    // Upstream's GetCursorPosition: the list starts this far right of the caret.
    private const double AutoCompleteCaretOffset = 2;

    // A row's padding on both sides and the list's border on both sides.
    private const double AutoCompleteRowChrome = (2 * 2) + (2 * 1);

    // Fluent's resource for the scroll bar's width, which a shortened list makes room for (upstream's
    // SystemInformation.VerticalScrollBarWidth), and the width without it.
    private const string ScrollBarSizeResource = "ScrollBarSize";
    private const double DefaultScrollBarSize = 12;

    // Counts the tooltips shown, so only the last one's timer hides it.
    private int _autoCompleteToolTips;

    // Counts the requests to follow the typing, so only the last one after the pause shows the list.
    private int _autoCompleteRequests;

    private CancellationTokenSource _autoCompleteCancellation = new();

    // The words of the changes, once read; null while they are being read or when auto-completion is off.
    private IReadOnlyList<AutoCompleteWord>? _autoCompleteWords;

    // Ctrl+Space was pressed while the words were being read, so the list opens when they are there.
    private bool _autoCompleteAsked;

    // Typing paused while the words were being read. They are read again each time the changes are, also when the file
    // watcher reports late, so this happens at any time, not only just after the window opens.
    private bool _autoCompleteFollowTypingWhenRead;
    private IReadOnlyList<AutoCompleteWord> _autoCompleteMatches = [];

    // Upstream's _autoCompleteWasUserActivated: after Ctrl+Space the list also follows a word of one letter.
    private bool _autoCompleteWasUserActivated;

    /// <summary>
    ///  The words the list currently offers; empty when it is closed.
    /// </summary>
    public IReadOnlyList<string> AutoCompleteOffers
        => AutoCompleteList.IsVisible ? [.. _autoCompleteMatches.Select(word => word.Word)] : [];

    /// <summary>
    ///  Upstream's tooltip while the words are being read; null when it is hidden.
    /// </summary>
    public string? AutoCompleteToolTipShown => AutoCompleteToolTip.IsVisible ? AutoCompleteToolTipText.Text : null;

    private void InitializeAutoCompletion()
    {
        AutoCompleteToolTipText.Text = CommitMessageAutoCompletion.NotAvailableYet;

        // The message box marks the input handled as it inserts it.
        CommitMessageBox.AddHandler(TextInputEvent, OnMessageTextInput, RoutingStrategies.Bubble,
            handledEventsToo: true);
        CommitMessageBox.LostFocus += (_, _) => CloseAutoComplete();
        AutoCompleteList.Tapped += (_, _) => AcceptAutoComplete();
        Opened += (_, _) => RefreshAutoCompleteWords();
        Closed += (_, _) =>
        {
            _autoCompleteRequests++;
            _autoCompleteCancellation.Cancel();
        };
    }

    // Upstream's RefreshAutoCompleteWords, when the window opens and the changes are read again.
    private void RefreshAutoCompleteWords()
    {
        _autoCompleteCancellation.Cancel();
        _autoCompleteCancellation = new CancellationTokenSource();
        _autoCompleteWords = null;
        if (_preferences.ProvideAutocompletion)
        {
            CancellationToken cancellation = _autoCompleteCancellation.Token;
            UiActions.Run(() => LoadAutoCompleteWordsAsync(cancellation),
                ex => System.Diagnostics.Trace.WriteLine($"Auto-completion words: {ex.Message}"));
        }
    }

    private async Task LoadAutoCompleteWordsAsync(CancellationToken cancellation)
    {
        try
        {
            IReadOnlyList<AutoCompleteWord> words =
                await AppServices.LoadAutoCompleteWords(_repositoryPath, cancellation);
            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            _autoCompleteWords = words;
            if (_autoCompleteAsked)
            {
                _autoCompleteAsked = false;
                UpdateOrShowAutoComplete(calledByUser: true);
            }
            else if (_autoCompleteFollowTypingWhenRead)
            {
                _autoCompleteFollowTypingWhenRead = false;
                UpdateOrShowAutoComplete(calledByUser: false);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer read replaced this one.
        }
    }

    // Upstream's TextBox_KeyPress: a separator closes the list, other typing shows it after the pause.
    private void OnMessageTextInput(object? sender, TextInputEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Text) || e.Text.Any(CommitMessageAutoCompletion.IsSeparator))
        {
            CloseAutoComplete();
            return;
        }

        ScheduleAutoComplete();
    }

    // Upstream's AutoCompleteTimer, restarted by each key: the list follows the typing once it pauses.
    private void ScheduleAutoComplete()
    {
        int request = ++_autoCompleteRequests;
        _ = Task.Delay(_autoCompleteDelay).ContinueWith(
            _ => Dispatcher.UIThread.Post(() =>
            {
                if (request == _autoCompleteRequests)
                {
                    UpdateOrShowAutoComplete(calledByUser: false);
                }
            }),
            TaskScheduler.Default);
    }

    // Before the window's own keys (Escape closes the window); true when the key was the list's.
    private bool HandleAutoCompleteKey(KeyEventArgs e)
    {
        if (e.Source != CommitMessageBox)
        {
            return false;
        }

        if (IsAutoCompleteKey(e) && _preferences.ProvideAutocompletion)
        {
            UpdateOrShowAutoComplete(calledByUser: true);
            return true;
        }

        if (e.Key == Key.Back)
        {
            // As upstream: deleting a separator, or at the start, closes the list; otherwise it follows the shorter word.
            string text = CommitMessageBox.Text ?? "";
            int caret = CommitMessageBox.CaretIndex;
            if (caret == 0 || CommitMessageAutoCompletion.IsSeparator(text[Math.Min(caret, text.Length) - 1]))
            {
                CloseAutoComplete();
            }
            else if (AutoCompleteList.IsVisible)
            {
                ScheduleAutoComplete();
            }

            return false;
        }

        if (!AutoCompleteList.IsVisible || e.KeyModifiers != KeyModifiers.None)
        {
            return false;
        }

        switch (e.Key)
        {
            case Key.Tab or Key.Enter:
                AcceptAutoComplete();
                return true;
            case Key.Escape:
                CloseAutoComplete();
                return true;
            case Key.Down:
                AutoCompleteList.SelectedIndex =
                    Math.Min(AutoCompleteList.SelectedIndex + 1, AutoCompleteList.ItemCount - 1);
                AutoCompleteList.ScrollIntoView(AutoCompleteList.SelectedIndex);
                return true;
            case Key.Up:
                AutoCompleteList.SelectedIndex = Math.Max(AutoCompleteList.SelectedIndex - 1, 0);
                AutoCompleteList.ScrollIntoView(AutoCompleteList.SelectedIndex);
                return true;
            default:
                return false;
        }
    }

    // Upstream's UpdateOrShowAutoComplete.
    private void UpdateOrShowAutoComplete(bool calledByUser)
    {
        if (!_preferences.ProvideAutocompletion)
        {
            return;
        }

        if (_autoCompleteWords is not { } words)
        {
            // Upstream says the words are still being read; here the list also opens once they are.
            _autoCompleteAsked |= calledByUser;
            _autoCompleteFollowTypingWhenRead = !calledByUser;
            if (calledByUser)
            {
                ShowAutoCompleteToolTip();
            }

            return;
        }

        HideAutoCompleteToolTip();

        string text = CommitMessageBox.Text ?? "";
        int caret = Math.Min(CommitMessageBox.CaretIndex, text.Length);
        string word = CommitMessageAutoCompletion.WordAtCursor(text, caret);
        if (word.Length <= 1 && !calledByUser && !_autoCompleteWasUserActivated)
        {
            CloseAutoComplete();
            return;
        }

        // Upstream's list is Sorted, the Windows list box's order of its texts.
        IReadOnlyList<AutoCompleteWord> matches =
        [
            .. CommitMessageAutoCompletion.Matches(words, word)
                .OrderBy(match => match.Word, StringComparer.CurrentCultureIgnoreCase)
        ];
        if (matches.Count == 0)
        {
            CloseAutoComplete();
            return;
        }

        if (matches.Count == 1 && calledByUser)
        {
            AcceptAutoComplete(matches[0]);
            return;
        }

        _autoCompleteWasUserActivated |= calledByUser;
        _autoCompleteMatches = matches;
        AutoCompleteList.ItemsSource = matches.Select(match => match.Word).ToList();
        AutoCompleteList.SelectedIndex = 0;
        PlaceAutoCompleteList([.. matches.Select(match => match.Word)]);
        AutoCompleteList.IsVisible = true;
        AutoCompleteList.ScrollIntoView(0);
    }

    // Upstream's UpdateOrShowAutoComplete: the list at the caret, below its line, one row taller than its words and as wide
    // as the longest. A list that does not fit below is shortened while that leaves it more than half the box, else moved up
    // (and shortened if it is taller than the box), and gets room for its scroll bar then.
    private void PlaceAutoCompleteList(IReadOnlyList<string> words)
    {
        Typeface typeface = new(CommitMessageBox.FontFamily, CommitMessageBox.FontStyle, CommitMessageBox.FontWeight);
        double fontSize = CommitMessageBox.FontSize;
        double rowHeight;
        using (TextLayout row = new("Xg", typeface, fontSize, foreground: null))
        {
            rowHeight = Math.Ceiling(row.Height);
        }

        double width = 0;
        foreach (string word in words)
        {
            using TextLayout layout = new(word, typeface, fontSize, foreground: null);
            width = Math.Max(width, layout.WidthIncludingTrailingWhitespace);
        }

        width = Math.Ceiling(width + AutoCompleteRowChrome);
        Rect caret = CaretRect();
        double boxHeight = AutoCompleteLayer.Bounds.Height;
        double top = caret.Bottom;
        double height = (words.Count + 1) * rowHeight;
        if (top + height > boxHeight)
        {
            if (boxHeight - top > boxHeight / 2)
            {
                height = boxHeight - top;
            }
            else
            {
                top = Math.Max(0, boxHeight - height);
                height = Math.Min(boxHeight - top, height);
            }

            width += this.TryFindResource(ScrollBarSizeResource, out object? size) && size is double scrollBar
                ? scrollBar
                : DefaultScrollBarSize;
        }

        // Upstream's list can reach past the box's right edge; the layer clips, so the list moves left instead.
        double left = Math.Max(0, Math.Min(caret.X + AutoCompleteCaretOffset, AutoCompleteLayer.Bounds.Width - width));
        Canvas.SetLeft(AutoCompleteList, left);
        Canvas.SetTop(AutoCompleteList, top);
        AutoCompleteList.Width = width;
        AutoCompleteList.Height = height;
    }

    private void AcceptAutoComplete(AutoCompleteWord? word = null)
    {
        word ??= AutoCompleteList.SelectedIndex is >= 0 and var index && index < _autoCompleteMatches.Count
            ? _autoCompleteMatches[index]
            : null;
        if (word is not null)
        {
            string text = CommitMessageBox.Text ?? "";
            (string completed, int caret) = CommitMessageAutoCompletion.Accept(text,
                Math.Min(CommitMessageBox.CaretIndex, text.Length), word.Word);
            SetMessage(completed, caret);
        }

        CloseAutoComplete();
    }

    private void CloseAutoComplete()
    {
        _autoCompleteRequests++;
        _autoCompleteFollowTypingWhenRead = false;
        AutoCompleteList.IsVisible = false;
        _autoCompleteMatches = [];
        _autoCompleteWasUserActivated = false;
    }

    // Upstream's AutoCompleteToolTip at the caret, hidden by its timer or once the words are there.
    private void ShowAutoCompleteToolTip()
    {
        int shown = ++_autoCompleteToolTips;
        Rect caret = CaretRect();
        AutoCompleteToolTip.Measure(Size.Infinity);
        Size size = AutoCompleteToolTip.DesiredSize;

        // Below the caret's line, or above it when the box has no room below.
        double top = caret.Bottom + size.Height <= AutoCompleteLayer.Bounds.Height
            ? caret.Bottom
            : Math.Max(0, caret.Top - size.Height);
        Canvas.SetLeft(AutoCompleteToolTip,
            Math.Max(0, Math.Min(caret.X + AutoCompleteCaretOffset, AutoCompleteLayer.Bounds.Width - size.Width)));
        Canvas.SetTop(AutoCompleteToolTip, top);
        AutoCompleteToolTip.IsVisible = true;
        DispatcherTimer.RunOnce(() =>
        {
            if (shown == _autoCompleteToolTips)
            {
                AutoCompleteToolTip.IsVisible = false;
            }
        }, _autoCompleteToolTipTime);
    }

    private void HideAutoCompleteToolTip()
    {
        _autoCompleteToolTips++;
        AutoCompleteToolTip.IsVisible = false;
    }

    // Upstream's Ctrl+Space stays Ctrl on macOS, as Cmd+Space is Spotlight's. It can be the system's key for the next input
    // source too, so macOS also gets its own key for asking for completions, Option+Esc.
    private static bool IsAutoCompleteKey(KeyEventArgs e)
        => (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.Control)
            || (OperatingSystem.IsMacOS() && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.Alt);

    // The caret's line, in the layer over the message box, for the list to open below it.
    private Rect CaretRect()
    {
        if (CommitMessageBox.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is { } presenter
            && presenter.TranslatePoint(default, AutoCompleteLayer) is { } origin)
        {
            Rect caret = presenter.TextLayout.HitTestTextPosition(CommitMessageBox.CaretIndex);
            return caret.Translate(origin);
        }

        return new Rect(0, 0, 1, 0);
    }
}
