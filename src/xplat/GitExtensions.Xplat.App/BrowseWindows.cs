using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using GitCommands;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Platform;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The browse windows of the process, most recently active first. On macOS the system keeps one instance of the app, so
///  "New Window", a folder from Finder or the Dock and upstream's "new instance" items open browse windows here
///  (<see cref="BrowseWindowsViewModel"/>); on the other OSes "new instance" starts the app again, as upstream does.
/// </summary>
/// <remarks>
///  Upstream's plugins are one instance each, shared by every window, and some keep the last host that registered them
///  (BackgroundFetch, GitHub3). So the plugins are registered with one window at a time: the one last active, as upstream
///  has one browse window per process.
/// </remarks>
public static class BrowseWindows
{
    // How far a new window moves from the active one, as macOS cascades its windows.
    private const int CascadeOffset = 28;

    private static readonly List<MainWindow> _windows = [];

    // Windows that have closed: an activation can still arrive after Closed, which must not bring one back to the list.
    private static readonly ConditionalWeakTable<MainWindow, object> _closed = [];
    private static MainWindow? _pluginOwner;
    private static bool _tracksOwnedWindows;

    /// <summary>
    ///  The browse windows' rules: what the menu bar, the Dock and Finder ask for.
    /// </summary>
    public static BrowseWindowsViewModel ViewModel { get; } = new(new Host());

    /// <summary>
    ///  Counts the changes of the recent repositories by any window, so a window reads the list again only when another
    ///  window changed it (reading it reads each repository's branch with git).
    /// </summary>
    public static int RecentVersion { get; private set; }

    /// <summary>
    ///  True when "new instance" opens a window of this process (macOS, the app's browse mode); otherwise it starts the app
    ///  again.
    /// </summary>
    public static bool InProcess { get; set; }

    /// <summary>
    ///  The git the app found at start, for the windows opened later.
    /// </summary>
    public static GitDiscoveryResult? Git { get; set; }

    /// <summary>
    ///  The Dock icon's menu on macOS: New Window and the recent repositories (<see cref="ShowDockMenu"/>).
    /// </summary>
    public static NativeMenu DockMenu { get; } = new();

    /// <summary>
    ///  ⌥⌘N: ⌘N and ⇧⌘N are upstream's "Go to child" and "Add notes" there (decided with the user 2026-12-10).
    /// </summary>
    public static KeyGesture NewWindowGesture { get; } = new(Key.N, KeyModifiers.Meta | KeyModifiers.Alt);

    /// <summary>
    ///  The open browse windows that show, most recently active first.
    /// </summary>
    public static IReadOnlyList<MainWindow> Open => [.. _windows.Where(window => window.IsVisible)];

    /// <summary>
    ///  Whether a browse window shows: macOS asks for a new one when the Dock icon is clicked without one.
    /// </summary>
    public static bool AnyVisible => Open.Count > 0;

    /// <summary>
    ///  Takes in a browse window as it is created: it opens a little below and right of the active one, joins the list
    ///  when it opens (a window never shown is not one the user can go to) and leaves it when it closes.
    /// </summary>
    public static void Add(MainWindow window)
    {
        TrackOwnedWindows();
        if (Open.FirstOrDefault() is { } active)
        {
            int offset = (int)Math.Round(CascadeOffset * active.DesktopScaling);
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = active.Position + new PixelPoint(offset, offset);
        }

        // The window reads the recent list as it opens.
        window.RecentVersionSeen = RecentVersion;
        window.Opened += (_, _) =>
        {
            if (!_windows.Contains(window) && !_closed.TryGetValue(window, out _))
            {
                _windows.Add(window);
            }
        };
        window.Activated += (_, _) => OnActivated(window);
        window.Closed += (_, _) => OnClosed(window);
    }

    /// <summary>
    ///  Opens <paramref name="repositoryPath"/> as upstream's "new instance" items do: a window of this process on macOS,
    ///  else the app started again.
    /// </summary>
    public static void OpenInNewInstance(IProcessLauncher launcher, string repositoryPath)
    {
        if (InProcess)
        {
            ViewModel.OpenInNewWindow(repositoryPath);
        }
        else
        {
            NewInstanceCommand.Start(launcher, repositoryPath);
        }
    }

    /// <summary>
    ///  Upstream's <c>StartFileHistoryDialog</c>: the history of <paramref name="file"/> on <paramref name="revision"/> in a
    ///  browse window filtered by the file, the app started again but on macOS, or with the setting off in
    ///  <paramref name="newWindow"/>'s file history window.
    /// </summary>
    /// <param name="newWindow">Makes the file history window on a commit, or on the first one for null.</param>
    public static void ShowFileHistory(Window owner, IAppPreferences preferences, IProcessLauncher launcher,
        string repositoryPath, string file, string? revision, Func<string?, FileHistoryWindow> newWindow)
    {
        if (!preferences.UseBrowseForFileHistory)
        {
            newWindow(revision is null || ArtificialCommits.IsArtificial(revision) ? null : revision).Show(owner);
        }
        else if (InProcess)
        {
            new MainWindow(Git)
            {
                StartRepository = repositoryPath,
                StartFilters = new BrowseFilters("", file, revision, FirstCommit: null, FileHistoryMode: true),
                IsAdditional = true,
            }.Show();
        }
        else
        {
            NewInstanceCommand.Start(launcher, repositoryPath,
                NewInstanceCommand.FileHistoryArguments(repositoryPath, file, revision));
        }
    }

