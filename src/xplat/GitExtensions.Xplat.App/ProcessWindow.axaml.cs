using System.ComponentModel;
using Avalonia.Controls;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Shows the output of a remote operation (fetch, pull, push, clone) while git runs: the new shell's version of upstream
///  <c>FormRemoteProcess</c>, bound to <see cref="ProcessViewModel"/>. Abort stops git. Closing the window does not stop
///  the operation, except one in a terminal, which ends with the window.
/// </summary>
public partial class ProcessWindow : Window
{
    private readonly ConsoleHost? _terminal;

    /// <summary>
    ///  The design-time constructor (<see cref="DesignTime"/>): the window's XAML only.
    /// </summary>
    [Obsolete(DesignTime.ConstructorOnly)]
#pragma warning disable CS8618 // The fields the window's data fills stay unset: no code of the window runs.
    public ProcessWindow() => InitializeComponent();
#pragma warning restore CS8618

    public ProcessWindow(RepositoryOperationsViewModel actions, IAppPreferences preferences)
    {
        if (CommandTerminalStyle.From(preferences, AppServices.ConsoleEmulators) is { } style)
        {
            _terminal = new ConsoleHost { CommandStyle = style };
        }

        ViewModel = new ProcessViewModel(new WindowDialogHost(this), actions, preferences, _terminal);
        DataContext = ViewModel;
        InitializeComponent();
        TerminalPanel.Child = _terminal;

        // View concerns: the newest line in view, and the state's picture in the title bar.
        ViewModel.PropertyChanged += OnViewModelChanged;
        ViewModel.PasswordInputFocusRequested += OnPasswordInputFocusRequested;
        Closed += (_, _) =>
        {
            ViewModel.PropertyChanged -= OnViewModelChanged;
            ViewModel.PasswordInputFocusRequested -= OnPasswordInputFocusRequested;
            ViewModel.Detach();
            _terminal?.Dispose();
        };
        ShowLastLine();
        ShowStateIcon();
    }

    public ProcessViewModel ViewModel { get; }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } window)
        {
            ConsoleWindows.DisableCloseButton(window.Handle);
        }
    }

    // A window closed in another way aborts, as the command's terminal cannot outlive it.
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_terminal is not null && ViewModel.AbortCommand.CanExecute(null) && e.CloseReason == WindowCloseReason.WindowClosing)
        {
            e.Cancel = true;
            ViewModel.AbortCommand.Execute(null);
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ProcessViewModel.OutputLines):
                ShowLastLine();
                break;
            case nameof(ProcessViewModel.StateImage):
                ShowStateIcon();
                break;
        }
    }

    // Upstream focuses the box when git asks for input; it shows only once the binding has run.
    private void OnPasswordInputFocusRequested(object? sender, EventArgs e)
        => Avalonia.Threading.Dispatcher.UIThread.Post(() => Password.Focus());

    private void ShowLastLine()
    {
        if (ViewModel.OutputLines.Count > 0)
        {
            OutputList.ScrollIntoView(ViewModel.OutputLines.Count - 1);
        }
    }

    // Upstream's FormStatus.SetIcon.
    private void ShowStateIcon()
    {
        if (UpstreamImages.Named(ViewModel.StateImage) is { } picture)
        {
            Icon = new WindowIcon(picture);
        }
    }
}
