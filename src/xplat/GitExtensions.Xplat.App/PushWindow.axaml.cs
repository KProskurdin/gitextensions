using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GitExtensions.Extensibility.Git;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Ui;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>FormPush</c> in the new shell, bound to <see cref="PushViewModel"/> (rules in
///  <see cref="PushDialog"/>): where to push (a remote or a URL), and a branch, a tag, or several branches. Closes with
///  the push to run, or null.
/// </summary>
public partial class PushWindow : Window
{
    /// <summary>
    ///  The design-time constructor (<see cref="DesignTime"/>): the window's XAML only.
    /// </summary>
    [Obsolete(DesignTime.ConstructorOnly)]
#pragma warning disable CS8618 // The fields the window's data fills stay unset: no code of the window runs.
    public PushWindow() => InitializeComponent();
#pragma warning restore CS8618

    private readonly WindowDialogHost _host;

    /// <param name="canCreatePullRequest">True when a repository host plugin knows the repository; a remote on Azure DevOps
    ///  enables the choice too, as upstream's.</param>
    /// <param name="openPull">Opens the pull dialog over this window (upstream's Pull button).</param>
    /// <param name="manageRemotes">Opens the remotes window over this window with a remote chosen, and reads the
    ///  repository again (upstream's Manage remotes).</param>
    /// <param name="push">Runs the push while this window stays open, as upstream's; it closes once the push succeeded.
    ///  Without it the window closes with the push to run.</param>
    public PushWindow(PushDialog dialog, IAppPreferences preferences, string workingDirectory,
        bool canCreatePullRequest = false, Func<Window, Task>? openPull = null,
        Func<Window, string?, Task<PushRepository>>? manageRemotes = null, Func<string, Task>? loadSshKey = null,
        Func<string, Task<IReadOnlyList<IGitRef>?>>? readRemoteHeads = null,
        Func<PushDialog, PushRequest, Task<bool>>? push = null)
    {
        _host = new WindowDialogHost(this);
        ViewModel = new PushViewModel(_host, dialog, preferences, AppServices.RemoteUrls,
            workingDirectory, canCreatePullRequest,
            openPull is null ? null : () => openPull(this),
            manageRemotes is null ? null : remote => manageRemotes(this, remote),
            loadSshKey, readRemoteHeads,
            () => ConfirmWindow.AskAsync(IsVisible ? this : _host.HiddenOwner ?? this, preferences,
                Confirmation.PushNewBranch, UpstreamTranslation.ByText(Confirmations.PushNewBranchQuestion),
                UpstreamTranslation.ByText(PushDialog.PushCaption)),
            push is null ? null : request => push(dialog, request))
        {
            PickDestination = PickDestinationAsync,
        };
        DataContext = ViewModel;
        InitializeComponent();
        InitialFocus.Attach(this, () => PushButton);

        // Upstream's TabControlTagBranch_Selected (98dab94a0): the filter has the focus when the multiple branches tab is
        // chosen.
        PushTabs.SelectionChanged += (_, e) =>
        {
            if (ReferenceEquals(e.Source, PushTabs) && PushTabs.SelectedItem == MultipleBranchTab)
            {
                Dispatcher.UIThread.Post(() => BranchFilterBox.Focus(), DispatcherPriority.Loaded);
            }
        };

        // View concerns: the URL history loads once the window shows, and Escape closes it.
        // Upstream's target branch opens with its text selected, as WinForms selects a combo box's text set while it loads.
        Opened += (_, _) => _ = ViewModel.LoadUrlHistoryAsync();
        RemoteBranchBox.Loaded += (_, _) => RemoteBranchBox.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.SelectAll();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close(null);
            }
        };
    }

    public PushViewModel ViewModel { get; }

    /// <summary>
    ///  The dialog state, for tests.
    /// </summary>
    public PushDialog Dialog => ViewModel.Dialog;

    /// <summary>
    ///  Upstream's <c>PushAndShowDialogWhenFailed</c>: pushes as the dialog opens, and shows it only when the push failed or
    ///  a question stopped it; true once pushed.
    /// </summary>
    public async Task<bool> PushAtOnceAsync(Window owner)
    {
        _host.HiddenOwner = owner;
        await ViewModel.PushCommand.ExecuteAsync(null);
        return _host.IsClosed || await ShowDialog<PushRequest?>(owner) is not null;
    }

    // Upstream's folder browser: a local repository to push to, as a file URL.
    private async Task<string?> PickDestinationAsync()
    {
        IReadOnlyList<IStorageFolder> folders =
            await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false });
        return folders.Count > 0 && folders[0].TryGetLocalPath() is { } path ? new Uri(path).AbsoluteUri : null;
    }
}
