using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using GitExtensions.Extensibility.Plugins;
using GitExtensions.Xplat.App;
using GitExtensions.Xplat.Core.Avatars;
using GitExtensions.Xplat.Core.BuildServer;
using GitExtensions.Xplat.Core.Operations;
using GitExtensions.Xplat.Core.Plugins;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Scripts;
using GitExtensions.Xplat.Core.Settings;
using GitExtensions.Xplat.Core.Spelling;

[assembly: AvaloniaTestApplication(typeof(GitExtensions.Xplat.App.Tests.TestAppBuilder))]

namespace GitExtensions.Xplat.App.Tests;

public static class TestAppBuilder
{
    /// <summary>
    ///  The preferences the windows see during the tests; a test may change them and reset them afterwards.
    /// </summary>
    /// <remarks>
    ///  The file history shows in its own window: in the main window it would start the app again.
    /// </remarks>
    public static InMemoryAppPreferences Preferences { get; } = new()
    {
        CloseProcessDialog = true, UseBrowseForFileHistory = false,
    };

    public static InMemoryRemoteUrlHistory RemoteUrls { get; } = new();

    /// <summary>
    ///  The merge dialog's settings during the tests, so no test writes the user's global settings.
    /// </summary>
    public static InMemoryMergeSettingsStore MergeSettings { get; } = new();

    /// <summary>
    ///  The Windows installation the windows see: by default, nothing installed and the install folder the app's.
    /// </summary>
    public static Core.Platform.InMemoryWindowsInstallation WindowsInstallation { get; private set; } = new();

    /// <summary>
    ///  The git config the windows see during the tests, so no test writes the user's global git config.
    /// </summary>
    public static FakeGitConfigService GitConfig { get; } = new();

    /// <summary>
    ///  Window sizes and positions during the tests, so no test writes the user's WindowPositions.xml.
    /// </summary>
    public static InMemoryWindowPlacementStore WindowPlacements { get; } = new();

    /// <summary>
    ///  Splitter positions during the tests, so no test writes the user's GitExtensions.settings, and no test's saved
    ///  positions reach the next one.
    /// </summary>
    public static TestSplitterStore Splitters { get; } = new();

    /// <summary>
    ///  The user scripts during the tests, so no test reads or writes the user's scripts.
    /// </summary>
    public static InMemoryScriptStore Scripts { get; } = new();

    /// <summary>
    ///  The plugin settings the Settings window edits during the tests, so no test writes the user's settings files.
    /// </summary>
    public static InMemorySettingsSource PluginSettings { get; private set; } = new();

    /// <summary>
    ///  The settings file the revision link definitions go to during the tests; <see cref="UseRevisionLinks"/> starts a new one.
    /// </summary>
    public static string RevisionLinksFile { get; private set; } = "";

    /// <summary>
    ///  Gives the windows an empty settings file of their own for revision links.
    /// </summary>
    public static void UseRevisionLinks()
    {
        RevisionLinksFile = Path.Combine(Path.GetTempPath(), $"xplat-links-{Guid.NewGuid():N}.settings");
        AppServices.RevisionLinks = new FileRevisionLinkStore(RevisionLinksFile);
    }

    /// <summary>
    ///  Gives the windows <paramref name="plugins"/> and empty plugin settings; with no plugins, as at the start, none load.
    /// </summary>
    public static void UsePlugins(params IGitPlugin[] plugins)
    {
        AppServices.Plugins = new FixedPluginCatalog(plugins);
        PluginSettings = new InMemorySettingsSource();
        AppServices.PluginSettings = new InMemoryPluginSettingsStore(PluginSettings);
    }

    /// <summary>
    ///  Gives the windows <paramref name="installation"/> as what the Windows installer registered.
    /// </summary>
    public static void UseWindowsInstallation(Core.Platform.InMemoryWindowsInstallation installation)
    {
        WindowsInstallation = installation;
        AppServices.WindowsInstallation = installation;
    }

    /// <summary>
    ///  Nothing installed, and the install folder the app's own, so the Checklist's install row is right.
    /// </summary>
    public static Core.Platform.InMemoryWindowsInstallation NewInstallation()
        => new() { InstallDir = TestCurrentDirectory, AppDirectory = TestCurrentDirectory };

