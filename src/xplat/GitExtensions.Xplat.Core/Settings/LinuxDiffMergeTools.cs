namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  The diff and merge tools that git does not know, on Linux: a command on the <c>PATH</c>, or an AppImage there or in
///  <c>~/Applications</c>, where AppImage installers (Homebrew, AppImageLauncher) put them.
/// </summary>
public static class LinuxDiffMergeTools
{
    private const string PathVariable = "PATH";
    private const string ApplicationsFolder = "Applications";

    // The tool's name, to its command and the file names of its AppImage, which carry a version as downloaded.
    private static readonly Dictionary<string, (string Command, string AppImages)> _programs =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [LibreMerge.ToolName] = ("libremerge", "LibreMerge*.AppImage"),
        };

    /// <summary>
    ///  The folders programs are looked for in: those of the <c>PATH</c>, then the user's applications.
    /// </summary>
    public static IReadOnlyList<string> ProgramFolders { get; } =
    [
        .. (Environment.GetEnvironmentVariable(PathVariable) ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(Path.IsPathRooted),
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ApplicationsFolder),
    ];

    /// <summary>
    ///  The program of <paramref name="tool"/> in <paramref name="programFolders"/>: its command in any of them, else the
    ///  newest AppImage of the first that has one. <see langword="null"/> when none may be run, it is not such a tool, or
    ///  <paramref name="isLinux"/> is false.
    /// </summary>
    public static string? FindProgram(string tool, bool isLinux, IReadOnlyList<string> programFolders)
    {
        if (!isLinux || !_programs.TryGetValue(tool, out (string Command, string AppImages) program))
        {
            return null;
        }

        return programFolders.Select(folder => Path.Join(folder, program.Command)).FirstOrDefault(CanRun)
            ?? programFolders.Select(folder => FindAppImage(folder, program.AppImages))
                .FirstOrDefault(appImage => appImage is not null);
    }

    /// <summary>
    ///  <paramref name="available"/>, then the tools found in <paramref name="programFolders"/> that it does not have.
    /// </summary>
    public static IReadOnlyList<string> WithInstalled(IReadOnlyList<string> available, bool isLinux,
        IReadOnlyList<string> programFolders)
        =>
        [
            .. available,
            .. _programs.Keys.Where(tool =>
                !available.Contains(tool, StringComparer.OrdinalIgnoreCase)
                && FindProgram(tool, isLinux, programFolders) is not null),
        ];

    private static string? FindAppImage(string folder, string pattern)
    {
        try
        {
            return new DirectoryInfo(folder).EnumerateFiles(pattern)
                .Where(file => CanRun(file.FullName))
                .MaxBy(file => file.LastWriteTimeUtc)?.FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A folder of the PATH need not exist or be readable.
            return null;
        }
    }

    // A downloaded AppImage cannot be run until the user allows it (chmod +x), and git would fail to start it.
    private static bool CanRun(string path)
        => !OperatingSystem.IsWindows()
            && File.Exists(path)
            && (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
}
