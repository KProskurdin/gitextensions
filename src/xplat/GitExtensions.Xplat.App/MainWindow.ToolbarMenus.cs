using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using GitExtensions.Xplat.Core.CommitHistory;
using GitExtensions.Xplat.Core.Platform;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Ui;
using GitExtUtils;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>FormBrowseMenus.CreateToolbarsMenus</c>: View > Toolbars and the toolbar row's own menu list the toolbars,
///  each with its items; a click on a toolbar shows or hides it, one on an item that item.
/// </summary>
public partial class MainWindow
{
    private const string BranchFilterGroup = "ToolBar_group:Branch filter";
    private const string TextFilterGroup = "ToolBar_group:Text filter";

    // What upstream's setting of each item is named after: its control's name (none for the working directory's) or group.
    private static readonly Dictionary<string, string> _toolbarItemKeys = new()
    {
        [nameof(RefreshButton)] = "RefreshButton",
        [nameof(ToggleLeftPanelButton)] = "toggleLeftPanel",
        [nameof(ToggleSplitViewButton)] = "toggleSplitViewLayout",
        [nameof(CommitInfoPositionButton)] = "menuCommitInfoPosition",
        [nameof(SubmodulesButton)] = "toolStripButtonLevelUp",
        [nameof(WorktreesButton)] = "toolStripWorktrees",
        [nameof(WorkingDirButton)] = "",
        [nameof(BranchSelectButton)] = "branchSelect",
        [nameof(FetchShortcutButton)] = BrowseToolbarItem.PullShortcutPrefix + "fetchToolStripMenuItem",
        [nameof(FetchAllShortcutButton)] = BrowseToolbarItem.PullShortcutPrefix + "fetchAllToolStripMenuItem",
        [nameof(FetchPruneAllShortcutButton)] = BrowseToolbarItem.PullShortcutPrefix + "fetchPruneAllToolStripMenuItem",
        [nameof(MergeShortcutButton)] = BrowseToolbarItem.PullShortcutPrefix + "mergeToolStripMenuItem",
        [nameof(RebaseShortcutButton)] = BrowseToolbarItem.PullShortcutPrefix + "rebaseToolStripMenuItem1",
        [nameof(PullDialogShortcutButton)] = BrowseToolbarItem.PullShortcutPrefix + "pullToolStripMenuItem1",
        [nameof(PullButton)] = "toolStripButtonPull",
        [nameof(PushButton)] = "toolStripButtonPush",
        [nameof(CommitDialogButton)] = "toolStripButtonCommit",
        [nameof(StashToolButton)] = "toolStripSplitStash",
        [nameof(OpenFolderButton)] = "toolStripFileExplorer",
        [nameof(TerminalButton)] = "userShell",
        [nameof(EditSettingsButton)] = "EditSettings",
        ["AdvancedFilterButton"] = "tsbtnAdvancedFilter",
        ["ShowReflogButton"] = "tsbShowReflog",
        ["ShowBranchesButton"] = "tssbtnShowBranches",
        ["BranchFilterLabel"] = BranchFilterGroup,
        ["BranchFilterBox"] = BranchFilterGroup,
        ["BranchTypeButton"] = BranchFilterGroup,
        ["RevisionFilterLabel"] = TextFilterGroup,
        ["RevisionFilterBox"] = TextFilterGroup,
        ["RevisionFilterTypeButton"] = TextFilterGroup,
        ["ShowFirstParentButton"] = "tsmiShowOnlyFirstParent",
    };

    private ToolbarItems? _standardToolbar;
    private ToolbarItems? _filtersToolbar;
    private ToolbarItems? _scriptsToolbar;

    private void WireToolbarMenus()
    {
        _standardToolbar = NewToolbarItems(MainToolStrip);
        _filtersToolbar = NewToolbarItems((OverflowToolStrip)FilterToolStrip.Content!);
        ShowToolbarItems();
        FillToolbarMenu(StandardToolbarMenuItem, FiltersToolbarMenuItem, ScriptsToolbarMenuItem);
        foreach (MenuItem item in (MenuItem[])[StandardToolbarMenuItem, FiltersToolbarMenuItem, ScriptsToolbarMenuItem])
        {
            ToggleOnClick(item);
        }

        ViewMenu.SubmenuOpened += (_, e) =>
        {
            if (ReferenceEquals(e.Source, ViewMenu))
            {
                FillToolbarMenu(StandardToolbarMenuItem, FiltersToolbarMenuItem, ScriptsToolbarMenuItem);
            }
        };

        // Upstream's menu opens on the row's free room: the toolbars' items keep their own right click.
        ToolStripPanel.ContextRequested += (_, e) =>
        {
            if (e.Source is Control source && (ReferenceEquals(source, ToolStripPanel) || source is Panel))
            {
                ShowToolbarsContextMenu();
                e.Handled = true;
            }
        };
    }

    /// <summary>
    ///  Opens the toolbar row's menu.
    /// </summary>
    public ContextMenu ShowToolbarsContextMenu()
    {
        MenuItem[] items = [Copy(StandardToolbarMenuItem), Copy(FiltersToolbarMenuItem), Copy(ScriptsToolbarMenuItem)];
        FillToolbarMenu(items[0], items[1], items[2]);
        ContextMenu menu = new() { ItemsSource = items, DataContext = GridViewMenu };
        menu.Open(ToolStripPanel);
        return menu;

        MenuItem Copy(MenuItem source)
        {
            MenuItem item = new() { Header = source.Header, ToggleType = source.ToggleType, IsChecked = source.IsChecked };
            source.PropertyChanged += OnSourceChanged;
            item.DetachedFromLogicalTree += (_, _) => source.PropertyChanged -= OnSourceChanged;
            ToggleOnClick(item, source);
            return item;

            void OnSourceChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
            {
                if (e.Property == MenuItem.IsCheckedProperty)
                {
                    item.IsChecked = source.IsChecked;
                }
            }
        }
    }