    /// <summary>
    ///  Gives the windows <paramref name="catalog"/> as the build server plugins, and credentials kept in memory.
    /// </summary>
    public static void UseBuildServers(IBuildServerCatalog catalog)
    {
        AppServices.BuildServers = catalog;
        AppServices.BuildServerCredentials = new SessionBuildServerCredentialStore();
    }

    /// <summary>
    ///  The avatar images the tests offer, by address.
    /// </summary>
    public static FakeAvatarDownloader AvatarDownloads { get; } = new();

    /// <summary>
    ///  An empty folder outside any repository, the tests' current directory.
    /// </summary>
    public static string TestCurrentDirectory { get; } =
        Path.Combine(Path.GetTempPath(), "xplat-app-tests-cwd-" + Guid.NewGuid().ToString("N"));

    public static string AvatarCacheFolder { get; } =
        Path.Combine(Path.GetTempPath(), "xplat-avatars-" + Guid.NewGuid().ToString("N"));

    public static AppBuilder BuildAvaloniaApp()
    {
        // A git command run without a repository (a plugin acting after an open failed) runs in the current directory, so it
        // must never be the repository the tests are started from: a failed run once fetched a branch and set a proxy there.
        // git does not look for a repository above the temporary folder either (the test repositories are inside it).
        Directory.CreateDirectory(TestCurrentDirectory);
        Environment.CurrentDirectory = TestCurrentDirectory;
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES",
            Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar));

        // No plugin from the folder next to the test host is loaded, and plugin settings stay in memory.
        UsePlugins();
        UseRevisionLinks();

        // Replaced before the app starts, so no window ever touches the user's settings file.
        AppServices.RecentRepositories = new InMemoryRecentRepositoryStore();
        AppServices.RemoteUrls = RemoteUrls;
        AppServices.MergeSettings = MergeSettings;
        AppServices.Preferences = Preferences;

        // A user who has chosen a language, so the main window does not ask for one first (upstream's FormChooseTranslation).
        Preferences.Translation = ChooseTranslationWindow.English;
        AppServices.GitConfig = GitConfig;
        AppServices.WindowPlacements = WindowPlacements;
        AppServices.Splitters = Splitters;

        // The test host is not the app, so git must never be told to start it as an editor.
        AppServices.EditorCommand = null;
        AppServices.AskPassExecutable = null;
        AppServices.DiffMergeTools = new FixedDiffMergeToolCatalog();
        AppServices.MacApplicationFolders = [];
        AppServices.LinuxProgramFolders = [];

        // No terminal program, whatever this computer has; a test of the Console tab brings its own.
        AppServices.ConsoleEmulators = [];
        UseWindowsInstallation(NewInstallation());
        AppServices.Scripts = Scripts;

        // Avatars are never downloaded and their cache is a folder of the run's own.
        AppServices.Avatars = new AvatarService(() => Preferences.Avatars, AvatarCacheFolder, AvatarDownloads);

        // No build server plugin from the folder next to the test host, and no credentials written to the user's storage.
        UseBuildServers(new FixedBuildServerCatalog());

        // Upstream's English texts, whatever language the user's settings file has; a test may choose one and reset it.
        GitCommands.AppSettings.CurrentTranslation = "";

        // Upstream's dictionaries are copied next to the app; words added to a dictionary are not written to the user's word
        // list, which lives in the user's application data folder.
        AppServices.DictionaryFolder = Path.Combine(AppContext.BaseDirectory, "Dictionaries");
        AppServices.NewSpellChecker = () => new CommitSpellChecker(AppServices.DictionaryFolder, enableUserFile: false);

        // Upstream's theme files are copied next to the app; no user themes, so the user's own never change a test.
        AppServices.Themes = new UpstreamThemeService(new AppThemePaths(
            Path.Combine(AppContext.BaseDirectory, "Themes"),
            Path.Combine(Path.GetTempPath(), "xplat-no-user-themes")));
        return AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}

