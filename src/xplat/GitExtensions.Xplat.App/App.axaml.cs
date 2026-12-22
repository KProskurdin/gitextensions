using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using GitCommands;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Ui;

namespace GitExtensions.Xplat.App;

public partial class App : Application
{
    // Upstream sets the documentation address once per process; the tests start the app again for each test.
    private static bool _documentationBaseUrlSet;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        AttachMacOSMenus();

        // Upstream 78e16775d: the text boxes' words stop at punctuation.
        TextBoxWordBoundaries.Register();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // The shared core marshals work onto the thread that created this context, i.e. the UI thread.
        GitUI.ThreadHelper.JoinableTaskContext = new Microsoft.VisualStudio.Threading.JoinableTaskContext();

        // Before any git command: upstream's default output encoding is a lazy that is not thread-safe, and the browse
        // window's first git commands run on two threads at once (GitOutputEncodingWarmUp; PLAN.md section 5, upstream defects).
        GitExtensions.Xplat.Core.Platform.GitOutputEncodingWarmUp.Run();

        // As upstream's Program.Main, which also sets the JoinableTaskContext first: with a new settings file LoadSettings
        // runs git for its version, and without the context that fails and leaves the version unknown until a restart.
        // Among others it fills AppSettings.AvailableEncodings, without which the viewer and the Git config page offer no
        // encoding at all.
        if (Program.LoadsSettings)
        {
            AppSettings.LoadSettings();
        }

        // As upstream at startup (Program.Main): the user manual's links need the version's documentation address.
        if (!_documentationBaseUrlSet)
        {
            AppSettings.SetDocumentationBaseUrl(AppSettings.ProductVersion);
            _documentationBaseUrlSet = true;
        }

        PluginAvatars.GetImage = (email, name, size) => AppServices.Avatars.GetImageAsync(email, name, size);
        ThemeApplier.Apply(AppServices.Preferences);
        FontApplier.Apply(AppServices.Preferences);
        FilePathTrimming.Apply(AppServices.Preferences);
        TextBoxSelection.Register();
        CheckBoxEnterKey.Register();
        ToolTipCloser.Register();
        ControlNames.Register();
        UpstreamGestureText.Register();
        DisabledImages.Register();

        // Upstream's translations: every window's texts that are upstream's English texts, when the window is shown (the
        // windows named after an upstream form translate themselves by their controls' names first).
        Control.LoadedEvent.AddClassHandler<Window>((window, _) =>
            GitExtensions.Xplat.Ui.UpstreamTranslation.ApplyByText(window));

        // As upstream at startup (AppSettings.LoadSettings): git uses the ssh client chosen on the SSH settings page.
        SshClients.Apply(AppServices.Preferences.SshPath);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // The prompt and editor windows decide the exit code git reads, so closing them must not end the app with 0
            // before their own shutdown runs.
            if (Program.AskPassPrompt is not null || Program.FileToEdit is not null || Program.Verb is not null)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            if (Program.AskPassPrompt is { } prompt)
            {
                AskPassWindow askPass = new(prompt);
                askPass.Closed += (_, _) =>
                {
                    // git and ssh read one line; a cancelled prompt exits with an error, which stops the operation.
                    if (askPass.Answer is { } answer)
                    {
                        Console.Out.WriteLine(answer);
                        Console.Out.Flush();
                    }

                    desktop.Shutdown(askPass.Answer is null ? 1 : 0);
                };
                desktop.MainWindow = askPass;
            }
            else if (Program.FileToEdit is { } file)
            {
                EditorWindow editor = new(file);
                editor.Closed += (_, _) => desktop.Shutdown(editor.Accepted ? 0 : -1);
                desktop.MainWindow = editor;
            }
            else if (Program.Verb is { } request && CommandLineVerbs.OpensNoWindow(request))
            {
                UiActions.Run(
                    async () => desktop.Shutdown(await CommandLineVerbs.RunWithoutWindowAsync(request,
                        Environment.CurrentDirectory, AppServices.GitConfig)),
                    ex =>
                    {
                        Console.Error.WriteLine(ex.Message);
                        desktop.Shutdown(CommandLine.FailedExitCode);
                    });
            }
            else if (Program.Verb is { } verb)
            {
                desktop.MainWindow = CommandLineVerbs.Open(verb, Environment.CurrentDirectory, FindGit(),
                    desktop.Shutdown);
            }
            else
            {
                // On macOS the system keeps one instance of the app, so its browse windows live in this process.
                BrowseWindows.InProcess = OperatingSystem.IsMacOS();
                BrowseWindows.Git = FindGit();
                desktop.MainWindow = new MainWindow(BrowseWindows.Git) { CheckSettingsAtStartup = true };
                SetUpMacOS(desktop);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static GitDiscoveryResult? FindGit()
    {
        // Upstream's Program.Main: SolveGitCommand at every start, which stores the command that runs. Upstream then asks
        // for git (LocateMissingGit) and exits without it; the shell's dashboard says git was not found.
        if (OperatingSystem.IsWindows())
        {
            string? command = Core.Platform.WindowsGit.SolveGitCommand(AppSettings.GitCommandValue, possibleNewPath: null,
                Core.Platform.WindowsGitLookup.System);
            if (command is null)
            {
                return new GitDiscoveryResult(GitDiscoveryStatus.NotFound, Command: null, Version: null);
            }

            if (command != AppSettings.GitCommandValue)
            {
                AppSettings.GitCommandValue = command;
            }

            return null;
        }

        GitDiscoveryResult result = XplatGitDiscovery.Discover(AppSettings.GitCommandValue);
        if (result.Status == GitDiscoveryStatus.Found && result.Command != AppSettings.GitCommandValue)
        {
            AppSettings.GitCommandValue = result.Command!;
        }

        return result;
    }
}
