using System.Reflection;
using System.Runtime.InteropServices;
using GitCommands;
using GitExtensions.XK.Core.Avatars;
using GitExtensions.XK.Core.BuildServer;
using GitExtensions.XK.Core.ConsoleEmulation;
using GitExtensions.XK.Core.Operations;
using GitExtensions.XK.Core.Platform;
using GitExtensions.XK.Core.Plugins;
using GitExtensions.XK.Core.Repository;
using GitExtensions.XK.Core.Scripts;
using GitExtensions.XK.Core.Settings;
using GitUI.Theming;

namespace GitExtensions.XK.App;

/// <summary>
///  The services the windows share that touch user state outside the repository. The app uses the persistent ones; the
///  headless tests replace them before any window is created, so a test run never writes the user's settings.
/// </summary>
public static class AppServices
{
    private static IRecentRepositoryStore? _recentRepositories;
    private static IAppPreferences? _preferences;
    private static IWindowPlacementStore? _windowPlacements;
    private static ICommitMessageStore? _commitMessages;
    private static IAppThemeService? _themes;
    private static IThemePathProvider? _themePaths;
    private static string? _dictionaryFolder;
    private static OutputHistory? _outputHistory;
    private static IReadOnlyList<ConsoleEmulator>? _consoleEmulators;
    private static IScriptStore? _scripts;
    private static AvatarService? _avatars;

    /// <summary>
    ///  Upstream's avatar providers, with its cache folder (<c>AppSettings.AvatarImageCachePath</c>) and the avatar
    ///  settings of <see cref="Preferences"/>. Tests replace it with one that does not download.
    /// </summary>
    public static AvatarService Avatars
    {
        get => _avatars ??= new AvatarService(() => Preferences.Avatars, GitCommands.AppSettings.AvatarImageCachePath,
            new HttpAvatarDownloader(), GitCommands.AppSettings.AvatarCacheSize.Value);
        set => _avatars = value;
    }

    /// <summary>
    ///  The user scripts, in upstream's <c>ownScripts</c> setting. Created on first use, like the other settings stores.
    /// </summary>
    public static IScriptStore Scripts
    {
        get => _scripts ??= new UpstreamScriptStore();
        set => _scripts = value;
    }

    /// <summary>
    ///  The plugins, loaded by upstream's MEF host from the Plugins folder next to the app and the user's plugins folder.
    ///  Tests replace it, so they never load the plugins copied next to the test host.
    /// </summary>
    public static IPluginCatalog Plugins { get; set; } = new UpstreamPluginCatalog();

    /// <summary>
    ///  Where the Settings window reads and writes plugin settings: upstream's GitExtensions.settings files.
    /// </summary>
    public static IPluginSettingsStore PluginSettings { get; set; } = new UpstreamPluginSettingsStore();

    /// <summary>
    ///  Where the revision link definitions are read and written: upstream's GitExtensions.settings files.
    /// </summary>
    /// <remarks>
    ///  The same repository settings hold the build server integration settings, which the grid and the Settings window read
    ///  through this store too.
    /// </remarks>
    public static IRevisionLinkStore RevisionLinks { get; set; } = new UpstreamRevisionLinkStore();

    /// <summary>
    ///  The build server plugins (adapters, settings controls, auto-detectors). Tests replace it, so they never load the
    ///  plugins copied next to the test host.
    /// </summary>
    public static IBuildServerCatalog BuildServers { get; set; } = new UpstreamBuildServerCatalog();

    /// <summary>
    ///  Where the build server credentials are kept (BuildServerCredentialStores).
    /// </summary>
    public static IBuildServerCredentialStore BuildServerCredentials { get; set; } = BuildServerCredentialStores.ForCurrentOs();

    /// <summary>
    ///  The recent repositories list. Created on first use, because the settings store reads the settings file.
    /// </summary>
    public static IRecentRepositoryStore RecentRepositories
    {
        get => _recentRepositories ??= new SettingsRecentRepositoryStore();
        set => _recentRepositories = value;
    }

    /// <summary>
    ///  The settings level last chosen on each settings page, which the settings windows share while the app runs, as
    ///  upstream's is static.
    /// </summary>
    public static SettingsLevelMemory SettingsLevels { get; set; } = new();

