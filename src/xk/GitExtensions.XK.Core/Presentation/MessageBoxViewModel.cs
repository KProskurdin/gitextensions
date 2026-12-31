using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitExtensions.XK.Core.Platform;
using DialogResult = System.Windows.Forms.DialogResult;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using MessageBoxDefaultButton = System.Windows.Forms.MessageBoxDefaultButton;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;
using TaskDialogButton = System.Windows.Forms.TaskDialogButton;
using TaskDialogCommandLinkButton = System.Windows.Forms.TaskDialogCommandLinkButton;
using TaskDialogIcon = System.Windows.Forms.TaskDialogIcon;
using TaskDialogPage = System.Windows.Forms.TaskDialogPage;

namespace GitExtensions.XK.Core.Presentation;

/// <summary>
///  A button of the message box: its text (WinForms' access key marks turned into Avalonia's), the name tests find it by,
///  whether Enter or Escape presses it, and, for a task dialog's command link, its description.
/// </summary>
public sealed record MessageBoxChoice(
    string Text,
    string Name,
    bool IsDefault,
    bool IsCancel,
    DialogResult Result,
    TaskDialogButton? TaskButton = null,
    bool IsCommandLink = false,
    string? Description = null);

/// <summary>
///  The view model of the new shell's WinForms message box, for the message boxes upstream code shows (the shared core and
///  plugins) and for <see cref="IDialogHost"/>'s questions: the caption as title, the text, WinForms' buttons, and for a
///  task dialog its heading, command links and verification check box. <see cref="Result"/> or
///  <see cref="ChosenButton"/> is the button pressed.
/// </summary>
public sealed partial class MessageBoxViewModel : DialogViewModel
{
    private const string DefaultCaption = AppIdentity.Name;

    // About five lines of a message box.
    private const int ShortTextLength = 300;

    private readonly TaskDialogPage? _page;

