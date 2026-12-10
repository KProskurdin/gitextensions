using Avalonia.Controls;
using Avalonia.Input;
using GitExtensions.Xplat.Core.Presentation;

namespace GitExtensions.Xplat.App;

/// <summary>
///  A view model's <see cref="MenuEntry"/> list as macOS menu items (the Dock menu, the menu bar's New Window), as
///  <c>MenuEntries.Fill</c> makes window menu items of it.
/// </summary>
public static class NativeMenuEntries
{
    /// <summary>
    ///  The native items of <paramref name="entries"/>: their texts without access keys, commands, keys, tips and
    ///  submenus.
    /// </summary>
    public static IReadOnlyList<NativeMenuItemBase> Items(IEnumerable<MenuEntry> entries)
        => [.. entries.Where(entry => entry.IsVisible).Select(Item)];

    private static NativeMenuItemBase Item(MenuEntry entry)
    {
        if (entry.IsSeparator)
        {
            return new NativeMenuItemSeparator();
        }

        NativeMenuItem item = new(entry.HasAccessKey ? SystemMenuBar.Text(entry.Text) : entry.Text)
        {
            Command = entry.Command,
            CommandParameter = entry.CommandParameter,
            Gesture = entry.Gesture as KeyGesture,
            ToolTip = entry.Tip,
            IsEnabled = entry.IsEnabled,
        };
        if (entry.Children.Count > 0)
        {
            NativeMenu submenu = new();
            foreach (NativeMenuItemBase child in Items(entry.Children))
            {
                submenu.Add(child);
            }

            item.Menu = submenu;
        }

        return item;
    }
}
