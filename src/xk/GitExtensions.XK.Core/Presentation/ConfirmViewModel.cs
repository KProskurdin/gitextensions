using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitExtensions.XK.Core.Platform;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.XK.Core.Presentation;

/// <summary>
///  The view model of a Yes or No question with, as upstream's <c>ConfirmSuppressible</c>, an optional "Don't show me this
///  message again" and a footnote. Closes its window with true for Yes.
/// </summary>
public sealed partial class ConfirmViewModel : DialogViewModel
{
    // The window's title when the caller gives none.
    private const string DefaultCaption = AppIdentity.Name;

    /// <param name="offerDontShowAgain">Shows the check box that turns the question off.</param>
    /// <param name="dontShowAgainText">The check box's text; upstream's "Don't show me this message again" when null.</param>
    /// <param name="heading">A task dialog's heading, shown larger above the message; null for none.</param>
    /// <param name="footnote">A task dialog's footnote, below the buttons; null for none.</param>
    public ConfirmViewModel(IDialogHost host, string message, string? caption = null, bool offerDontShowAgain = false,
        string? dontShowAgainText = null, MessageBoxIcon icon = MessageBoxIcon.Question, bool defaultIsCancel = false,
        string? heading = null, string? footnote = null)
        : base(host)
    {
        Icon = icon;
        DefaultIsCancel = defaultIsCancel;
        Heading = heading;
        Footnote = footnote;
        Message = message;
        Caption = caption ?? DefaultCaption;
        OfferDontShowAgain = offerDontShowAgain;
        DontShowAgainText = (dontShowAgainText ?? Settings.Confirmations.DontShowAgain).Replace('&', '_');
    }

    /// <summary>
    ///  The picture beside the question.
    /// </summary>
    public MessageBoxIcon Icon { get; }

    /// <summary>
    ///  True when Enter declines, as upstream's questions whose default button is No.
    /// </summary>
    public bool DefaultIsCancel { get; }

    /// <summary>
    ///  A task dialog's heading, shown larger above the message; null for none.
    /// </summary>
    public string? Heading { get; }

    /// <summary>
    ///  A task dialog's footnote, below the buttons; null for none.
    /// </summary>
    public string? Footnote { get; }

    /// <summary>
    ///  True for what upstream asks in a message box: a question without a heading or a check box.
    /// </summary>
    public bool IsPlain => Heading is null && !OfferDontShowAgain;

    /// <inheritdoc cref="MessageBoxViewModel.IsNarrow"/>
    public bool IsNarrow => IsPlain && MessageBoxViewModel.IsShort(Message);

    public string Message { get; }

    public string Caption { get; }

    public bool OfferDontShowAgain { get; }

    /// <summary>
    ///  The check box's text, its access key marked as Avalonia does.
    /// </summary>
    public string DontShowAgainText { get; }

    /// <summary>
    ///  True when the user ticked "Don't show me this message again".
    /// </summary>
    [ObservableProperty]
    public partial bool DontShowAgain { get; set; }

    [RelayCommand]
    private void Confirm() => Host.Close(true);

    [RelayCommand]
    private void Cancel() => Host.Close(false);
}
