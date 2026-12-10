using CommunityToolkit.Mvvm.Input;
using GitCommands;
using GitCommands.UserRepositoryHistory;
using GitExtensions.Xplat.Core.Presentation;

namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  What <see cref="BrowseWindowsViewModel"/> asks of the app's browse windows: the app implements it over its open
///  windows, tests substitute it.
/// </summary>
public interface IBrowseWindows
{
    /// <summary>
    ///  The repository each open browse window shows, null for the dashboard, the most recently active window first.
    /// </summary>
    IReadOnlyList<string?> OpenRepositories { get; }

    /// <summary>
    ///  Brings the window at <paramref name="index"/> of <see cref="OpenRepositories"/> to the front.
    /// </summary>
    void Activate(int index);

    /// <summary>
    ///  Opens <paramref name="repositoryPath"/> in the window at <paramref name="index"/> and brings it to the front.
    /// </summary>
    void OpenIn(int index, string repositoryPath);

    /// <summary>
    ///  Opens a new browse window on <paramref name="repositoryPath"/>, or on the dashboard when null.
    /// </summary>
    void OpenNew(string? repositoryPath);

    /// <summary>
    ///  Runs <paramref name="action"/> on the most recently active browse window, or on a new one once it has opened when
    ///  no window is open.
    /// </summary>
    void WithWindow(Action<BrowseToolbarViewModel> action);
}

/// <summary>
///  Where a repository asked for from outside a window opens.
/// </summary>
public enum BrowseWindowRoute
{
    /// <summary>
    ///  A window already shows the repository: it comes to the front.
    /// </summary>
    Activate,

    /// <summary>
    ///  A window shows the dashboard: the repository opens there.
    /// </summary>
    Reuse,

    /// <summary>
    ///  A new window opens on the repository.
    /// </summary>
    OpenNew,
}

/// <summary>
///  The browse windows of one process (macOS, where the system keeps one instance of the app): "New Window", a folder
///  from Finder or the Dock, upstream's "new instance" items, the Dock menu, and the application menu's items with no
///  window open. Holds no UI types.
/// </summary>
public sealed partial class BrowseWindowsViewModel
{
    public const string NewWindowText = "New Window";

    private readonly IBrowseWindows _windows;
    private readonly Func<string, string> _repositoryRoot;

    /// <param name="repositoryRoot">The working directory a folder belongs to, so a subfolder Finder sends finds the window
    ///  of its repository; upstream's <see cref="GitModule.TryFindGitWorkingDir"/> when null.</param>
    public BrowseWindowsViewModel(IBrowseWindows windows, Func<string, string>? repositoryRoot = null)
    {
        _windows = windows;
        _repositoryRoot = repositoryRoot ?? (path => GitModule.TryFindGitWorkingDir(path) ?? path);
    }

    /// <summary>
    ///  Where <paramref name="repositoryPath"/> opens, among windows showing <paramref name="openRepositories"/> (most
    ///  recently active first): the window that shows it, else with <paramref name="reuseDashboard"/> the most recently
    ///  active window on the dashboard, else a new window. Index is the window's in the list, -1 for a new one.
    /// </summary>
    public static (BrowseWindowRoute Route, int Index) Route(IReadOnlyList<string?> openRepositories, string repositoryPath,
        bool reuseDashboard)
    {
        for (int index = 0; index < openRepositories.Count; index++)
        {
            if (openRepositories[index] is { } open && RecentRepositoryPaths.Same(open, repositoryPath))
            {
                return (BrowseWindowRoute.Activate, index);
            }
        }

        if (reuseDashboard)
        {
            for (int index = 0; index < openRepositories.Count; index++)
            {
                if (openRepositories[index] is null)
                {
                    return (BrowseWindowRoute.Reuse, index);
                }
            }
        }

        return (BrowseWindowRoute.OpenNew, -1);
    }

    /// <summary>
    ///  Opens a folder sent from Finder or dropped on the Dock icon: its repository's window, a window on the dashboard,
    ///  or a new window. The window shown is never replaced.
    /// </summary>
    [RelayCommand]
    public void OpenRepository(string path) => Open(path, reuseDashboard: true);

    /// <summary>
    ///  Upstream's "new instance" items: the repository's window if one shows it, else a new window.
    /// </summary>
    public void OpenInNewWindow(string path) => Open(path, reuseDashboard: false);

    /// <summary>
    ///  A new browse window on the dashboard.
    /// </summary>
    [RelayCommand]
    private void NewWindow() => _windows.OpenNew(null);

    /// <summary>
    ///  The application menu's About, in the most recently active window, or a new one with none open.
    /// </summary>
    [RelayCommand]
    private void About() => _windows.WithWindow(toolbar => toolbar.AboutCommand.Execute(null));

    /// <summary>
    ///  The application menu's Settings, as <see cref="About"/>.
    /// </summary>
    [RelayCommand]
    private void Settings() => _windows.WithWindow(toolbar => toolbar.OpenSettingsCommand.Execute(null));

    /// <summary>
    ///  The Dock menu: New Window, then the recent repositories by their Start menu caption, upstream's top ones first.
    /// </summary>
    /// <param name="recent">The recent repositories, newest first.</param>
    /// <param name="splitter">The Start menu's shortening settings; upstream's when null.</param>
    public IReadOnlyList<MenuEntry> DockMenu(IReadOnlyList<RepositoryEntry> recent, RecentRepoSplitter? splitter = null)
    {
        List<MenuEntry> entries = [NewWindowEntry()];
        (IReadOnlyList<RepositoryMenuEntry> top, IReadOnlyList<RepositoryMenuEntry> others) =
            RepositoryMenus.Recent(recent, splitter);
        if (top.Count + others.Count > 0)
        {
            entries.Add(MenuEntry.Separator());
            entries.AddRange(top.Concat(others).Select(entry => new MenuEntry(entry.Caption, OpenRepositoryCommand, entry.Path)
            {
                Tip = entry.Path,
            }));
        }

        return entries;
    }

    /// <summary>
    ///  The New Window item, with <paramref name="gesture"/> as its key (the menu bar's; the Dock menu shows none).
    /// </summary>
    public MenuEntry NewWindowEntry(object? gesture = null) => new(NewWindowText, NewWindowCommand) { Gesture = gesture };

    private void Open(string path, bool reuseDashboard)
    {
        string root = _repositoryRoot(path);
        (BrowseWindowRoute route, int index) = Route(_windows.OpenRepositories, root, reuseDashboard);
        switch (route)
        {
            case BrowseWindowRoute.Activate:
                _windows.Activate(index);
                break;
            case BrowseWindowRoute.Reuse:
                _windows.OpenIn(index, path);
                break;
            default:
                _windows.OpenNew(path);
                break;
        }
    }
}
