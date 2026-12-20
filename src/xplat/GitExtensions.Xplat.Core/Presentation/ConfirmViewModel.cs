using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.Core.Presentation;

/// <summary>
///  The view model of a question with a confirm and a cancel button and, as upstream's <c>ConfirmSuppressible</c>, an
///  optional "Don't show me this message again". Closes its window with true when confirmed.
/// </summary>
public sealed partial class ConfirmViewModel : DialogViewModel
{
    // The window's title when the caller gives none.
    private const string DefaultCaption = "Git Extensions";

    /// <param name="offerDontShowAgain">Shows the check box that turns the question off.</param>
    /// <param name="dontShowAgainText">The check box's text; upstream's "Don't show me this message again" when null.</param>
    /// <param name="heading">A task dialog's heading, shown larger above the message; null for none.</param>
    public ConfirmViewModel(IDialogHost host, string message, string confirmText, string? caption = null,
        bool offerDontShowAgain = false, string? cancelText = null, string? dontShowAgainText = null,
        MessageBoxIcon icon = MessageBoxIcon.Question, bool defaultIsCancel = false, string? heading = null)
        : base(host)
    {
        Icon = icon;
        DefaultIsCancel = defaultIsCancel;
        Heading = heading;
        Message = message;
        ConfirmText = confirmText;
        Caption = caption ?? DefaultCaption;
        CancelText = cancelText ?? host.Translate("Cancel");
        OfferDontShowAgain = offerDontShowAgain;
        DontShowAgainText = dontShowAgainText ?? Settings.Confirmations.DontShowAgain;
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
    ///  True for what upstream asks in a message box: a question without a heading or a check box.
    /// </summary>
    public bool IsPlain => Heading is null && !OfferDontShowAgain;

    /// <inheritdoc cref="MessageBoxViewModel.IsNarrow"/>
    public bool IsNarrow => IsPlain && MessageBoxViewModel.IsShort(Message);

    public string Message { get; }

    public string ConfirmText { get; }

    public string Caption { get; }

    public string CancelText { get; }

    public bool OfferDontShowAgain { get; }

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
