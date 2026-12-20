using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using GitExtensions.Xplat.Core.Platform;
using GitExtensions.Xplat.Core.Repository;

namespace GitExtensions.Xplat.App;

/// <summary>
///  What only macOS asks of an app: the application menu, the Dock menu, folders that arrive as events from Finder and the
///  Dock, not on the command line, and a click on the Dock icon with no window open. The app keeps running with no window
///  open, as Mac apps do (decided with the user 2026-12-10); the browse windows are <see cref="BrowseWindows"/>.
/// </summary>
public partial class App
{
    private const string AboutText = "About Git Extensions";
    private const string SettingsText = "Settings...";

    /// <summary>
    ///  The Dock's icon on macOS: the largest logo, from which the bundle's .icns is made too (publish-app.sh).
    /// </summary>
    public const string DockIconAsset = "avares://GitExtensions/Assets/git-extensions-logo-512px.png";

    /// <summary>
    ///  The application menu's own items, before the ones macOS adds (Services, Hide, Quit): the browse window's About and
    ///  Settings commands.
    /// </summary>
    public static NativeMenu ApplicationMenu(KeyGesture? settingsGesture, ICommand about, ICommand settings)
        => new()
        {
            new NativeMenuItem(AboutText) { Command = about },
            new NativeMenuItemSeparator(),
            new NativeMenuItem(SettingsText) { Gesture = settingsGesture, Command = settings },
        };

    /// <summary>
    ///  Shows the logo in the Dock on macOS outside a bundle, where the windows' icon (the style in App.axaml) does nothing;
    ///  see <see cref="MacApplicationIcon"/>. Every mode of the app, as git's editor and password prompt are in the Dock
    ///  too. A bundle keeps its .icns: macOS draws that on its own tile, and a picture set here replaced it while the app
    ///  ran, so the Dock showed one icon pinned and another running. Outside a bundle the logo goes on the same tile
    ///  (<see cref="DockIconPicture"/>): alone it has no margin and filled the whole Dock tile.
    /// </summary>
    public static void ShowMacOSDockIcon()
    {
        if (!OperatingSystem.IsMacOS() || AppBundle.Current is not null)
        {
            return;
        }

        // Drawing the tile takes about 150 ms, so it is done away from the first window; macOS takes the picture on the
        // main thread.
        _ = Task.Run(() =>
        {
            try
            {
                using Stream logo = AssetLoader.Open(new Uri(DockIconAsset));
                byte[] picture = DockPicture(logo);
                Dispatcher.UIThread.Post(() =>
                {
                    if (!MacApplicationIcon.Set(picture))
                    {
                        Trace.WriteLine("macOS could not read the Dock icon.");
                    }
                });
            }
            catch (Exception exception)
            {
                Trace.WriteLine($"The Dock icon could not be drawn: {exception.Message}");
            }
        });
    }

    /// <summary>
    ///  The PNG of <paramref name="logo"/> on macOS' tile (<see cref="DockIconPicture"/>); the logo as it is when its pixels
    ///  are not 32 bits.
    /// </summary>
    public static byte[] DockPicture(Stream logo)
    {
        using MemoryStream original = new();
        logo.CopyTo(original);
        original.Position = 0;
        using Bitmap bitmap = new(original);
        if (bitmap.Format is not { BitsPerPixel: 32 } format || bitmap.PixelSize.Width != bitmap.PixelSize.Height)
        {
            return original.ToArray();
        }

        AlphaFormat alphaFormat = bitmap.AlphaFormat ?? AlphaFormat.Premul;
        byte[] pixels = DockIconPicture.Compose(WorktreeBadge.Pixels(bitmap), bitmap.PixelSize.Width,
            premultiplied: alphaFormat != AlphaFormat.Unpremul);
        GCHandle pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using Bitmap picture = new(format, alphaFormat, pinned.AddrOfPinnedObject(),
                new PixelSize(DockIconPicture.Size, DockIconPicture.Size), bitmap.Dpi,
                DockIconPicture.Size * DockIconPicture.BytesPerPixel);
            using MemoryStream png = new();
            picture.Save(png, PngBitmapEncoderOptions.Default);
            return png.ToArray();
        }
        finally
        {
            pinned.Free();
        }
    }

    // The application and Dock menus are read when the platform starts, which is before OnFrameworkInitializationCompleted:
    // a menu set there was never shown (Avalonia's "About Avalonia" menu stayed, seen 2026-12-10), and items added later
    // come after Quit. So the menus are attached here with their items, About and Settings hidden until the browse mode
    // shows them (SetUpMacOS): the password prompt and git's editor have no browse window to show them in.
    private void AttachMacOSMenus()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        BrowseWindowsViewModel windows = BrowseWindows.ViewModel;
        NativeMenu menu = ApplicationMenu(settingsGesture: null, windows.AboutCommand, windows.SettingsCommand);
        foreach (NativeMenuItem item in menu.Items.OfType<NativeMenuItem>())
        {
            item.IsVisible = false;
        }

        NativeMenu.SetMenu(this, menu);
        NativeDock.SetMenu(this, BrowseWindows.DockMenu);
    }

    private void SetUpMacOS(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (!OperatingSystem.IsMacOS() || desktop.MainWindow is not MainWindow)
        {
            return;
        }

        // Quit (Cmd+Q) still ends the app; closing the last window no longer does. Not for a screenshot or benchmark run,
        // which ends by closing its window.
        if (Screenshot.RequestedFile is null &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable(MainWindow.BenchmarkEnvironmentVariable)))
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }

        // About and Settings go to the active browse window, or to a new one when none is open (BrowseWindowsViewModel).
        // Settings takes its key now that the window has read the hotkeys.
        BrowseWindowsViewModel windows = BrowseWindows.ViewModel;
        if (NativeMenu.GetMenu(this) is { } applicationMenu)
        {
            foreach (NativeMenuItem item in applicationMenu.Items.OfType<NativeMenuItem>())
            {
                item.IsVisible = true;
                if (item.Header == SettingsText)
                {
                    item.Gesture = Hotkeys.GestureFor(BrowseCommand.Settings);
                }
            }
        }

        BrowseWindows.ShowDockMenu([]);

        if (this.TryGetFeature<IActivatableLifetime>() is { } activatable)
        {
            activatable.Activated += (_, e) =>
            {
                if (e is FileActivatedEventArgs { Files: { } files })
                {
                    // Each folder goes to its repository's window, a window on the dashboard, or a new one.
                    foreach (string path in files.Select(file => file.TryGetLocalPath()).OfType<string>())
                    {
                        windows.OpenRepository(OpenedItem.Folder(path, Directory.Exists));
                    }
                }
                else if (e.Kind == ActivationKind.Reopen && !BrowseWindows.AnyVisible)
                {
                    windows.NewWindowCommand.Execute(null);
                }
            };
        }
    }
}
