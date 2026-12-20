using GitExtensions.Xplat.Core.ConsoleEmulation;

namespace GitExtensions.Xplat.App;

// Upstream FormBrowse's Console tab (FillTerminalTab): the view model says when it shows and what it starts, the control
// hosts the terminal program's window.
public partial class MainWindow
{
    private ConsoleTabViewModel _console = null!;

    private void WireConsole()
    {
        _console = new ConsoleTabViewModel(_preferences, () => AppServices.ConsoleEmulators, () => ConsoleShell.All(GitCommands.PathUtil.TryFindShellPath));
        _console.PropertyChanged += (_, _) => ShowConsoleTab();
        ShowConsoleTab();
        Terminal.Failed += (_, error) => ShowError(error.Message);
        Closed += (_, _) => Terminal.Dispose();
        DetailTabs.SelectionChanged += (_, e) =>
        {
            if (e.Source == DetailTabs && DetailTabs.SelectedItem == ConsoleTab)
            {
                _console.Open(Terminal, RepositoryPath);
            }
        };
    }

    private void ShowConsoleTab()
    {
        ConsoleTab.IsVisible = _console.IsShown;
        if (!_console.IsShown && DetailTabs.SelectedItem == ConsoleTab)
        {
            DetailTabs.SelectedItem = DiffTab;
        }
    }
}
