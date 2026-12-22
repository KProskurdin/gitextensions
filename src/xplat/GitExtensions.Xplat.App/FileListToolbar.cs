using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Ui;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>tsmiToolbar</c> (<c>FileStatusList.UpdateToolbar</c>): which items a file list's toolbar shows, under
///  upstream's settings, so one choice holds for every file list and in both apps.
/// </summary>
/// <remarks>
///  The toolbars' own rules set <c>IsVisible</c> as the list changes, for instance the status filter while the list has a BASE
///  group. A hidden item therefore takes no room through a style instead, which works whatever those rules set.
/// </remarks>
public static class FileListToolbar
{
    /// <summary>
    ///  Gets the style class of an item the user has hidden (App.axaml).
    /// </summary>
    public const string HiddenClass = "toolHiddenByUser";

    private const string SeparatorText = "Separator '{0}'";
    private const string SettingsItem = "btnSettings";

    // Upstream's toolbar (FileStatusList.Designer.cs) in its order: the name of each item, the end of the fork's control name,
    // the separator before it, its tooltip and its image. The texts and images are for the lists that have no such button.
    private static readonly ToolbarItem[] _items =
    [
        new("btnCollapseGroups", "CollapseGroupsButton", null, "Collapse all groups, otherwise expand the selected group", "CollapseAll"),
        new("btnRefresh", "RefreshButton", "sepRefresh", "Refresh artificial commit", "ReloadRevisions"),
        new("btnAsTree", "AsTreeButton", "sepAsTree", "Toggle flat list / tree", "FileTree"),
        new("btnByPath", "ByPathButton", "sepGroupBy", "Group by file path", "FolderClosed"),
        new("btnByExtension", "ByExtensionButton", null, "Group by file type (extension)", "File"),
        new("btnByStatus", "ByStatusButton", null, "Group by diff status", "FileStatusModified"),
        new("btnUnequalChange", "UnequalChangeButton", "sepFilter", "Show files with different changes", null),
        new("btnOnlyB", "OnlyBButton", null, "Show files changed in B only", null),
        new("btnOnlyA", "OnlyAButton", null, "Show files changed in A only", null),
        new("btnSameChange", "SameChangeButton", null, "Show files changed equally", null),
        new("btnFindInFilesGitGrep", "GitGrepButton", "sepOptions", "Toggle 'Find in commit files using git-grep'", "ViewFile"),
        new(SettingsItem, "SettingsButton", "sepSettings", "Settings", "Settings"),
    ];

    /// <summary>
    ///  Applies the stored choice to the toolbar that holds <paramref name="anyItem"/>, and with a settings menu adds upstream's
    ///  submenu to it. Upstream's settings button itself cannot be hidden.
    /// </summary>
    public static IReadOnlyList<FileListToolbarItem> Attach(Control anyItem, IAppPreferences preferences, MenuFlyout? settingsMenu = null)
    {
        IReadOnlyList<FileListToolbarItem> items = ItemsOf(anyItem);
        FileListToolbarChoicesViewModel choices = new(preferences,
            [.. items.Select(item => new FileListToolbarChoice(item.UpstreamName, item.Text, item.Image, item.IsSettingsButton))]);
        foreach (FileListToolbarItem item in items)
        {
            Show(item, choices.IsVisible(item.UpstreamName));
        }

        choices.ItemShown += (_, shown) =>
        {
            if (items.FirstOrDefault(item => item.UpstreamName == shown.UpstreamName) is { } item)
            {
                Show(item, shown.Visible);
            }
        };
        if (settingsMenu is not null)
        {
            settingsMenu.Items.Add(new Separator());
            settingsMenu.Items.Add(MenuEntries.Item(choices.MenuEntry(UpstreamTranslation.ByText(
                FileListToolbarChoicesViewModel.ToolbarMenuText)), anyItem));
        }

        return items;
    }

    /// <summary>
    ///  Binds a file list's toolbar to its view model (its own data context, MVVM.md); the tree button's menu gets it in
    ///  code, as a flyout's items have none until it opens.
    /// </summary>
    public static void Bind(Panel toolbar, FileListToolbarViewModel viewModel)
    {
        toolbar.DataContext = viewModel;
        foreach (ToolSplitButton button in toolbar.Children.OfType<ToolSplitButton>()
                     .Where(button => button.Name?.EndsWith("AsTreeButton", StringComparison.Ordinal) == true))
        {
            foreach (Control item in ((MenuFlyout)button.Flyout!).Items.OfType<Control>())
            {
                item.DataContext = viewModel;
            }
        }
    }

    private static void Show(FileListToolbarItem item, bool visible) => item.Control?.Classes.Set(HiddenClass, !visible && !item.IsSettingsButton);

    // Upstream's submenu names every item of its toolbar in every file list, also the buttons that list never shows: the
    // settings hold for all lists.
    private static IReadOnlyList<FileListToolbarItem> ItemsOf(Control anyItem)
    {
        if (anyItem.Parent is not Panel strip)
        {
            return [];
        }

        List<FileListToolbarItem> items = [];
        foreach (ToolbarItem known in _items)
        {
            int index = IndexOf(strip, known.Suffix);
            Control? control = index < 0 ? null : strip.Children[index];
            string text = control is null ? UpstreamTranslation.ByText(known.Text) : TipOf(control);
            if (known.SeparatorBefore is { } name)
            {
                Control? separator = index > 0 ? strip.Children[index - 1] as Rectangle : null;
                items.Add(new FileListToolbarItem(name, separator, string.Format(UpstreamTranslation.ByText(SeparatorText), text), null, false));
            }

            items.Add(new FileListToolbarItem(known.Name, control, text, control is null ? known.Image : ImageOf(control), known.Name == SettingsItem));
        }

        return items;
    }

    private static int IndexOf(Panel strip, string suffix)
    {
        for (int i = 0; i < strip.Children.Count; i++)
        {
            if (strip.Children[i].Name?.EndsWith(suffix, StringComparison.Ordinal) == true)
            {
                return i;
            }
        }

        return -1;
    }

    private static string TipOf(Control control) => ToolTip.GetTip(control) as string ?? "";

    internal static string? ImageOf(Control control) => control switch
    {
        ToolButton button => button.Image,
        ToolToggleButton button => button.Image,
        ToolDropDownButton button => button.Image,
        ToolSplitButton button => button.Image,
        _ => null,
    };

    private sealed record ToolbarItem(string Name, string Suffix, string? SeparatorBefore, string Text, string? Image);
}

/// <summary>
///  An item of a file list's toolbar: upstream's control name, which its setting is named after, and upstream's menu text.
///  <paramref name="Control"/> is <see langword="null"/> in a list without that item.
/// </summary>
public sealed record FileListToolbarItem(string UpstreamName, Control? Control, string Text, string? Image, bool IsSettingsButton);
