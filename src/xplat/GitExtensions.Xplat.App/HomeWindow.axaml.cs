using Avalonia.Controls;
using GitCommands;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>FormFixHome</c>, which changes HOME, bound to <see cref="HomeViewModel"/>; Windows only, as upstream's check
///  of HOME.
/// </summary>
public partial class HomeWindow : Window
{
    /// <summary>
    ///  The design-time constructor (<see cref="DesignTime"/>): the window's XAML only.
    /// </summary>
    [Obsolete(DesignTime.ConstructorOnly)]
    public HomeWindow() => InitializeComponent();

    /// <param name="preferences">The settings the choice is stored in.</param>
    /// <param name="lookup">What the search for a global git config reads.</param>
    /// <param name="pickFolder">The settings window's folder picker.</param>
    public HomeWindow(IAppPreferences preferences, HomeLookup lookup, Func<string, Task<string?>> pickFolder)
    {
        ViewModel = new HomeViewModel(new WindowDialogHost(this), preferences, lookup, pickFolder,
            EnvironmentConfiguration.SetEnvironmentVariables, EnvironmentConfiguration.GetDefaultHomeDir);
        DataContext = ViewModel;
        InitializeComponent();
        Opened += (_, _) => UiActions.Run(ViewModel.LocateAsync, ex => _ = new ErrorWindow(ex.Message).ShowDialog(this));
    }

    public HomeViewModel ViewModel { get; } = null!;
}
