using System.Drawing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitCommands;
using GitCommands.Git;
using MessageBoxIcon = System.Windows.Forms.MessageBoxIcon;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  A row of the Checklist page, in upstream's colors for its state.
/// </summary>
public sealed class ChecklistRow(ChecklistEntry entry, Color background)
{
    public ChecklistEntry Entry { get; } = entry;

    public ChecklistItem Item => Entry.Item;

    public string Text => Entry.Text;

    public Color Background { get; } = background;

    public Color Foreground { get; } = SettingsChecklist.TextColor(background);

    /// <summary>
    ///  True when the row has a Repair button: the setting is not right.
    /// </summary>
    public bool NeedsRepair => Entry.State != ChecklistState.Set;
}

/// <summary>
///  What <see cref="ChecklistPageViewModel"/> asks of the settings window.
/// </summary>
public sealed record ChecklistPageServices
{
    /// <summary>
    ///  What the checks look at (<see cref="ChecklistFactsReader"/>).
    /// </summary>
    public required Func<Task<ChecklistFacts>> ReadFacts { get; init; }

    /// <summary>
    ///  Completes the facts with the tools git itself knows (<see cref="ChecklistFactsReader.AskGitForToolsAsync"/>); null
    ///  when <see cref="ReadFacts"/> has them. git can take many seconds, so the rows show before.
    /// </summary>
    public Func<ChecklistFacts, Task<ChecklistFacts>>? AskGitForTools { get; init; }

    /// <summary>
    ///  Stores the window's values (Apply), as "Save and rescan" does first.
    /// </summary>
    public required Func<Task> Save { get; init; }

    /// <summary>
    ///  Shows the page of upstream's page type, where a setting is fixed.
    /// </summary>
    public required Action<string> GoToPage { get; init; }

    /// <summary>
    ///  Upstream's FormChooseTranslation; the settings are stored and checked again after it.
    /// </summary>
    public required Func<Task> ChooseLanguage { get; init; }

    public required Func<Uri, Task> OpenUri { get; init; }

    /// <summary>
    ///  The editor background of a dark theme, toward which upstream dims the rows' colors; null in a light theme.
    /// </summary>
    public Func<Color?> DarkBackground { get; init; } = () => null;

    /// <summary>
    ///  Upstream's <c>CheckSettings</c>, which the "Check settings at startup" box shows.
    /// </summary>
    public Func<bool> ReadCheckAtStartup { get; init; } = () => false;

    /// <summary>
    ///  Stores upstream's <c>CheckSettings</c>; as upstream, the box writes it at once.
    /// </summary>
    public Action<bool> WriteCheckAtStartup { get; init; } = _ => { };

    /// <summary>
    ///  The install folder and shell extension the Windows rows repair.
    /// </summary>
    public Platform.IWindowsInstallation Installation { get; init; } = new Platform.InMemoryWindowsInstallation();

    /// <summary>
    ///  Upstream's own repairs on Windows: finds git, the linux tools (sh) or PuTTY for the row's setting and puts what it
    ///  found on the window's page; null when it found nothing (for the ssh row, also when PuTTY is not the client). Without
    ///  it, as off Windows, Repair shows the page.
    /// </summary>
    public Func<ChecklistItem, Task<string?>>? Locate { get; init; }

    /// <summary>
    ///  Shows upstream's message after a repair: its text and caption, already translated.
    /// </summary>
    public Func<string, string, MessageBoxIcon, Task> ShowMessage { get; init; } = (_, _, _) => Task.CompletedTask;

    /// <summary>
    ///  Upstream's translation of an English text.
    /// </summary>
    public Func<string, string> Translate { get; init; } = text => text;

    public required Action<Exception> ShowError { get; init; }
}

/// <summary>
///  Upstream's <c>ChecklistSettingsPage</c>: the basic settings checked each time the page shows, a row per check, and the
///  Repair buttons that show the page to fix a setting on.
/// </summary>
public sealed partial class ChecklistPageViewModel(ChecklistPageServices services) : ObservableObject
{
    private const string GitPage = "GitSettingsPage";

    private int _run;

    /// <summary>
    ///  The rows, once the checks ran.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Entries))]
    public partial IReadOnlyList<ChecklistRow> Rows { get; private set; } = [];

    public IReadOnlyList<ChecklistEntry> Entries => [.. Rows.Select(row => row.Entry)];

    /// <summary>
    ///  True when every checked setting is right.
    /// </summary>
    [ObservableProperty]
    public partial bool IsValid { get; private set; }

