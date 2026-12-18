using Avalonia.Controls;
using Avalonia.Data;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Ui;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The settings menu of upstream's <c>FileStatusList</c> as a form without automatic refresh has it (<c>FormStash</c>,
///  <c>FormLog</c>): the skip-worktree and untracked files, the ignored files' editors, "Show file differences for all
///  parents" where the list calculates the groups, and upstream's toolbar submenu.
/// </summary>
internal static class FileListSettingsMenu
{
    /// <summary>
    ///  Fills the menu of <paramref name="button"/>, whose toolbar then follows upstream's choice of its items.
    /// </summary>
    /// <param name="settings">The menu's state and commands.</param>
    /// <param name="isWorkTreeShown">Whether the working directory's files are listed, read as the menu opens.</param>
    public static void Attach(ToolDropDownButton button, DiffFilesSettingsViewModel settings, IAppPreferences preferences,
        bool hasDiffForAllParents, Func<bool> isWorkTreeShown)
    {
        MenuFlyout menu = new();
        menu.Items.Add(Check("ShowSkipWorktreeMenuItem", "Show s_kip-worktree files", nameof(settings.ShowSkipWorktree),
            isWorkTreeOnly: true));
        menu.Items.Add(Check("ShowUntrackedMenuItem", "Show _untracked files", nameof(settings.ShowUntracked),
            isWorkTreeOnly: true));
        menu.Items.Add(new Separator());
        menu.Items.Add(Editor("EditGitIgnoreMenuItem", "_Edit ignored files", settings.EditGitIgnoreCommand));
        menu.Items.Add(Editor("EditLocallyIgnoredMenuItem", "Edit _locally ignored files", settings.EditLocallyIgnoredCommand));
        if (hasDiffForAllParents)
        {
            MenuItem allParents = Check("ShowDiffForAllParentsMenuItem", "_Show file differences for all parents",
                nameof(settings.ShowDiffForAllParents), isWorkTreeOnly: false);
            ToolTip.SetTip(allParents, UpstreamTranslation.ByText(SettingsWindow.ShowDiffForAllParentsTooltip));
            menu.Items.Add(new Separator());
            menu.Items.Add(allParents);
        }

        menu.Opening += (_, _) => settings.Refresh(isWorkTreeShown());
        button.Flyout = menu;
        FileListToolbar.Attach(button, preferences, menu);

        // A flyout's items do not inherit a data context, so each binding names its source.
        MenuItem Check(string name, string text, string property, bool isWorkTreeOnly)
        {
            MenuItem item = new() { Name = name, Header = Translated(text), ToggleType = MenuItemToggleType.CheckBox };
            item.Bind(MenuItem.IsCheckedProperty, new Binding(property) { Source = settings, Mode = BindingMode.TwoWay });
            if (isWorkTreeOnly)
            {
                item.Bind(Avalonia.Input.InputElement.IsEnabledProperty,
                    new Binding(nameof(settings.IsWorkTreeSelected)) { Source = settings });
            }

            return item;
        }
    }

    private static MenuItem Editor(string name, string text, System.Windows.Input.ICommand command) => new()
    {
        Name = name,
        Header = Translated(text),
        Command = command,
        Icon = UpstreamImages.Named("EditGitIgnore") is { } picture ? ToolStripContent.Icon(picture) : null,
    };

    private static string Translated(string text) => UpstreamTranslation.WithAccessKey(UpstreamTranslation.ByText(text));
}
