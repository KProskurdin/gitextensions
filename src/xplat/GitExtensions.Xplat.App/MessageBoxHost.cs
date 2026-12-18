using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Ui;
using DialogResult = System.Windows.Forms.DialogResult;
using IWin32Window = System.Windows.Forms.IWin32Window;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using MessageBoxDefaultButton = System.Windows.Forms.MessageBoxDefaultButton;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;
using TaskDialogButton = System.Windows.Forms.TaskDialogButton;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Shows the message boxes of upstream code (the shared core's <c>MessageBoxes</c>, and plugins) as
///  <see cref="MessageBoxWindow"/>. Upstream expects the answer when the call returns, so the box is a
///  <see cref="ModalWindow"/>, which runs in a nested dispatcher frame as a WinForms modal dialog runs its own message loop.
/// </summary>
public static class MessageBoxHost
{
    // The same box asked for twice at once opens once.
    private static readonly OpenMessageBoxes _openBoxes = new();

    /// <summary>
    ///  Answers the WinForms shim's message boxes and task dialogs from now on. Not done for the headless tests: a box
    ///  nobody answers would stop a test.
    /// </summary>
    public static void Install()
    {
        Answer(Show);
        System.Windows.Forms.TaskDialog.Handler = page => Task.FromResult(_openBoxes.Show(
            [page.Caption, page.Heading, page.Text, .. page.Buttons.Select(button => button.Text)],
            () => ModalWindow.Show(() => new MessageBoxWindow(page), owner: null).ChosenButton,
            TaskDialogButton.Cancel));
    }

    /// <summary>
    ///  Lets <paramref name="handler"/> answer the shim's message boxes, or no one when it is null (a box then answers
    ///  <see cref="DialogResult.None"/>). Tests use it to record the boxes and answer them.
    /// </summary>
    public static void Answer(
        Func<IWin32Window?, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, DialogResult>? handler)
#pragma warning disable RS0030 // Upstream bans showing WinForms' MessageBox; this sets the shim's hook that answers it.
        => System.Windows.Forms.MessageBox.Handler = handler;
#pragma warning restore RS0030

    public static DialogResult Show(IWin32Window? owner, string text, string caption, MessageBoxButtons buttons,
        MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
    {
        return _openBoxes.Show(
            [caption, text, buttons.ToString()],
            () => ModalWindow.Show(() => new MessageBoxWindow(text, caption, buttons, icon, defaultButton), owner).Result,
            MessageBoxViewModel.ClosedResult(buttons));
    }
}