    /// <summary>
    ///  The URLs of remotes used before (upstream's remote history), which the remotes window adds to.
    /// </summary>
    public static IRemoteUrlHistory RemoteUrls { get; set; } = new UpstreamRemoteUrlHistory();

    /// <summary>
    ///  The merge dialog's repository settings (upstream's NoFastForwardMerge and merge log settings).
    /// </summary>
    public static IMergeSettingsStore MergeSettings { get; set; } = new UpstreamMergeSettingsStore();

    /// <summary>
    ///  The app preferences, stored under the upstream setting keys. Created on first use, like the recent list.
    /// </summary>
    public static IAppPreferences Preferences
    {
        get => _preferences ??= new SettingsAppPreferences();
        set => _preferences = value;
    }

    /// <summary>
    ///  git config access. Tests replace it so they never write the user's global git config.
    /// </summary>
    public static IGitConfigService GitConfig { get; set; } = new GitConfigService();

    /// <summary>
    ///  Whether a git command answers. Tests replace it to see the page without git.
    /// </summary>
    public static Func<string?, Task<bool>> CanFindGit { get; set; } = GitConfigChoices.CanFindGitAsync;

    /// <summary>
    ///  The diff and merge tools git can start on this computer. Tests replace it, because the list depends on the machine.
    /// </summary>
    public static IDiffMergeToolCatalog DiffMergeTools { get; set; } = new GitDiffMergeToolCatalog();

    /// <summary>
    ///  The folders the settings page looks in for diff and merge tools installed on a Mac as only their app, which git
    ///  cannot see (<see cref="AppBundleDiffMergeTools"/>). Tests replace it, because what is installed depends on the
    ///  machine.
    /// </summary>
    public static IReadOnlyList<string> MacApplicationFolders { get; set; } = AppBundleDiffMergeTools.ApplicationFolders;

    /// <summary>
    ///  The same on Linux, for the tools git does not know (<see cref="LinuxDiffMergeTools"/>).
    /// </summary>
    public static IReadOnlyList<string> LinuxProgramFolders { get; set; } = LinuxDiffMergeTools.ProgramFolders;

    /// <summary>
    ///  What upstream's Windows installer registered: the install folder and the Explorer shell extension. Nothing is
    ///  installed on the other systems. Tests replace it, so they never read or change the machine's registration.
    /// </summary>
    public static IWindowsInstallation WindowsInstallation { get; set; } =
        OperatingSystem.IsWindows() ? new WindowsInstallation() : new InMemoryWindowsInstallation();

    /// <summary>
    ///  The terminal programs the browse window's Console tab can run, found once as upstream's registry finds them: none
    ///  off x64 Windows. Tests replace it.
    /// </summary>
    public static IReadOnlyList<ConsoleEmulator> ConsoleEmulators
    {
        get => _consoleEmulators ??= ConsoleEmulator.Available(OperatingSystem.IsWindows(),
            RuntimeInformation.OSArchitecture, AppContext.BaseDirectory, PathUtil.TryFindShellPath);
        set => _consoleEmulators = value;
    }

    /// <summary>
    ///  Upstream's CSS themes: the built-in ones next to the app and the user's own. Created on first use, because finding
    ///  the user's folder reads the settings.
    /// </summary>
    public static IAppThemeService Themes
    {
        get => _themes ??= new UpstreamThemeService(ThemePaths);
        set => _themes = value;
    }

    /// <summary>
    ///  Upstream's <c>ThemePathProvider</c>: the built-in themes' folder and the user's (null for a portable app). Created on
    ///  first use, as <see cref="Themes"/>.
    /// </summary>
    public static IThemePathProvider ThemePaths
    {
        get => _themePaths ??= AppThemePaths.Default();
        set => _themePaths = value;
    }

    /// <summary>
    ///  Upstream's output history, one for the app, of <c>OutputHistoryDepth</c> entries as the setting is when it is first
    ///  needed (upstream reads it at start). As upstream's, it also records the trace output: everything in a release build,
    ///  only exceptions and <c>DebugHelper.Trace</c> messages in a debug one.
    /// </summary>
    public static OutputHistory OutputHistory
    {
        get => _outputHistory ??= CreateOutputHistory(Preferences.OutputHistoryDepth);
        set => _outputHistory = value;
    }

