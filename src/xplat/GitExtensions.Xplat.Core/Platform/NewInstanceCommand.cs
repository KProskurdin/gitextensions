namespace GitExtensions.Xplat.Core.Platform;

/// <summary>
///  Starts the app again on a repository, as upstream's "new instance" items do. In a macOS bundle that goes through
///  <c>open -n</c>: the bundle's executable started directly has no Dock icon or application menu of its own.
/// </summary>
public static class NewInstanceCommand
{
    /// <summary>
    ///  The program and arguments that open <paramref name="repositoryPath"/> in a new instance of <paramref name="processPath"/>.
    /// </summary>
    public static (string FileName, IReadOnlyList<string> Arguments) For(string processPath, string repositoryPath, bool isMacOS)
        => For(processPath, [repositoryPath], isMacOS);

    /// <summary>
    ///  The arguments of upstream's <c>StartFileHistoryDialog</c> in the main window: the browse window on
    ///  <paramref name="repositoryPath"/>, filtered by <paramref name="file"/>, on <paramref name="revision"/> when given.
    /// </summary>
    public static IReadOnlyList<string> FileHistoryArguments(string repositoryPath, string file, string? revision)
        => ["browse", repositoryPath, $"--pathFilter={file}", .. revision is null ? [] : (string[])[$"-commit={revision}"]];

    /// <summary>
    ///  Opens <paramref name="repositoryPath"/> in a new instance of the running app.
    /// </summary>
    public static void Start(IProcessLauncher launcher, string repositoryPath)
        => Start(launcher, repositoryPath, [repositoryPath]);

    /// <summary>
    ///  Starts a new instance of the running app in <paramref name="repositoryPath"/> with <paramref name="arguments"/>.
    /// </summary>
    public static void Start(IProcessLauncher launcher, string repositoryPath, IReadOnlyList<string> arguments)
    {
        if (AppExecutable.Current is { } process)
        {
            (string fileName, IReadOnlyList<string> all) = For(process, arguments, OperatingSystem.IsMacOS());
            launcher.Start(fileName, all, repositoryPath);
        }
    }

    private static (string FileName, IReadOnlyList<string> Arguments) For(string processPath, IReadOnlyList<string> arguments,
        bool isMacOS)
        => AppBundle.Of(processPath, isMacOS) is { } bundle
            ? ("open", ["-n", bundle, "--args", .. arguments])
            : (processPath, arguments);
}

/// <summary>
///  What a folder or file dropped on the Dock icon, or given to <c>open</c>, means for the app.
/// </summary>
public static class OpenedItem
{
    /// <summary>
    ///  The folder to open as a repository: the item itself, or for a file the folder it is in.
    /// </summary>
    public static string Folder(string path, Func<string, bool> isFolder)
        => isFolder(path) ? path : Path.GetDirectoryName(path) ?? path;
}
