using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitExtensions.Xplat.Core.Presentation;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  Upstream's <c>FormFixHome</c> (Windows only): where HOME points. It opens with the stored choice, then chooses the first
///  folder with a global git config and says so; OK checks the choice and stores it at once, not with the settings.
/// </summary>
/// <param name="host">The dialog.</param>
/// <param name="preferences">The settings the choice is stored in.</param>
/// <param name="lookup">What the search for a global git config reads.</param>
/// <param name="pickFolder">The folder chosen in a picker with a title, or null.</param>
/// <param name="setEnvironment">Puts HOME as the settings say for the next git.</param>
/// <param name="defaultHome">Upstream's default for HOME.</param>
public sealed partial class HomeViewModel(
    IDialogHost host,
    IAppPreferences preferences,
    HomeLookup lookup,
    Func<string, Task<string?>> pickFolder,
    Action setEnvironment,
    Func<string?> defaultHome) : ObservableObject
{
    /// <summary>
    ///  Upstream's <c>label51</c>.
    /// </summary>
    public static string Explanation { get; } =
        """
        The global config file located in the location stored environment variable %HOME%.
        By default %HOME% will be set to %HOMEDRIVE%%HOMEPATH% if empty.
        Change the default behaviour only if you experience problems.
        """;

    // Upstream's form, whose texts these are.
    private const string Category = "FormFixHome";
    private const string PickerTitle = "HOME";
    private const string ProfileVariable = "USERPROFILE";

    public string DefaultText { get; } = $"{host.Translate("_Use default for HOME")} ({defaultHome()})";

    public string UserProfileText { get; } =
        $"{host.Translate("_Set HOME to USERPROFILE")} ({lookup.Variable(ProfileVariable)})";

    [ObservableProperty]
    public partial HomeChoice Choice { get; set; } =
        HomeSettings.ChoiceOf(preferences.CustomHomeDir, preferences.UserProfileHomeDir);

    [ObservableProperty]
    public partial string? OtherFolder { get; set; } = preferences.CustomHomeDir;

    /// <summary>
    ///  Upstream's search as the form opens: the first folder with a global git config is chosen, and a message says so.
    /// </summary>
    public async Task LocateAsync()
    {
        if (HomeSettings.Locate(lookup) is not { } found)
        {
            return;
        }

        (string name, string english) = found.Message;
        await host.ShowMessageAsync(string.Format(host.Translate(Category, name, english), found.Folder),
            host.Translate("Information"), MessageBoxIcon.Information);
        Choice = found.Choice;
        if (found.Choice == HomeChoice.Other)
        {
            OtherFolder = found.Folder;
        }
    }

    // As upstream, the folder picked does not choose "Other".
    [RelayCommand]
    private async Task BrowseAsync() => OtherFolder = await pickFolder(PickerTitle) ?? OtherFolder;

    [RelayCommand]
    private async Task OkAsync()
    {
        string other = OtherFolder?.Trim() ?? "";
        string? home = Choice switch
        {
            HomeChoice.Other => other,
            HomeChoice.UserProfile => lookup.Variable(ProfileVariable),
            _ => defaultHome(),
        };
        if (HomeSettings.Validate(Choice, other, home, lookup.DirectoryExists) is { } problem)
        {
            await host.ShowMessageAsync(problem, host.Translate("Error"));
            return;
        }

        preferences.CustomHomeDir = Choice == HomeChoice.Other ? other : "";
        preferences.UserProfileHomeDir = Choice == HomeChoice.UserProfile;
        preferences.Save();
        setEnvironment();
        host.Close(true);
    }
}