    // A WinForms menu item is clicked also when it has a submenu; Avalonia only opens the submenu then. An item without
    // one (Scripts, when there are none) is toggled by its own click.
    private static void ToggleOnClick(MenuItem item, MenuItem? target = null)
    {
        item.AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (item.ItemCount > 0 && e.InitialPressMouseButton == MouseButton.Left
                && (e.Source as Control)?.FindAncestorOfType<MenuItem>(includeSelf: true) == item)
            {
                (target ?? item).IsChecked = !(target ?? item).IsChecked;
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        if (target is not null)
        {
            item.Click += (_, e) =>
            {
                if (ReferenceEquals(e.Source, item))
                {
                    target.IsChecked = item.IsChecked;
                }
            };
        }
    }

    private void FillToolbarMenu(MenuItem standard, MenuItem filters, MenuItem scripts)
    {
        Fill(standard, _standardToolbar);
        Fill(filters, _filtersToolbar);
        Fill(scripts, _scriptsToolbar);

        void Fill(MenuItem item, ToolbarItems? toolbar)
            => MenuEntries.Fill(item.Items, toolbar?.Items.Menu(index => TextAndImage(toolbar.Controls[index])) ?? [], this);
    }

    // As upstream's menu: the item's tooltip and picture; the push button's tooltip tells about its commits only later.
    private (string Text, string? Image) TextAndImage(Control control)
        => (control == PushButton ? UpstreamTranslation.ByText(Core.Repository.BrowseToolbarViewModel.PushText)
                : ToolTip.GetTip(control) as string ?? (control as ContentControl)?.Content as string ?? "",
            FileListToolbar.ImageOf(control));

    private ToolbarItems NewToolbarItems(OverflowToolStrip strip)
    {
        // The controls are kept, as those in an open overflow drop-down are not the strip's children.
        Control[] controls = [.. strip.Children];
        BrowseToolbarItemsViewModel items = new(_preferences,
        [
            .. controls.Select(control => control is Rectangle
                ? BrowseToolbarItem.Separator
                : new BrowseToolbarItem(control.Tag is ScriptDefinitionName script ? script.Name : _toolbarItemKeys[control.Name!]))
        ]);
        items.ShownChanged += (_, _) => ShowToolbarItems();
        return new ToolbarItems(controls, items);
    }

    private void ShowToolbarItems()
    {
        foreach (ToolbarItems? toolbar in (ToolbarItems?[])[_standardToolbar, _filtersToolbar, _scriptsToolbar])
        {
            IReadOnlyList<bool> shown = toolbar?.Items.Shown() ?? [];
            for (int i = 0; i < shown.Count; i++)
            {
                // Upstream's userShell shows only with a terminal to open.
                toolbar!.Controls[i].IsVisible = shown[i]
                    && (toolbar.Controls[i] != TerminalButton || TerminalButton.Tag is TerminalChoice);
            }
        }
    }

    // Upstream's UpdateTooltipWithShortcut: the tooltips of these buttons end with their hotkeys.
    private void ShowHotkeysInToolTips()
    {
        ToolTipKeys.Show(ToggleLeftPanelButton, Hotkeys.GestureFor(BrowseCommand.ToggleLeftPanel));
        ToolTipKeys.Show(CommitDialogButton, Hotkeys.GestureFor(BrowseCommand.Commit));
        ToolTipKeys.Show(EditSettingsButton, Hotkeys.GestureFor(BrowseCommand.Settings));
        ToolTipKeys.Show(BranchSelectButton, Hotkeys.GestureFor(BrowseCommand.CheckoutBranch));
        ToolTipKeys.Show(OpenFolderButton, _fileExplorerGesture);
        ToolTipKeys.Show(RefreshButton, Hotkeys.GestureFor(BrowseCommand.Refresh));
        ToolTipKeys.Show(TerminalButton, Hotkeys.GestureFor(BrowseCommand.Terminal));
        ToolTipKeys.Show(FetchShortcutButton, Hotkeys.GestureFor(BrowseCommand.QuickFetch));
        ToolTipKeys.Show(MergeShortcutButton, Hotkeys.GestureFor(BrowseCommand.QuickPull));
        ToolTipKeys.Show(PullDialogShortcutButton, Hotkeys.GestureFor(BrowseCommand.Pull));
        Toolbar.PullButtonKeys = ToolTipKeys.TextOf(Hotkeys.GestureFor(BrowseCommand.QuickPullOrFetch));
    }

    private sealed record ToolbarItems(IReadOnlyList<Control> Controls, BrowseToolbarItemsViewModel Items);

    // A script's button: upstream's has no name of its own, so its setting here is named after the script.
    private sealed record ScriptDefinitionName(string Name);
}

/// <summary>
///  Upstream's tooltips that end with a hotkey, as "Refresh (F5)".
/// </summary>
internal static class ToolTipKeys
{
    public static void Show(Control control, KeyGesture? gesture)
        => ToolTip.SetTip(control, ((string)ToolTip.GetTip(control)!).UpdateSuffix(TextOf(gesture)));

    /// <summary>
    ///  Upstream's <c>ToShortcutKeyToolTipString</c>.
    /// </summary>
    public static string TextOf(KeyGesture? gesture)
        => gesture is null ? "" : $"({UpstreamGestureText.Format(gesture) ?? gesture.ToString("p", null)})";
}
