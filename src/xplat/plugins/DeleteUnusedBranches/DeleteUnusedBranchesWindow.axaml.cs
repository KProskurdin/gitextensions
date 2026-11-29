using Avalonia.Controls;
using GitCommands;
using GitExtensions.Extensibility;
using GitExtensions.Extensibility.Git;
using GitExtensions.Extensibility.Plugins;
using GitExtensions.Xplat.Ui;
using MessageBoxButtons = System.Windows.Forms.MessageBoxButtons;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Plugins.DeleteUnusedBranches;

/// <summary>
///  The new shell's version of upstream's <c>DeleteUnusedBranchesForm</c>: the view of
///  <see cref="DeleteUnusedBranchesViewModel"/>, which it hosts with upstream's message boxes.
/// </summary>
public partial class DeleteUnusedBranchesWindow : Window, IDeleteUnusedBranchesHost
{
    private const string Category = "DeleteUnusedBranchesForm";

    private readonly IGitUICommands _commands;
    private readonly IGitPlugin _plugin;

    /// <summary>
    ///  The design-time constructor: the window's XAML only, for Avalonia's XAML previewer and runtime loader, which
    ///  create a window without arguments. None of the code that fills the window runs, so the plugin never opens one.
    /// </summary>
    [Obsolete("For the XAML previewer and Avalonia's runtime loader only.")]
#pragma warning disable CS8618 // The fields the window's data fills stay unset: no code of the window runs.
    public DeleteUnusedBranchesWindow() => InitializeComponent();
#pragma warning restore CS8618

    public DeleteUnusedBranchesWindow(DeleteUnusedBranchesFormSettings settings, IGitModule module,
        IGitUICommands commands, IGitPlugin plugin)
    {
        _commands = commands;
        _plugin = plugin;
        InitializeComponent();
        UpstreamTranslation.Apply(this, Category);
        ViewModel = new DeleteUnusedBranchesViewModel(settings, module.GitExecutable, () => module.GetSelectedBranch(),
            () => AppSettings.SessionRefsFilters.Value, this,
            (field, english) => UpstreamTranslation.Text(Category, field, english));
        DataContext = ViewModel;
        Opened += (_, _) => ViewModel.RefreshCommand.Execute(null);
        Closed += (_, _) => ViewModel.CancelRefresh();
    }

    public DeleteUnusedBranchesViewModel ViewModel { get; }

    /// <summary>
    ///  True once a deletion was started, so the plugin asks the browse window to refresh.
    /// </summary>
    public bool HasDeletedBranch => ViewModel.HasDeletedBranch;

    /// <summary>
    ///  True while the branches are searched.
    /// </summary>
    public bool IsRefreshing => ViewModel.IsRefreshing;

    void IDeleteUnusedBranchesHost.ShowMessage(string text, string caption, bool error)
        => MessageBoxes.Show(new WindowOwner(this), text, caption, MessageBoxButtons.OK,
            error ? MessageBoxIcon.Error : MessageBoxIcon.Warning);

    bool IDeleteUnusedBranchesHost.Confirm(string text, string caption)
        => MessageBoxes.Show(new WindowOwner(this), text, caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
           == System.Windows.Forms.DialogResult.Yes;

    void IDeleteUnusedBranchesHost.ShowError(string text, string caption)
        => MessageBoxes.ShowError(new WindowOwner(this), text, caption);

    void IDeleteUnusedBranchesHost.OpenPluginSettings()
    {
        Close();
        _commands.StartSettingsDialog(_plugin);
    }

    void IDeleteUnusedBranchesHost.NotifyRepositoryChanged() => _commands.RepoChangedNotifier.Notify();
}