    /// <summary>
    ///  Upstream's <c>AppSettings.GetDictionaryDir</c>: the spelling dictionaries in the Dictionaries folder next to the app.
    ///  The rule is repeated, as <c>AppThemePaths</c> repeats the themes', because upstream's asserts the name of
    ///  the app's .exe and throws off Windows.
    /// </summary>
    public static string DictionaryFolder
    {
        get => _dictionaryFolder ??= Path.Combine(AppContext.BaseDirectory, "Dictionaries");
        set => _dictionaryFolder = value;
    }

    /// <summary>
    ///  Makes a commit message box's spelling checker (one per box, as upstream's), which keeps the words added to the
    ///  dictionary in NetSpell's user word list.
    /// </summary>
    public static Func<Core.Spelling.CommitSpellChecker> NewSpellChecker { get; set; } =
        () => new Core.Spelling.CommitSpellChecker(DictionaryFolder);

    /// <summary>
    ///  Reads the commit message auto-completion's words of a repository's changes; a test can hold them back.
    /// </summary>
    public static Func<string, CancellationToken, Task<IReadOnlyList<GitUI.AutoCompletion.AutoCompleteWord>>>
        LoadAutoCompleteWords { get; set; } = CommitMessageAutoCompletion.LoadWordsAsync;

    /// <summary>
    ///  The platform's file manager, for upstream's "show in file explorer" commands.
    /// </summary>
    public static IFileManager FileManager { get; set; } =
        new SystemFileManager(new SystemProcessLauncher(), HostPlatform.Current);

    private static OutputHistory CreateOutputHistory(int depth)
    {
        OutputHistory history = new(depth);
        if (PluginServices.Container.GetService(typeof(GitExtUtils.ISubscribableTraceListener)) is GitExtUtils.ISubscribableTraceListener traces)
        {
            traces.TraceReceived += (in string message) =>
            {
#if DEBUG
                // Upstream's ServiceContainerRegistry: not the noisy Debug.Write output.
                const char noBreakSpace = '\u00a0';
                if (!message.Contains("Exception", StringComparison.Ordinal) && !message.Contains($":{noBreakSpace}", StringComparison.Ordinal))
                {
                    return;
                }
#endif
                history.Record(message, DateTime.Now);
            };
        }

        return history;
    }

    /// <summary>
    ///  Window sizes and positions, in upstream's WindowPositions.xml. Created on first use.
    /// </summary>
    public static IWindowPlacementStore WindowPlacements
    {
        get => _windowPlacements ??= WindowPositionsFileStore.Default();
        set => _windowPlacements = value;
    }

    /// <summary>
    ///  Splitter positions, in upstream's SplitterManager keys of GitExtensions.settings.
    /// </summary>
    public static ISplitterStore Splitters { get; set; } = new UpstreamSplitterStore();

    /// <summary>
    ///  The command git runs to edit a rebase todo list or a message: this app with the <c>fileeditor</c> verb. Tests
    ///  replace it, because the test host is not the app; null turns interactive rebase off.
    /// </summary>
    public static string? EditorCommand { get; set; } = DefaultEditorCommand();

    /// <summary>
    ///  The program ssh and git start to ask for a passphrase or password: this app (see <see cref="GitAskPass"/>). Null
    ///  when the app runs under the <c>dotnet</c> host, because <c>SSH_ASKPASS</c> must name one executable; tests set it
    ///  to null too.
    /// </summary>
    public static string? AskPassExecutable { get; set; } = DefaultAskPassExecutable();

    /// <summary>
    ///  The prepared commit message, kept where upstream keeps it (.git/COMMITMESSAGE).
    /// </summary>
    public static ICommitMessageStore CommitMessages
    {
        get => _commitMessages ??= new UpstreamCommitMessageStore();
        set => _commitMessages = value;
    }

    private static string? DefaultAskPassExecutable()
        => AppExecutable.Current is { } process
           && !string.Equals(Path.GetFileNameWithoutExtension(process), "dotnet", StringComparison.OrdinalIgnoreCase)
            ? process
            : null;

    // A single-file app has no assembly location; it then runs as its own host, which is all the command needs.
    private static string? DefaultEditorCommand()
    {
        string? entryAssembly = Assembly.GetEntryAssembly()?.Location;
        return AppExecutable.Current is { } process
            ? GitEditorCommand.Build(process, string.IsNullOrEmpty(entryAssembly) ? null : entryAssembly)
            : null;
    }
}
