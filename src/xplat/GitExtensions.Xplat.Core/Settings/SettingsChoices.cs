using CommunityToolkit.Mvvm.ComponentModel;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  A font of upstream's Fonts page: a button that names the font in use, in that font, and opens the font dialog.
/// </summary>
/// <param name="font">The font.</param>
/// <param name="label">Upstream's label.</param>
/// <param name="stored">The stored font, or null for the app's own.</param>
/// <param name="defaultFamily">The family of the app's own font.</param>
public sealed partial class FontChoice(AppFont font, string label, FontSetting? stored, string defaultFamily) : ObservableObject
{
    // Upstream's default sizes: its code font is 10 points, the others 9.
    private const float CodeSize = 10;
    private const float OtherSize = 9;

    public AppFont Font { get; } = font;

    public string Label { get; } = label;

    public FontSetting? Stored { get; } = stored;

    /// <summary>
    ///  The font in use or chosen in the dialog.
    /// </summary>
    [ObservableProperty]
    public partial FontSetting Current { get; private set; } = stored ?? new FontSetting(defaultFamily, DefaultSize(font));

    /// <summary>
    ///  The font to store, or null for the app's own, which stays the app's own until another is chosen.
    /// </summary>
    public FontSetting? Chosen { get; private set; } = stored;

    /// <summary>
    ///  Keeps the font chosen in the dialog until the page is saved.
    /// </summary>
    public void Choose(FontSetting chosen)
    {
        if (chosen != Current)
        {
            Current = chosen;
            Chosen = chosen;
        }
    }

    public static float DefaultSize(AppFont font) => font == AppFont.Code ? CodeSize : OtherSize;
}

/// <summary>
///  One question of the Confirmations page: checked means the app asks first. A three-state one shows upstream's
///  in-between state too (<see cref="Confirmations.CheckState"/>).
/// </summary>
public sealed partial class ConfirmationChoice(ConfirmationOption option, bool? checkState) : ObservableObject
{
    public Confirmation Confirmation => option.Confirmation;

    public string Label => option.Label;

    public bool IsThreeState => option.IsThreeState;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Asks))]
    public partial bool? CheckState { get; set; } = checkState;

    /// <summary>
    ///  True when the box is checked.
    /// </summary>
    public bool Asks
    {
        get => CheckState == true;
        set => CheckState = value;
    }
}

/// <summary>
///  A group of the Confirmations page, as upstream groups its questions.
/// </summary>
public sealed record ConfirmationGroup(string Header, IReadOnlyList<ConfirmationChoice> Choices);
