using GitExtensions.Xplat.Core.Presentation;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.Core.Tests;

/// <summary>
///  Records what a view model asks of its window. Translations are marked, so a test sees which texts went through
///  <see cref="IDialogHost.Translate(string)"/>.
/// </summary>
internal sealed class FakeDialogHost : IDialogHost
{
    public const string TranslatedMark = "[t]";

    public List<string> Messages { get; } = [];

    public List<Exception> Errors { get; } = [];

    public List<string> Questions { get; } = [];

    /// <summary>
    ///  The answer to every question: Yes unless a test says No.
    /// </summary>
    public bool Answer { get; set; } = true;

    public bool IsClosed { get; private set; }

    public object? Result { get; private set; }

    public string Translate(string english) => TranslatedMark + english;

    public string Translate(string category, string name, string english) => TranslatedMark + english;

    /// <summary>
    ///  The icon of the last message or question.
    /// </summary>
    public MessageBoxIcon LastIcon { get; private set; }

    public Task ShowMessageAsync(string text, string? caption = null, MessageBoxIcon icon = MessageBoxIcon.Error)
    {
        LastIcon = icon;
        Messages.Add(text);
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(string text, string? caption = null, bool defaultIsNo = false,
        MessageBoxIcon icon = MessageBoxIcon.Question)
    {
        LastIcon = icon;
        Questions.Add(text);
        return Task.FromResult(Answer);
    }

    /// <summary>
    ///  The answer to every Yes, No and Cancel question: Yes unless a test says otherwise.
    /// </summary>
    public bool? ThreeWayAnswer { get; set; } = true;

    public Task<bool?> AskAsync(string text, string? caption = null, bool defaultIsNo = false,
        MessageBoxIcon icon = MessageBoxIcon.Question)
    {
        LastIcon = icon;
        Questions.Add(text);
        return Task.FromResult(ThreeWayAnswer);
    }

    public void ShowError(Exception exception) => Errors.Add(exception);

    public List<string> OpenedUrls { get; } = [];

    public void OpenUrl(string url) => OpenedUrls.Add(url);

    public void Close(object? result)
    {
        IsClosed = true;
        Result = result;
    }
}
