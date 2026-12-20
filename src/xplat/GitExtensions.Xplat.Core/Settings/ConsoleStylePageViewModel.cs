using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitExtensions.Xplat.Core.ConsoleEmulation;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  The view model of upstream's <c>ConsoleStyleSettingsPage</c> (Windows only): the terminal program of the Console tab,
///  its theme and its font. They apply to the next terminal started.
/// </summary>
public sealed partial class ConsoleStylePageViewModel : ObservableObject
{
    /// <summary>
    ///  The theme list's first item, which upstream also stores.
    /// </summary>
    public const string DefaultTheme = "Default";

    private const string ConsoleDefaultFont = "Console Default";

    // Upstream's font when the dialog opens without a stored one.
    private static readonly FontSetting _dialogFont = new("Consolas", 12);

    private readonly Func<FontSetting, Task<FontSetting?>> _chooseFont;
    private readonly Func<string, string> _translate;
    private string _storedTheme = DefaultTheme;

    public ConsoleStylePageViewModel(IReadOnlyList<ConsoleEmulator> emulators, Func<FontSetting, Task<FontSetting?>> chooseFont,
        Func<string, string> translate)
    {
        Emulators = emulators;
        _chooseFont = chooseFont;
        _translate = translate;
    }

    public IReadOnlyList<ConsoleEmulator> Emulators { get; }

    [ObservableProperty]
    public partial ConsoleEmulator? SelectedEmulator { get; set; }

    /// <summary>
    ///  "Default", then the themes of the chosen terminal program.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseTheme))]
    public partial IReadOnlyList<string> Themes { get; private set; } = [];

    [ObservableProperty]
    public partial string? SelectedTheme { get; set; }

    public bool CanChooseTheme => Themes.Count > 1;

    /// <summary>
    ///  The font chosen, or null for the terminal program's own.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FontText), nameof(HasFont))]
    public partial FontSetting? Font { get; private set; }

    /// <summary>
    ///  The font button's text.
    /// </summary>
    public string FontText => Font?.ToString() ?? _translate(ConsoleDefaultFont);

    public bool HasFont => Font is not null;

    /// <summary>
    ///  Upstream's <c>SettingsToPage</c>.
    /// </summary>
    public void Load(IAppPreferences preferences)
    {
        _storedTheme = preferences.ConsoleTheme;
        SelectedEmulator = ConsoleEmulator.Chosen(Emulators, preferences.ConsoleEmulatorName);
        ShowThemes();
        Font = preferences.GetFont(AppFont.Console);
    }

    /// <summary>
    ///  Upstream's <c>PageToSettings</c>.
    /// </summary>
    public void Store(IAppPreferences preferences)
    {
        if (SelectedEmulator is not { } emulator)
        {
            // No terminal program is there to choose from: what the WinForms app stored stays.
            return;
        }

        preferences.ConsoleEmulatorName = emulator.Name;
        preferences.ConsoleTheme = _storedTheme = SelectedTheme ?? DefaultTheme;
        preferences.SetFont(AppFont.Console, Font);
    }

    partial void OnSelectedEmulatorChanged(ConsoleEmulator? value) => ShowThemes();

    // Upstream's RefreshThemeDropdown: the stored theme is chosen when the terminal program has it.
    private void ShowThemes()
    {
        Themes = SelectedEmulator is { } emulator ? [DefaultTheme, .. emulator.Themes] : [];
        SelectedTheme = Themes.FirstOrDefault(theme => string.Equals(theme, _storedTheme, StringComparison.OrdinalIgnoreCase))
            ?? Themes.FirstOrDefault();
    }

    [RelayCommand]
    private async Task ChooseFontAsync() => Font = await _chooseFont(Font ?? _dialogFont) ?? Font;

    [RelayCommand]
    private void ResetFont() => Font = null;
}
