using Avalonia.Controls;
using Avalonia.Media;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The font dialog of the settings' Fonts page, bound to <see cref="FontViewModel"/>; it closes with the font chosen, or
///  null. Avalonia has none, and WinForms' is Windows' own.
/// </summary>
public partial class FontWindow : Window
{
    /// <summary>
    ///  The design-time constructor (<see cref="DesignTime"/>): the window's XAML only.
    /// </summary>
    [Obsolete(DesignTime.ConstructorOnly)]
    public FontWindow() => InitializeComponent();

    public FontWindow(FontSetting font)
    {
        ViewModel = new FontViewModel(new WindowDialogHost(this),
        [
            .. FontManager.Current.SystemFonts.Select(family => family.Name).Distinct()
                .Order(StringComparer.CurrentCultureIgnoreCase),
        ], font);
        DataContext = ViewModel;
        InitializeComponent();
        Opened += (_, _) =>
        {
            FamilyList.ScrollIntoView(FamilyList.SelectedIndex);
            FamilyList.Focus();
        };
    }

    public FontViewModel ViewModel { get; } = null!;
}
