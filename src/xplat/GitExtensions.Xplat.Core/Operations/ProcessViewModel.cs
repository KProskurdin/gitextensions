using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitCommands;
using GitExtensions.Xplat.Core.ConsoleEmulation;
using GitExtensions.Xplat.Core.Presentation;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.Core.Operations;

/// <summary>
///  The view model of upstream's <c>FormRemoteProcess</c>: the output of the operation <see cref="RepositoryOperationsViewModel"/>
///  runs, the picture of its state, "Keep dialog open", "Show password input" with its box for git's input while it runs,
///  Abort while it runs and OK when it is done. Closes its window after a success unless the dialog is kept open, after
///  Abort and when the user ends the terminal. Call <see cref="Detach"/> when the window closes.
/// </summary>
public sealed partial class ProcessViewModel : DialogViewModel
{
    // What upstream's console writes below the output of a command that has ended.
    private static readonly string[] _endLines = ["Done", "", "Press Enter or Esc to exit..."];

    private readonly RepositoryOperationsViewModel _actions;
    private readonly IAppPreferences _preferences;
    private readonly ICommandTerminal? _terminal;
    private bool _keepDialogOpen;
    private bool? _showPasswordInput;
    private string _password = "";
    private bool _isPasswordRevealed;

    /// <param name="actions">The operations whose output and state are shown.</param>
    /// <param name="preferences">Where upstream's <c>CloseProcessDialog</c> is kept.</param>
    /// <param name="terminal">The terminal the window has for the commands, or null for plain output.</param>
    public ProcessViewModel(IDialogHost host, RepositoryOperationsViewModel actions, IAppPreferences preferences,
        ICommandTerminal? terminal = null)
        : base(host)
    {
        _terminal = terminal;
        _actions = actions;
        _preferences = preferences;
        _keepDialogOpen = !preferences.CloseProcessDialog;
        _showPasswordInput = preferences.ShowProcessDialogPasswordInput;
        _actions.PropertyChanged += OnActionsChanged;
        _actions.InputRequested += OnInputRequested;
        if (terminal is not null)
        {
            _actions.Terminal = terminal;
            terminal.Closed += OnTerminalClosed;
        }
    }

    /// <summary>
    ///  Raised when git asks for input and the box shows for it: the view puts the focus in the box (upstream's
    ///  <c>PasswordInput.Focus</c>).
    /// </summary>
    public event EventHandler? PasswordInputFocusRequested;

    /// <summary>
    ///  Upstream's "Show password input": checked keeps the box shown (and is stored in upstream's
    ///  <c>ShowProcessDialogPasswordInput</c>), unchecked hides it, and neither is the box shown because git asked for
    ///  input while it was hidden.
    /// </summary>
    public bool? ShowPasswordInput
    {
        get => _showPasswordInput;
        set
        {
            if (!SetProperty(ref _showPasswordInput, value))
            {
                return;
            }

            // Upstream's ShowPassword_CheckedChanged.
            _preferences.ShowProcessDialogPasswordInput = value == true;
            _preferences.Save();
            OnPropertyChanged(nameof(IsPasswordInputVisible));
        }
    }

    /// <summary>
    ///  "Show password input" shows while the operation runs, as upstream hides it when the operation is done.
    /// </summary>
    public bool IsRunning => _actions.RemoteState == RemoteOperationState.Running;

    /// <summary>
    ///  Upstream's <c>PasswordInput</c>: shown while the operation runs and "Show password input" is not unchecked.
    /// </summary>
    public bool IsPasswordInputVisible => IsRunning && ShowPasswordInput != false;

    /// <summary>
    ///  The text for git, hidden unless <see cref="IsPasswordRevealed"/>.
    /// </summary>
    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    /// <summary>
    ///  Upstream's eye button: the text is shown as typed.
    /// </summary>
    public bool IsPasswordRevealed
    {
        get => _isPasswordRevealed;
        private set => SetProperty(ref _isPasswordRevealed, value);
    }

    /// <summary>
    ///  Upstream's title: the run's own caption or "Process" with the folder the command runs in, then the command's last progress line, and "Done"
    ///  or "Error" once it has ended (<c>FormStatus.SetProgressAsync</c> and <c>Done</c>); what the output is when it is of
    ///  no command.
    /// </summary>
    public string Title => _actions.OutputDirectory is not { } directory ? Host.Translate(_actions.OutputTitle)
        : _actions.RemoteState switch
        {
            RemoteOperationState.Running when _actions.OutputProgress is { Length: > 0 } progress => progress,
            RemoteOperationState.Succeeded => Host.Translate("Done"),
            RemoteOperationState.Failed => Host.Translate("Error"),
            _ when _actions.OutputCaption is { } caption => caption,
            _ => PathUtil.GetDisplayPath(directory) is { Length: > 0 } path
                ? $"{Host.Translate("Process")} ({path})"
                : Host.Translate("Process"),
        };

    /// <summary>
    ///  The command's output. Below it, once the command has ended, a failure the output does not tell (git did not start)
    ///  and the lines upstream's console ends with.
    /// </summary>
    public IReadOnlyList<string> OutputLines
    {
        get
        {
            IReadOnlyList<string> output = _actions.OutputLines;
            if (_actions.OutputDirectory is null
                || _actions.RemoteState is not (RemoteOperationState.Succeeded or RemoteOperationState.Failed))
            {
                return output;
            }

            IEnumerable<string> error = _actions.RemoteState == RemoteOperationState.Failed
                ? (_actions.ErrorMessage ?? "").Split('\n').Select(line => line.TrimEnd('\r'))
                    .Where(line => !string.IsNullOrWhiteSpace(line) && !output.Contains(line))
                : [];
            return [.. output, .. error, .. _endLines];
        }
    }

