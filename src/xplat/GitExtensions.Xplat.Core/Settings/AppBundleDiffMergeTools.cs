namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  The diff and merge tools whose macOS program sits inside an application bundle. git finds tools only through
///  <c>PATH</c> and upstream looks only in Windows' program folders, so both miss a tool installed as just its app, such
///  as DiffMerge in <c>/Applications/DiffMerge.app</c>. git does not know <see cref="LibreMerge"/> at all.
/// </summary>
public static class AppBundleDiffMergeTools
{
    private const string ApplicationsFolder = "Applications";
    private const string SystemApplicationsFolder = "/Applications";

    // git's tool name, which off Windows is also upstream's file name for the tool, to its program inside the bundle. The
    // program's name keeps its case, as a case-sensitive volume needs it.
    private static readonly Dictionary<string, string> _programs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["diffmerge"] = "DiffMerge.app/Contents/MacOS/DiffMerge",
        [LibreMerge.ToolName] = "LibreMerge.app/Contents/MacOS/LibreMerge",
    };

    /// <summary>
    ///  The folders macOS installs applications to: the computer's, then the user's.
    /// </summary>
    public static IReadOnlyList<string> ApplicationFolders { get; } =
    [
        SystemApplicationsFolder,
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ApplicationsFolder),
    ];

    /// <summary>
    ///  The program of <paramref name="tool"/> inside its bundle in one of <paramref name="applicationFolders"/>, or
    ///  <see langword="null"/> when it is not installed so, is not such a tool, or <paramref name="isMacOS"/> is false.
    /// </summary>
    public static string? FindProgram(string tool, bool isMacOS, IEnumerable<string> applicationFolders)
    {
        if (!isMacOS || !_programs.TryGetValue(tool, out string? program))
        {
            return null;
        }

        return applicationFolders.Select(folder => Path.Join(folder, program)).FirstOrDefault(File.Exists);
    }

    /// <summary>
    ///  <paramref name="available"/>, then the bundled tools installed in <paramref name="applicationFolders"/> that it
    ///  does not have.
    /// </summary>
    public static IReadOnlyList<string> WithInstalled(IReadOnlyList<string> available, bool isMacOS,
        IEnumerable<string> applicationFolders)
        =>
        [
            .. available,
            .. _programs.Keys.Where(tool =>
                !available.Contains(tool, StringComparer.OrdinalIgnoreCase)
                && FindProgram(tool, isMacOS, applicationFolders) is not null),
        ];
}

/// <summary>
///  The settings page's tools: git's, and the installed ones that git cannot see: a Mac's bundled tools (see
///  <see cref="AppBundleDiffMergeTools"/>) and on Linux those git does not know (<see cref="LinuxDiffMergeTools"/>). Only the
///  page offers them: once chosen there, it saves the tool's path and command, and from then git lists the tool as
///  user-defined, so the diff menus and the conflicts window offer it too once they read git's list again, after the
///  settings window closes. Before that, git could not start it from those.
/// </summary>
public sealed class InstalledDiffMergeToolCatalog : IDiffMergeToolCatalog
{
    private readonly IDiffMergeToolCatalog _git;
    private readonly bool _isMacOS;
    private readonly IReadOnlyList<string> _applicationFolders;
    private readonly bool _isLinux;
    private readonly IReadOnlyList<string> _programFolders;

    public InstalledDiffMergeToolCatalog(IDiffMergeToolCatalog git, bool isMacOS, IReadOnlyList<string> applicationFolders,
        bool isLinux, IReadOnlyList<string> programFolders)
    {
        _git = git;
        _isMacOS = isMacOS;
        _applicationFolders = applicationFolders;
        _isLinux = isLinux;
        _programFolders = programFolders;
    }

    public int Generation => _git.Generation;

    public async Task<IReadOnlyList<string>> GetAvailableAsync(bool diff, CancellationToken cancellationToken = default)
        => LinuxDiffMergeTools.WithInstalled(
            AppBundleDiffMergeTools.WithInstalled(await _git.GetAvailableAsync(diff, cancellationToken), _isMacOS,
                _applicationFolders),
            _isLinux, _programFolders);

    public Task ClearAsync() => _git.ClearAsync();
}
