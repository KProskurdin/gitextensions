using CommunityToolkit.Mvvm.Input;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.Core.CommitHistory;

/// <summary>
///  An item of one of the browse window's toolbars.
/// </summary>
/// <param name="Key">What upstream's setting is named after: the control's name, or its group's, whose items show and hide
///  together; null for a separator.</param>
public sealed record BrowseToolbarItem(string? Key)
{
    /// <summary>
    ///  What upstream's names of the buttons that run one pull action each start with; those are hidden until chosen.
    /// </summary>
    public const string PullShortcutPrefix = "pull_shortcut_";

    public static BrowseToolbarItem Separator { get; } = new((string?)null);

    public bool IsShownByDefault => Key?.Contains(PullShortcutPrefix, StringComparison.Ordinal) != true;
}

/// <summary>
///  Upstream's <c>FormBrowseMenus.CreateToolStripSubMenus</c>: which of a browse toolbar's items are shown, under upstream's
///  settings, so one choice holds in both apps; a separator shows only between shown items. The view shows the items again
///  on <see cref="ShownChanged"/>.
/// </summary>
public sealed partial class BrowseToolbarItemsViewModel(IAppPreferences preferences, IReadOnlyList<BrowseToolbarItem> items)
{
    /// <summary>
    ///  Raised when an item was shown or hidden.
    /// </summary>
    public event EventHandler? ShownChanged;

    public bool IsShown(BrowseToolbarItem item)
        => item.Key is { } key && preferences.IsBrowseToolbarItemVisible(key, item.IsShownByDefault);

    /// <summary>
    ///  Whether each item shows, in the items' order.
    /// </summary>
    public IReadOnlyList<bool> Shown()
    {
        bool[] shown = [.. items.Select(IsShown)];

        // Upstream's AdaptSeparatorsVisibility: first from the left, a separator needs a shown item since the one before it.
        bool itemSinceSeparator = false;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Key is null)
            {
                shown[i] = itemSinceSeparator;
                itemSinceSeparator = false;
            }
            else
            {
                itemSinceSeparator |= shown[i];
            }
        }

        // Then from the right, where a separator with no shown item after it goes too.
        itemSinceSeparator = false;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            if (items[i].Key is null)
            {
                shown[i] &= itemSinceSeparator;
                itemSinceSeparator &= !shown[i];
            }
            else
            {
                itemSinceSeparator |= shown[i];
            }
        }

        return shown;
    }

    /// <summary>
    ///  The toolbar's submenu: a check per item, and one for each group, with the separators.
    /// </summary>
    /// <param name="textAndImage">What the view shows for an item: its tooltip and picture, as upstream's menu takes them.</param>
    public IReadOnlyList<MenuEntry> Menu(Func<int, (string Text, string? Image)> textAndImage)
    {
        List<MenuEntry> entries = [];
        string? previousKey = null;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Key is not { } key)
            {
                entries.Add(MenuEntry.Separator());
            }
            else if (key.Length == 0 || key != previousKey)
            {
                (string text, string? image) = textAndImage(i);
                entries.Add(new MenuEntry(text, ToggleCommand, items[i])
                {
                    Image = image,
                    IsChecked = IsShown(items[i]),

                    // Several items can be chosen while the menu is open.
                    StaysOpen = true,
                });
            }

            previousKey = items[i].Key;
        }

        return entries;
    }

    [RelayCommand]
    private void Toggle(BrowseToolbarItem item)
    {
        preferences.SetBrowseToolbarItemVisible(item.Key!, !IsShown(item), item.IsShownByDefault);
        preferences.Save();
        ShownChanged?.Invoke(this, EventArgs.Empty);
    }
}