    /// <summary>
    ///  The terminal shows, else <see cref="OutputLines"/>: output that is of no command, and what the terminal does not
    ///  tell (the command did not start, or the terminal was ended before it).
    /// </summary>
    public bool ShowsTerminal => _terminal is { } terminal && ShowsCommand && _actions.RemoteState switch
    {
        RemoteOperationState.Running => true,
        RemoteOperationState.Succeeded => terminal.IsOpen && _actions.HasRunCommand,
        RemoteOperationState.Failed => terminal.IsOpen && _actions.HasRunCommand
            && (_actions.ErrorMessage is null || _actions.Error is GitOperationException { IsInTerminal: true }),
        _ => false,
    };

    /// <summary>
    ///  Upstream's image in the title bar: waiting, then success or error.
    /// </summary>
    public string StateImage => _actions.RemoteState switch
    {
        RemoteOperationState.Succeeded => "StatusBadgeSuccess",
        RemoteOperationState.Failed or RemoteOperationState.Cancelled => "StatusBadgeError",
        _ => "StatusBadgeWaiting",
    };

    /// <summary>
    ///  False for upstream's <c>FormStatus.ShowErrorDialog</c>: the text of an error, with nothing to abort.
    /// </summary>
    public bool ShowsCommand => _actions.OutputDirectory is not null;

    /// <summary>
    ///  Upstream hides "Keep dialog open" for a dialog that ignores the setting (<c>useDialogSettings: false</c>).
    /// </summary>
    public bool ShowsKeepDialogOpen => !_actions.KeepOutputOpen;

    /// <summary>
    ///  Upstream's "Keep dialog open" (the inverse of <c>CloseProcessDialog</c>). Turned off after the operation has
    ///  succeeded, the window closes as it would have (upstream's <c>KeepDialogOpen_CheckedChanged</c>).
    /// </summary>
    public bool KeepDialogOpen
    {
        get => _keepDialogOpen;
        set
        {
            if (!SetProperty(ref _keepDialogOpen, value))
            {
                return;
            }

            _preferences.CloseProcessDialog = !value;
            _preferences.Save();
            if (!value && _actions.RemoteState == RemoteOperationState.Succeeded)
            {
                Host.Close(null);
            }
        }
    }

    /// <summary>
    ///  Stops following the operations, when the window closes; closing the window does not stop the operation.
    /// </summary>
    public void Detach()
    {
        _actions.PropertyChanged -= OnActionsChanged;
        _actions.InputRequested -= OnInputRequested;
        if (_terminal is { } terminal)
        {
            terminal.Closed -= OnTerminalClosed;
            if (_actions.Terminal == terminal)
            {
                _actions.Terminal = null;
            }
        }
    }

    private bool CanAbort => _actions.CanCancel;

    private bool CanClose => _actions.RemoteState != RemoteOperationState.Running;

    [RelayCommand(CanExecute = nameof(CanAbort))]
    private void Abort() => _actions.Cancel();

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void Close() => Host.Close(null);

    // Upstream's PasswordInput.SendInput_Click: the line goes to git and the box is emptied.
    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void SendInput()
    {
        _actions.SendInput(Password);
        Password = "";
    }

    // Upstream's PasswordInput.ShowPassword_Click.
    [RelayCommand]
    private void RevealPassword() => IsPasswordRevealed = !IsPasswordRevealed;

    // Upstream's ConsoleHostTerminated: Enter or Esc in the terminal once the command has ended.
    private void OnTerminalClosed(object? sender, EventArgs e)
    {
        if (CanClose && ShowsCommand)
        {
            Host.Close(null);
        }
    }

    // Upstream's FormProcess.DataReceived: text without a line end shows the hidden box and puts the focus in it.
    private void OnInputRequested(object? sender, EventArgs e)
    {
        if (ShowPasswordInput == false)
        {
            ShowPasswordInput = null;
        }

        if (IsPasswordInputVisible)
        {
            PasswordInputFocusRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnActionsChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RepositoryOperationsViewModel.OutputLines):
                OnPropertyChanged(nameof(OutputLines));
                break;
            case nameof(RepositoryOperationsViewModel.OutputTitle):
            case nameof(RepositoryOperationsViewModel.OutputCaption):
            case nameof(RepositoryOperationsViewModel.OutputDirectory):
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(ShowsTerminal));
                break;
            case nameof(RepositoryOperationsViewModel.OutputProgress):
                OnPropertyChanged(nameof(Title));
                break;
            case nameof(RepositoryOperationsViewModel.KeepOutputOpen):
                OnPropertyChanged(nameof(ShowsKeepDialogOpen));
                break;
            case nameof(RepositoryOperationsViewModel.ErrorMessage):
                OnPropertyChanged(nameof(OutputLines));
                OnPropertyChanged(nameof(ShowsTerminal));
                break;
            case nameof(RepositoryOperationsViewModel.RemoteState):
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(OutputLines));
                OnPropertyChanged(nameof(ShowsTerminal));
                OnPropertyChanged(nameof(ShowsCommand));
                OnPropertyChanged(nameof(StateImage));
                OnPropertyChanged(nameof(IsRunning));
                OnPropertyChanged(nameof(IsPasswordInputVisible));
                AbortCommand.NotifyCanExecuteChanged();
                CloseCommand.NotifyCanExecuteChanged();
                SendInputCommand.NotifyCanExecuteChanged();

                // Upstream's Abort_Click closes the dialog too.
                if (_actions.RemoteState == RemoteOperationState.Cancelled
                    || (_actions.RemoteState == RemoteOperationState.Succeeded && _preferences.CloseProcessDialog
                                                                               && !_actions.KeepOutputOpen))
                {
                    Host.Close(null);
                }

                break;
        }
    }
}
