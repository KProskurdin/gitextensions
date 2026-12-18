using System.Diagnostics;
using Avalonia.Controls;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Ui;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using MessageBoxDefaultButton = System.Windows.Forms.MessageBoxDefaultButton;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.App;

/// <summary>
///  A window as its view model's <see cref="IDialogHost"/>: upstream's translations by English text, the shell's message
///  box and error window, and closing.
/// </summary>
internal sealed class WindowDialogHost : IDialogHost
{
    private readonly Window _window;

    // True once the window is closed: an error a command reports late (its repository read failing as the window went)
    // is traced, since no window can be shown over a closed one.
    private bool _closed;

    public WindowDialogHost(Window window)
    {
        _window = window;
        window.Closed += (_, _) => _closed = true;
    }

    /// <summary>
    ///  The window that the questions show over while the window itself is not shown: upstream's "push at once" and "pull
    ///  at once" run the form's checks before, or without, showing the form.
    /// </summary>
    public Window? HiddenOwner { get; set; }

    /// <summary>
    ///  True once the view model closed the window, with <see cref="Result"/>.
    /// </summary>
    public bool IsClosed { get; private set; }

    public object? Result { get; private set; }

    private Window Owner => _window.IsVisible ? _window : HiddenOwner ?? _window;

    public string Translate(string english) => UpstreamTranslation.ByText(english);

    public string Translate(string category, string name, string english) => UpstreamTranslation.Text(category, name, english);

    public Task ShowMessageAsync(string text, string? caption = null, MessageBoxIcon icon = MessageBoxIcon.Error)
        => new MessageBoxWindow(text, caption ?? _window.Title ?? "", MessageBoxButtons.OK, icon).ShowDialog(Owner);

    public async Task<bool> ConfirmAsync(string text, string? caption = null, bool defaultIsNo = false,
        MessageBoxIcon icon = MessageBoxIcon.Question)
    {
        MessageBoxWindow question = new(text, caption ?? _window.Title ?? "", MessageBoxButtons.YesNo, icon,
            defaultIsNo ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);
        await question.ShowDialog(Owner);
        return question.Result == System.Windows.Forms.DialogResult.Yes;
    }

    public async Task<bool?> AskAsync(string text, string? caption = null, bool defaultIsNo = false,
        MessageBoxIcon icon = MessageBoxIcon.Question)
    {
        MessageBoxWindow question = new(text, caption ?? _window.Title ?? "", MessageBoxButtons.YesNoCancel, icon,
            defaultIsNo ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);
        await question.ShowDialog(Owner);
        return question.Result switch
        {
            System.Windows.Forms.DialogResult.Yes => true,
            System.Windows.Forms.DialogResult.No => false,
            _ => null,
        };
    }

    public void ShowError(Exception exception)
    {
        if (_closed)
        {
            Trace.WriteLine($"Error after its window closed: {exception}");
            return;
        }

        _ = new ErrorWindow(exception.Message, ErrorReporter.Details(exception)).ShowDialog(Owner);
    }

    public void Close(object? result)
    {
        Result = result;
        IsClosed = true;
        _window.Close(result);
    }

    // Through DialogHelp's opener, which tests replace.
    public void OpenUrl(string url) => DialogHelp.Open(url);
}