    /// <summary>
    ///  Upstream's "Check settings at startup" box.
    /// </summary>
    [ObservableProperty]
    public partial bool CheckAtStartup { get; set; } = services.ReadCheckAtStartup();

    /// <summary>
    ///  Runs the checks; a run started later wins over this one. A tool that upstream has no command for shows as wrong, as
    ///  upstream shows it, until git has said that it knows the tool.
    /// </summary>
    public async Task RunAsync()
    {
        int run = ++_run;
        ChecklistFacts facts = await services.ReadFacts();
        if (run != _run)
        {
            return;
        }

        Show(facts);
        if (services.AskGitForTools is { } askGitForTools && facts.HasToolWithoutCommand)
        {
            // Not awaited: "Save and rescan" and Repair are done once the rows show.
            _ = GuardAsync(() => AskGitAsync(askGitForTools, facts, run));
        }
    }

    private async Task AskGitAsync(Func<ChecklistFacts, Task<ChecklistFacts>> askGitForTools, ChecklistFacts facts, int run)
    {
        ChecklistFacts complete = await askGitForTools(facts);
        if (run == _run && complete != facts)
        {
            Show(complete);
        }
    }

    private void Show(ChecklistFacts facts)
    {
        IReadOnlyList<ChecklistEntry> entries = SettingsChecklist.Check(facts);
        Color? darkBackground = services.DarkBackground();
        IsValid = SettingsChecklist.IsValid(facts, entries);
        CheckAtStartup = SettingsChecklist.CheckAtStartupAfter(IsValid, services.ReadCheckAtStartup());
        Rows = [.. entries.Select(entry => new ChecklistRow(entry, SettingsChecklist.RowColor(entry.State, darkBackground)))];
    }

    /// <summary>
    ///  Runs the checks without waiting for them, as the page shows; an error is shown on the window.
    /// </summary>
    public void Start() => _ = GuardAsync(RunAsync);

    // Upstream's SaveAndRescan_Click: the window's values are stored first, so the checks see them.
    [RelayCommand]
    private Task SaveAndRescanAsync() => GuardAsync(SaveAndRescanCoreAsync);

    // Upstream repairs some settings itself (locating git, PuTTY or sh) and shows the page of the others; here each shows
    // its page, and the tools rescan once one is chosen. Upstream's rows are flat buttons that repair as Repair does.
    [RelayCommand]
    private Task RepairAsync(ChecklistRow row) => GuardAsync(async () =>
    {
        switch (row.Item)
        {
            case ChecklistItem.Git when services.Locate is { } locate:
                await LocateAsync(locate, row.Item, Platform.WindowsGit.GitCanBeRun,
                    [Platform.WindowsGit.SolveGitCommandFailed1, Platform.WindowsGit.SolveGitCommandFailed2],
                    Platform.WindowsGit.LocateGitCaption);
                break;
            case ChecklistItem.LinuxTools when services.Locate is { } locate:
                await LocateAsync(locate, row.Item, Platform.WindowsGit.ShCanBeRun,
                    [Platform.WindowsGit.LinuxToolsNotFound1, Platform.WindowsGit.LinuxToolsNotFound2],
                    Platform.WindowsGit.LocateLinuxToolsCaption);
                break;
            case ChecklistItem.Git or ChecklistItem.LinuxTools:
                services.GoToPage(GitPage);
                break;
            case ChecklistItem.UserName:
                services.GoToPage("GitConfigSettingsPage");
                break;
            case ChecklistItem.MergeTool or ChecklistItem.DiffTool:
                if (row.Text is SettingsChecklist.ConfigureMergeTool or SettingsChecklist.AdviceDiffToolConfiguration)
                {
                    services.GoToPage("GitConfigSettingsPage");
                }
                else
                {
                    await SaveAndRescanCoreAsync();
                }

                break;

            // Upstream's SshConfig_Click: PuTTY's programs are looked for first, and the page is shown when they are not
            // all found (upstream does not check again here).
            case ChecklistItem.Ssh:
                if (services.Locate is { } findPutty && await findPutty(ChecklistItem.Ssh) is not null)
                {
                    await services.ShowMessage(services.Translate(Platform.WindowsGit.PuttyFoundAuto),
                        Platform.WindowsGit.PuttyCaption, MessageBoxIcon.Information);
                }
                else
                {
                    services.GoToPage("SshSettingsPage");
                }

                break;
            case ChecklistItem.Language:
                // Upstream's translationConfig_Click.
                await services.ChooseLanguage();
                await SaveAndRescanCoreAsync();
                break;
            case ChecklistItem.CredentialWinStore:
                await services.OpenUri(new Uri(SettingsChecklist.CredentialWinStoreHelp));
                break;

            // Upstream's ShellExtensionsRegistered_Click and GitExtensionsInstall_Click: repaired here, then checked
            // again. regsvr32 waits for the elevation prompt, so it runs off the UI thread.
            case ChecklistItem.ShellExtension:
                try
                {
                    await Task.Run(services.Installation.RegisterShellExtension);
                }
                catch (OperationCanceledException)
                {
                }

                await RunAsync();
                break;
            case ChecklistItem.GitExtensionsInstall:
                services.Installation.SolveInstallDir();
                await RunAsync();
                break;
        }
    });