    /// <summary>
    ///  A WinForms message box: the text, the caption as title, WinForms' buttons and its icon.
    /// </summary>
    public MessageBoxViewModel(IDialogHost host, string text, string caption, MessageBoxButtons buttons,
        MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        : base(host)
    {
        Icon = icon;
        Title = string.IsNullOrEmpty(caption) ? DefaultCaption : caption;
        Text = text;
        IReadOnlyList<DialogResult> results = ButtonsOf(buttons);
        int defaultIndex = defaultButton switch
        {
            MessageBoxDefaultButton.Button2 => 1,
            MessageBoxDefaultButton.Button3 => 2,
            _ => 0,
        };

        Result = ClosedResult(buttons);
        CanClose = Result != DialogResult.None;
        Choices =
        [
            .. results.Select((result, index) => new MessageBoxChoice(TextOf(result), $"{result}Button",
                IsDefault: index == Math.Min(defaultIndex, results.Count - 1), IsCancel: result == DialogResult.Cancel,
                result))
        ];
    }

    /// <summary>
    ///  A WinForms task dialog shown as a message box: the heading above the text, the command links in rows of their own,
    ///  the page's other buttons and its verification check box, which <see cref="OnClosed"/> writes back to the page.
    /// </summary>
    public MessageBoxViewModel(IDialogHost host, TaskDialogPage page)
        : base(host)
    {
        _page = page;
        CanClose = page.AllowCancel || page.Buttons.Count == 0 || page.Buttons.Contains(TaskDialogButton.Cancel);
        Title = string.IsNullOrEmpty(page.Caption) ? DefaultCaption : page.Caption;
        Heading = string.IsNullOrEmpty(page.Heading) ? null : page.Heading;
        Text = page.Text ?? "";
        Icon = page.Icon switch
        {
            TaskDialogIcon.Information => MessageBoxIcon.Information,
            TaskDialogIcon.Warning or TaskDialogIcon.Shield => MessageBoxIcon.Warning,
            TaskDialogIcon.Error => MessageBoxIcon.Error,
            _ => MessageBoxIcon.None,
        };
        VerificationText = page.Verification?.Text?.Replace('&', '_');
        VerificationChecked = page.Verification?.Checked == true;

        // Windows shows the command links before the other buttons, and the first enabled button is the default one.
        TaskDialogButton? defaultChoice = page.DefaultButton
            ?? page.Buttons.OfType<TaskDialogCommandLinkButton>().FirstOrDefault(link => link.Enabled)
            ?? page.Buttons.FirstOrDefault();
        Choices =
        [
            .. page.Buttons.Select(choice => new MessageBoxChoice(
                choice.Text?.Replace('&', '_') ?? "",
                "",
                IsDefault: choice == defaultChoice,
                IsCancel: choice == TaskDialogButton.Cancel || choice == TaskDialogButton.Close,
                DialogResult.None,
                choice,
                choice is TaskDialogCommandLinkButton,
                (choice as TaskDialogCommandLinkButton)?.DescriptionText))
        ];
    }

    /// <summary>
    ///  Whether the title bar and Esc close the box: as Windows, only with a Cancel button, OK alone or a task dialog that
    ///  allows it.
    /// </summary>
    public bool CanClose { get; }

    /// <summary>
    ///  True for a message box, false for a task dialog, which Windows lays out with less room around the text.
    /// </summary>
    public bool IsPlain => _page is null;

    /// <summary>
    ///  True for a message box with a short text, whose lines Windows breaks early; a long text, such as git's output, gets
    ///  the wider box so that it stays readable.
    /// </summary>
    public bool IsNarrow => IsPlain && IsShort(Text);

    public string Title { get; }

    /// <summary>
    ///  The picture beside the text.
    /// </summary>
    public MessageBoxIcon Icon { get; }

    /// <summary>
    ///  A task dialog's heading, shown larger above the text; null for none.
    /// </summary>
    public string? Heading { get; }

    public string Text { get; }

    /// <summary>
    ///  The buttons, command links included, in the page's order.
    /// </summary>
    public IReadOnlyList<MessageBoxChoice> Choices { get; }

    /// <summary>
    ///  A task dialog's verification check box text; null for none.
    /// </summary>
    public string? VerificationText { get; }

    [ObservableProperty]
    public partial bool VerificationChecked { get; set; }

    /// <summary>
    ///  The button pressed, or the result of closing the box.
    /// </summary>
    public DialogResult Result { get; private set; }

    /// <summary>
    ///  The task dialog button pressed; WinForms' Cancel when the box was closed.
    /// </summary>
    public TaskDialogButton ChosenButton { get; private set; } = TaskDialogButton.Cancel;

    /// <summary>
    ///  Writes the verification choice back to the task dialog's page, when the window closes.
    /// </summary>
    public void OnClosed()
    {
        if (_page?.Verification is { } verification)
        {
            verification.Checked = VerificationChecked;
        }
    }

    [RelayCommand]
    private void Choose(MessageBoxChoice choice)
    {
        if (choice.TaskButton is { } taskButton)
        {
            // As WinForms' task dialog: the button's Click, then the dialog closes unless the button keeps it open.
            taskButton.PerformClick();
            if (!taskButton.AllowCloseDialog)
            {
                return;
            }

            ChosenButton = taskButton;
            Host.Close(null);
            return;
        }

        Result = choice.Result;
        Host.Close(choice.Result);
    }

    /// <summary>
    ///  The answer of a message box closed without pressing a button: as WinForms, Cancel when there is a Cancel button,
    ///  OK with OK alone, otherwise None.
    /// </summary>
    public static DialogResult ClosedResult(MessageBoxButtons buttons)
    {
        IReadOnlyList<DialogResult> results = ButtonsOf(buttons);
        return results.Contains(DialogResult.Cancel) ? DialogResult.Cancel
            : results is [DialogResult.OK] ? DialogResult.OK
            : DialogResult.None;
    }

    /// <summary>
    ///  Whether a message is a sentence or two, not a long text.
    /// </summary>
    public static bool IsShort(string text) => text.Length <= ShortTextLength;

    private static IReadOnlyList<DialogResult> ButtonsOf(MessageBoxButtons buttons) => buttons switch
    {
        MessageBoxButtons.OKCancel => [DialogResult.OK, DialogResult.Cancel],
        MessageBoxButtons.AbortRetryIgnore => [DialogResult.Abort, DialogResult.Retry, DialogResult.Ignore],
        MessageBoxButtons.YesNoCancel => [DialogResult.Yes, DialogResult.No, DialogResult.Cancel],
        MessageBoxButtons.YesNo => [DialogResult.Yes, DialogResult.No],
        MessageBoxButtons.RetryCancel => [DialogResult.Retry, DialogResult.Cancel],
        MessageBoxButtons.CancelTryContinue => [DialogResult.Cancel, DialogResult.TryAgain, DialogResult.Continue],
        _ => [DialogResult.OK],
    };

    private static string TextOf(DialogResult result) => result switch
    {
        DialogResult.TryAgain => "_Try Again",
        DialogResult.OK or DialogResult.Cancel => result.ToString(),

        // The access keys of Windows' own buttons, marked as Avalonia does.
        _ => $"_{result}",
    };
}