/// <summary>
///  git config values in memory, by scope and key.
/// </summary>
public sealed class FakeGitConfigService : IGitConfigService
{
    private readonly Dictionary<(ConfigScope, string), string> _values = [];
    private readonly Dictionary<(ConfigScope, string), List<string>> _multiValues = [];

    // As git, the effective value is the repository's, else the global, else the system one.
    public Task<string> GetAsync(ConfigScope scope, string key, string? repositoryPath = null)
        => Task.FromResult(scope == ConfigScope.Effective
            ? new[] { ConfigScope.Local, ConfigScope.Global, ConfigScope.System }
                .Select(level => _values.GetValueOrDefault((level, key), ""))
                .FirstOrDefault(value => value.Length > 0) ?? ""
            : _values.GetValueOrDefault((scope, key), ""));

    public Task<IReadOnlyList<string>> GetAllAsync(ConfigScope scope, string key, string? repositoryPath = null)
        => Task.FromResult<IReadOnlyList<string>>(
            _multiValues.TryGetValue((scope, key), out List<string>? values) ? values
            : _values.TryGetValue((scope, key), out string? value) ? [value]
            : []);

    /// <summary>
    ///  Gives <paramref name="key"/> several values, as git keeps for <c>credential.helper</c>.
    /// </summary>
    public void SetMultiple(ConfigScope scope, string key, params string[] values)
    {
        _multiValues[(scope, key)] = [.. values];
        _values[(scope, key)] = values[^1];
    }

    public Task SetAsync(ConfigScope scope, string key, string value, string? repositoryPath = null)
    {
        if (value.Length == 0)
        {
            _values.Remove((scope, key));
        }
        else
        {
            _values[(scope, key)] = value;
        }

        return Task.CompletedTask;
    }

    public void Set(ConfigScope scope, string key, string value) => _values[(scope, key)] = value;

    public string Get(ConfigScope scope, string key) => _values.GetValueOrDefault((scope, key), "");

    public void Clear()
    {
        _values.Clear();
        _multiValues.Clear();
    }
}

/// <summary>
///  A fixed list of tools, so the settings tests do not depend on what is installed on the machine.
/// </summary>
/// <summary>
///  Splitter positions a test sets up, and the ones windows saved. Saves are only recorded, so they never reach a later
///  test.
/// </summary>
public sealed class TestSplitterStore : ISplitterStore
{
    private readonly Dictionary<string, SplitterSettings> _stored = [];

    public Dictionary<string, SplitterSettings> Saved { get; } = [];

    /// <summary>
    ///  Sets what <see cref="Load"/> returns for upstream's <paramref name="form"/> and <paramref name="name"/>.
    /// </summary>
    public void Store(string form, string name, SplitterSettings settings) => _stored[$"{form}.{name}"] = settings;

    public void Clear()
    {
        _stored.Clear();
        Saved.Clear();
    }

    public SplitterSettings Load(string form, string name)
        => _stored.GetValueOrDefault($"{form}.{name}") ?? SplitterSettings.None;

    public void Save(string form, string name, int size, int dpi, int distance, bool panel1Collapsed,
        bool panel2Collapsed)
        => Saved[$"{form}.{name}"] = new SplitterSettings(size, dpi, distance, panel1Collapsed, panel2Collapsed);
}

public sealed class FixedDiffMergeToolCatalog : IDiffMergeToolCatalog
{
    public int Generation { get; private set; }

    public Task ClearAsync()
    {
        Generation++;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> GetAvailableAsync(bool diff, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(diff ? ["meld", "vscode"] : ["kdiff3", "meld"]);
}

/// <summary>
///  Avatar images by address, and the addresses asked for.
/// </summary>
public sealed class FakeAvatarDownloader : IAvatarDownloader
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Uri, byte[]> _images = new();

    public System.Collections.Concurrent.ConcurrentQueue<Uri> Requests { get; } = new();

    public void Offer(Uri uri, byte[] image) => _images[uri] = image;

    public Task<byte[]?> DownloadAsync(Uri uri)
    {
        Requests.Enqueue(uri);
        return Task.FromResult(_images.TryGetValue(uri, out byte[]? image) ? image : null);
    }
}