    // Upstream's GitFound_Click and GitBinFound_Click: what was found is said, then stored and checked again; when nothing
    // was found, the Git page shows. The git row shows that page either way.
    private async Task LocateAsync(Func<ChecklistItem, Task<string?>> locate, ChecklistItem item, string found,
        string[] notFound, string caption)
    {
        string translatedCaption = services.Translate(caption);
        if (await locate(item) is not { } result)
        {
            await services.ShowMessage(
                string.Join(Environment.NewLine, notFound.Select(services.Translate)), translatedCaption,
                MessageBoxIcon.Error);
            services.GoToPage(GitPage);
            return;
        }

        await services.ShowMessage(string.Format(services.Translate(found), result), translatedCaption,
            MessageBoxIcon.Information);
        if (item == ChecklistItem.Git)
        {
            services.GoToPage(GitPage);
        }

        await SaveAndRescanCoreAsync();
    }

    // Upstream's CheckAtStartup_CheckedChanged.
    partial void OnCheckAtStartupChanged(bool value) => services.WriteCheckAtStartup(value);

    private async Task SaveAndRescanCoreAsync()
    {
        await services.Save();
        await RunAsync();
    }

    private async Task GuardAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            services.ShowError(ex);
        }
    }
}

/// <summary>
///  Reads what upstream's checklist looks at: git, git config, the app's settings and the file system.
/// </summary>
public sealed class ChecklistFactsReader(
    IAppPreferences preferences,
    IGitConfigService gitConfig,
    IDiffMergeToolCatalog diffMergeTools,
    string? repositoryPath,
    bool isWindows)
{
    // Upstream's ConfigureMergeTool keys: the GUI tool first, then the plain one; the diff tool the same way, as the
    // browse window starts it.
    private static readonly string[] _mergeToolKeys = ["merge.guitool", "merge.tool"];
    private static readonly string[] _diffToolKeys = ["diff.guitool", "diff.tool"];

    /// <summary>
    ///  The version of a git command, or null when it is not found; the default asks git.
    /// </summary>
    public Func<string, GitVersion?> GitVersionOf { get; init; } = command =>
        XplatGitDiscovery.Discover(command) is { Status: not GitDiscoveryStatus.NotFound } git ? git.Version : null;

    public Func<string, string?> Environment { get; init; } = System.Environment.GetEnvironmentVariable;

    public Func<string, bool> FileExists { get; init; } = File.Exists;

    /// <summary>
    ///  The install folder and shell extension, read on Windows only.
    /// </summary>
    public Platform.IWindowsInstallation? Installation { get; init; }

    /// <summary>
    ///  Whether a debugger is attached, with which upstream accepts another install folder.
    /// </summary>
    public Func<bool> DebuggerAttached { get; init; } = () => System.Diagnostics.Debugger.IsAttached;

    /// <summary>
    ///  Everything the checks look at, git's own tools included.
    /// </summary>
    public async Task<ChecklistFacts> ReadAsync() => await AskGitForToolsAsync(await ReadWithoutGitsToolsAsync());

    /// <summary>
    ///  Completes <paramref name="facts"/> with whether git itself knows the tools that upstream has no command for. git's
    ///  tool list (<c>git mergetool --tool-help</c>) takes seconds, so it is asked only for those.
    /// </summary>
    public async Task<ChecklistFacts> AskGitForToolsAsync(ChecklistFacts facts)
    {
        // Side by side: git lists the merge tools and the diff tools apart.
        Task<bool> mergeTool = KnownToGitAsync(facts.MergeTool, facts.MergeToolCommand, diff: false);
        Task<bool> diffTool = KnownToGitAsync(facts.DiffTool, facts.DiffToolCommand, diff: true);
        return facts with { MergeToolKnownToGit = await mergeTool, DiffToolKnownToGit = await diffTool };

        async Task<bool> KnownToGitAsync(string? tool, string? command, bool diff)
            => ChecklistFacts.IsWithoutCommand(tool, command) &&
               (await diffMergeTools.GetAvailableAsync(diff)).Contains(tool);
    }

    /// <summary>
    ///  Everything but whether git itself knows the tools.
    /// </summary>
    public async Task<ChecklistFacts> ReadWithoutGitsToolsAsync()
    {
        string gitCommand = preferences.GitCommand;
        GitVersion? gitVersion = await Task.Run(() => GitVersionOf(gitCommand));
        string? mergeTool = await FirstSetAsync(_mergeToolKeys);
        string? diffTool = await FirstSetAsync(_diffToolKeys);
        string? mergeToolCommand = await ToolCommandAsync(mergeTool, diff: false);
        string? diffToolCommand = await ToolCommandAsync(diffTool, diff: true);
        return new ChecklistFacts
        {
            GitVersion = gitVersion,
            UserName = await GlobalAsync("user.name"),
            UserEmail = await GlobalAsync("user.email"),
            Editor = await ReadEditorAsync(),
            MergeTool = mergeTool,
            MergeToolCommand = mergeToolCommand,
            DiffTool = diffTool,
            DiffToolCommand = diffToolCommand,
            Translation = preferences.Translation,
            IsWindows = isWindows,
            LinuxToolsFound = isWindows && LinuxToolsFound(preferences.LinuxToolsDir),
            SshPath = preferences.SshPath,
            SshPathExists = FileExists(preferences.SshPath),
            PuttyFilesExist = FileExists(preferences.Plink) && FileExists(preferences.Puttygen) &&
                              FileExists(preferences.Pageant),
            CredentialHelper = await GlobalAsync("credential.helper"),
            Installation = isWindows && Installation is { } installation
                ? await Task.Run(() => ReadInstallation(installation))
                : null,
        };

        async Task<string?> FirstSetAsync(IEnumerable<string> keys)
        {
            foreach (string key in keys)
            {
                if (await EffectiveAsync(key) is { } value)
                {
                    return value;
                }
            }

            return null;
        }

        async Task<string?> ToolCommandAsync(string? tool, bool diff)
        {
            if (tool is null)
            {
                return null;
            }

            Dictionary<string, string?> values = [];
            foreach (string prefix in (string[])["difftool", "mergetool"])
            {
                foreach (string setting in (string[])["cmd", "path"])
                {
                    string key = $"{prefix}.{tool}.{setting}";
                    values[key] = await EffectiveAsync(key);
                }
            }

            // Upstream's tool list looks for the tool's program on disk.
            return await Task.Run(() =>
                SettingsChecklist.ToolCommand(tool, diff, key => values.GetValueOrDefault(key)));
        }
    }

    /// <summary>
    ///  The editor git uses, as upstream's <c>CommonLogic.GetGlobalEditor</c> finds it; null when there is none.
    /// </summary>
    public async Task<string?> ReadEditorAsync()
        => new[]
        {
            Environment("GIT_EDITOR"), await GlobalAsync("core.editor"), Environment("VISUAL"),
            Environment(StartupSettingsCheck.EditorVariable),
        }.FirstOrDefault(editor => !string.IsNullOrEmpty(editor));

    private async Task<string?> GlobalAsync(string key)
        => await gitConfig.GetAsync(ConfigScope.Global, key) is { Length: > 0 } value ? value : null;

    // The repository's value, or the global one, as git takes them (the system level aside).
    private async Task<string?> EffectiveAsync(string key)
        => repositoryPath is not null &&
           await gitConfig.GetAsync(ConfigScope.Local, key, repositoryPath) is { Length: > 0 } local
            ? local
            : await GlobalAsync(key);

    private InstallationFacts ReadInstallation(Platform.IWindowsInstallation installation)
    {
        string? installDir = installation.InstallDir;
        return new InstallationFacts(installDir, installation.AppDirectory,
            !string.IsNullOrEmpty(installDir) && Directory.Exists(installDir), DebuggerAttached(),
            installation.IsShellExtensionRegistered(), installation.ShellExtensionFilesExist());
    }

    // Upstream's CheckGitExe: sh in the linux tools folder or on the PATH.
    private bool LinuxToolsFound(string linuxToolsDir)
    {
        string[] names = ["sh.exe", "sh"];
        IEnumerable<string> folders = (Environment("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Prepend(linuxToolsDir);
        return folders.Where(folder => folder.Length > 0)
            .Any(folder => names.Any(name => FileExists(Path.Combine(folder, name))));
    }
}