    /// <summary>
    ///  True when <paramref name="window"/> may register the plugins: it holds them, or no window does (it takes them).
    /// </summary>
    public static bool ClaimPlugins(MainWindow window)
    {
        _pluginOwner ??= window;
        return _pluginOwner == window;
    }

    /// <summary>
    ///  Ends the app, closing every window (upstream's Exit, which ended the app of its one browse window).
    /// </summary>
    public static void Quit()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.TryShutdown();
        }
    }

    /// <summary>
    ///  Notes that <paramref name="window"/> changed the recent repositories, which the other windows read again when they
    ///  become active.
    /// </summary>
    public static void RecentChanged(MainWindow window)
    {
        RecentVersion++;
        window.RecentVersionSeen = RecentVersion;
    }

    /// <summary>
    ///  Shows the recent repositories in the Dock menu, after New Window.
    /// </summary>
    public static void ShowDockMenu(IReadOnlyList<RepositoryEntry> recent)
    {
        DockMenu.Items.Clear();
        foreach (NativeMenuItemBase item in NativeMenuEntries.Items(
                     ViewModel.DockMenu(recent, AppServices.Preferences.RecentRepositoryMenu.Splitter())))
        {
            DockMenu.Items.Add(item);
        }
    }

    private static void OnActivated(MainWindow window)
    {
        if (_closed.TryGetValue(window, out _))
        {
            return;
        }

        _windows.Remove(window);
        _windows.Insert(0, window);
        if (_pluginOwner != window)
        {
            MainWindow? previous = _pluginOwner;
            _pluginOwner = window;
            previous?.ReleasePlugins();
            window.TakePlugins();
        }

        // Another window opened a repository since this one read the list.
        if (window.RecentVersionSeen != RecentVersion)
        {
            window.RecentVersionSeen = RecentVersion;
            window.ReloadRecentRepositories();
        }
    }

    // A window a browse window owns (its commit window, a dialog) counts as that browse window when it becomes active: the
    // commit window raises the plugins' commit events of its browse window.
    private static void TrackOwnedWindows()
    {
        if (_tracksOwnedWindows)
        {
            return;
        }

        _tracksOwnedWindows = true;
        Window.WindowOpenedEvent.AddClassHandler(typeof(Window), (sender, _) =>
        {
            if (sender is Window owned and not MainWindow)
            {
                owned.Activated += (_, _) =>
                {
                    if (OwnerOf(owned) is { } owner)
                    {
                        OnActivated(owner);
                    }
                };
            }
        }, RoutingStrategies.Direct, handledEventsToo: true);
    }

    private static MainWindow? OwnerOf(Window window)
    {
        for (WindowBase? owner = window.Owner; owner is not null; owner = (owner as Window)?.Owner)
        {
            if (owner is MainWindow browse)
            {
                return browse;
            }
        }

        return null;
    }

    private static void OnClosed(MainWindow window)
    {
        _closed.AddOrUpdate(window, new object());
        _windows.Remove(window);
        if (_pluginOwner == window)
        {
            // Unregistered here, before the next window registers them: the window's own Closed handler runs after this
            // one, and a plugin that keeps one host (BackgroundFetch) would forget the next window's. The next active
            // window takes them now, not at its activation, which a window behind the closed one may not get at once.
            window.ReleasePlugins();
            _pluginOwner = Open.FirstOrDefault();
            _pluginOwner?.TakePlugins();
        }
    }

    // Opened is raised while the window shows, so onOpened is subscribed before Show.
    private static void NewWindow(string? repositoryPath, Action<MainWindow>? onOpened = null)
    {
        MainWindow window = new(Git) { StartRepository = repositoryPath, IsAdditional = true };
        if (onOpened is not null)
        {
            // After the window's own opening work: a dialog shown from Opened itself did not appear (macOS, 2026-12-10).
            window.Opened += (_, _) => Dispatcher.UIThread.Post(() => onOpened(window), DispatcherPriority.Background);
        }

        window.Show();
    }

    private static void Activate(MainWindow window)
    {
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
    }

    private sealed class Host : IBrowseWindows
    {
        // The indexes are those of Open, the windows that show.
        public IReadOnlyList<string?> OpenRepositories => [.. Open.Select(window => window.ShownRepository)];

        public void Activate(int index) => BrowseWindows.Activate(Open[index]);

        public void OpenIn(int index, string repositoryPath)
        {
            MainWindow window = Open[index];
            window.OpenRepository(repositoryPath);
            BrowseWindows.Activate(window);
        }

        public void OpenNew(string? repositoryPath) => NewWindow(repositoryPath);

        public void WithWindow(Action<BrowseToolbarViewModel> action)
        {
            if (Open.FirstOrDefault() is { } window)
            {
                BrowseWindows.Activate(window);
                action(window.Toolbar);
                return;
            }

            NewWindow(null, opened => action(opened.Toolbar));
        }
    }
}
