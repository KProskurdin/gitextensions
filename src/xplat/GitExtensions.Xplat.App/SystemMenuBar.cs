using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using GitExtensions.Xplat.Core.Presentation;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The macOS menu bar's copy of a window's menu (<c>PLAN.md</c> section 9, question 15): the window's <see cref="Menu"/>
///  stays the one definition, which the tests drive. Each submenu is built again from it whenever macOS opens or updates
///  it, so items filled in code, commands' enabled state and check marks are the window menu's; a click runs the window
///  menu's item.
/// </summary>
public static class SystemMenuBar
{
    private static readonly ConditionalWeakTable<NativeMenu, MenuItem> _sources = [];

    // Items only the menu bar has, before the copied ones (New Window in the first menu, upstream's Start).
    private static readonly ConditionalWeakTable<NativeMenu, IReadOnlyList<MenuEntry>> _leading = [];

    /// <summary>
    ///  Shows <paramref name="menu"/> in the system menu bar while <paramref name="window"/> is active, and hides the
    ///  window's own menu once the platform shows it there (macOS; never in the headless tests or on other OSes).
    /// </summary>
    /// <param name="leading">Items of the menu bar's first menu only, above the copied items: the window's menu keeps
    ///  upstream's items (<c>MainMenuParityTests</c>).</param>
    public static void Show(Window window, Menu menu, IReadOnlyList<MenuEntry>? leading = null)
    {
        NativeMenu.SetMenu(window, Mirror(menu, leading));
        menu.IsVisible = !NativeMenu.GetIsNativeMenuExported(window);
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == NativeMenu.IsNativeMenuExportedProperty)
            {
                menu.IsVisible = !NativeMenu.GetIsNativeMenuExported(window);
            }
        };
    }

    /// <summary>
    ///  The native menu for <paramref name="menu"/>: one item per top level item, each opening a copy of its submenu, the
    ///  first one after <paramref name="leading"/>.
    /// </summary>
    public static NativeMenu Mirror(Menu menu, IReadOnlyList<MenuEntry>? leading = null)
    {
        NativeMenu bar = new();
        foreach (MenuItem item in menu.Items.OfType<MenuItem>())
        {
            IReadOnlyList<MenuEntry>? first = bar.Items.Count == 0 ? leading : null;
            bar.Add(Top(item, first));
            Follow(item, bar, bar.Items.Count - 1, first);
        }

        return bar;
    }

    /// <summary>
    ///  What macOS's opening of a copied submenu does: the window menu's item hears that its submenu opens, and the copy
    ///  is built again from its items. Nothing for a menu that is not a copy.
    /// </summary>
    /// <param name="showsKeys">Whether the items show their keys: only while the menu is open (<see cref="Close"/>).</param>
    public static void Open(NativeMenu menu, bool showsKeys = false)
    {
        if (_sources.TryGetValue(menu, out MenuItem? source))
        {
            Fill(menu, source, raiseOpened: true, showsKeys);
        }
    }

    /// <summary>
    ///  What macOS's closing of a copied submenu does: its items lose their keys again. With a key macOS would run the item
    ///  itself, before the window sees the key: a list's Cmd+C would then also be taken from a text box.
    /// </summary>
    public static void Close(NativeMenu menu)
    {
        if (!_sources.TryGetValue(menu, out _))
        {
            return;
        }

        IEnumerable<NativeMenuItem> own = _leading.TryGetValue(menu, out IReadOnlyList<MenuEntry>? leading)
            ? menu.Items.OfType<NativeMenuItem>().Skip(leading.Count(entry => entry.IsVisible && !entry.IsSeparator))
            : menu.Items.OfType<NativeMenuItem>();
        foreach (NativeMenuItem item in own)
        {
            item.Gesture = null;
        }
    }

    /// <summary>
    ///  A menu item's text without its access keys: macOS menus have none, and "__" is a literal underscore. A header
    ///  made of controls gives the texts it shows (a native menu item has only a string).
    /// </summary>
    public static string Text(object? header) => header switch
    {
        AccessText access => WithoutAccessKeys(access.Text),
        TextBlock block => block.Text ?? "",
        Panel panel => PanelText(panel),
        Control => "",
        _ => WithoutAccessKeys(header?.ToString()),
    };

    // A header laid out in a panel (the repository items): its texts, then the text docked on the right (upstream's
    // shortcut text, the repository's branch) in parentheses, as a macOS menu item has no second column.
    private static string PanelText(Panel panel)
    {
        string main = JoinTexts(panel.Children.Where(child => DockPanel.GetDock(child) != Dock.Right));
        string right = JoinTexts(panel.Children.Where(child => DockPanel.GetDock(child) == Dock.Right));
        return right.Length == 0 ? main : $"{main} ({right})";
    }

    private static string JoinTexts(IEnumerable<Control> controls)
        => string.Join(' ', controls.Select(Text).Where(text => text.Length > 0));

    private static string WithoutAccessKeys(string? text)
    {
        text ??= "";
        StringBuilder result = new(text.Length);
        for (int index = 0; index < text.Length; index++)
        {
            if (text[index] == '_' && index + 1 < text.Length)
            {
                index++;
            }

            result.Append(text[index]);
        }

        return result.ToString();
    }

    // The top level items change with the window (the dashboard's menu replaces the repository's, a plugin names the
    // repository hosts menu), so they follow it.
    private static void Follow(MenuItem source, NativeMenu bar, int index, IReadOnlyList<MenuEntry>? leading)
        => source.PropertyChanged += (_, e) =>
        {
            NativeMenuItem target = (NativeMenuItem)bar.Items[index];
            if (e.Property == Visual.IsVisibleProperty)
            {
                target.IsVisible = source.IsVisible;
            }
            else if (e.Property == MenuItem.IsEnabledProperty)
            {
                target.IsEnabled = source.IsEnabled;
            }
            else if (e.Property == MenuItem.HeaderProperty)
            {
                // A new item, not a new text: the menu bar shows the submenu's title, which Avalonia sets only when it makes
                // the submenu, and its exporter throws when an item it knows gets another submenu.
                bar.Items.RemoveAt(index);
                bar.Items.Insert(index, Top(source, leading));
            }
        };

    private static NativeMenuItem Top(MenuItem source, IReadOnlyList<MenuEntry>? leading)
        => new(Text(source.Header))
        {
            Menu = Submenu(source, leading),
            IsVisible = source.IsVisible,
            IsEnabled = source.IsEnabled,
        };

    private static NativeMenu Submenu(MenuItem source, IReadOnlyList<MenuEntry>? leading = null)
    {
        NativeMenu menu = new();
        _sources.Add(menu, source);
        if (leading is { Count: > 0 })
        {
            _leading.Add(menu, leading);
        }

        // Opening when the user opens it; NeedsUpdate also before macOS looks for a key's item.
        menu.Opening += (_, _) => Open(menu, showsKeys: true);
        menu.Closed += (_, _) => Close(menu);
        menu.NeedsUpdate += (_, _) => Open(menu);
        Fill(menu, source, raiseOpened: false, showsKeys: false);
        return menu;
    }

    // The window menu's own opening event comes first, as some submenus refresh their items on it (the View menu).
    private static void Fill(NativeMenu menu, MenuItem source, bool raiseOpened, bool showsKeys)
    {
        if (raiseOpened)
        {
            source.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, source));
        }

        menu.Items.Clear();
        if (_leading.TryGetValue(menu, out IReadOnlyList<MenuEntry>? leading))
        {
            foreach (NativeMenuItemBase item in NativeMenuEntries.Items(leading))
            {
                menu.Add(item);
            }

            menu.Add(new NativeMenuItemSeparator());
        }

        foreach (object? child in source.Items)
        {
            switch (child)
            {
                case Separator:
                    menu.Add(new NativeMenuItemSeparator());
                    break;
                case MenuItem item:
                    menu.Add(Item(item, showsKeys));
                    break;
            }
        }
    }

    private static NativeMenuItem Item(MenuItem source, bool showsKeys)
    {
        NativeMenuItem item = new(Text(source.Header))
        {
            IsVisible = source.IsVisible,
            IsEnabled = source.IsEnabled
                        && (source.Command is not { } command || command.CanExecute(source.CommandParameter)),
            ToggleType = source.ToggleType,
            IsChecked = source.IsChecked,
            ToolTip = ToolTip.GetTip(source) as string,
            Gesture = showsKeys ? source.InputGesture : null,
        };
        if (source.ItemCount > 0)
        {
            item.Menu = Submenu(source);
        }
        else
        {
            item.Click += (_, _) => Click(source);
        }

        return item;
    }

    // As a click on the window menu's item: its click handlers, and its command when its own click handling did not run
    // it (an item of a submenu that never opened is not in a visual tree).
    private static void Click(MenuItem source)
    {
        RoutedEventArgs args = new(MenuItem.ClickEvent, source);
        source.RaiseEvent(args);
        if (!args.Handled && source.Command is ICommand command && command.CanExecute(source.CommandParameter))
        {
            command.Execute(source.CommandParameter);
        }
    }
}
