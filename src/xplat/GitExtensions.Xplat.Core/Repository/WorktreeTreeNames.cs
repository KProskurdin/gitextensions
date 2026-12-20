using System.Buffers;
using System.Collections;

namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  The left panel's worktree names, as upstream's <c>WorktreeTree.FillWorktreeTree</c> makes them: each path relative to
///  the main worktree's parent folder ("demo", "demo.worktrees/feature"), the linked worktrees without the prefix they all
///  share, split into the folders the tree shows and the worktree's own name (dd34edf6c); <c>GitWorktree.GetDisplayName</c>
///  then adds the branch.
/// </summary>
public static class WorktreeTreeNames
{
    // Upstream's special folders, preferred in this order over other variables that hold the same folder.
    private static readonly string[] _knownFolderVariables =
    [
        "TEMP", "LOCALAPPDATA", "APPDATA", "ONEDRIVE", "USERPROFILE", "PUBLIC", "PROGRAMDATA", "PROGRAMFILES",
        "PROGRAMFILES(X86)", "SYSTEMROOT",
    ];

    // Off Windows the shells keep these up to date with their working folder: they name no fixed folder.
    private static readonly string[] _workingFolderVariables = ["PWD", "OLDPWD"];

    private static readonly SearchValues<char> _directorySeparators =
        SearchValues.Create([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);

    private static readonly SearchValues<char> _wordBoundaries = SearchValues.Create(['_', '-', '.', ' ']);

    /// <summary>
    ///  Upstream's <c>GetPathSegments</c> for each worktree at <paramref name="paths"/>: the folders the tree shows it in,
    ///  then its own name. The main worktree, first, stays at the top level; a worktree outside the main worktree's parent
    ///  folder is shown with its full path at the top level, a leading folder named by the environment variable that holds
    ///  it, read from <paramref name="environment"/> only then.
    /// </summary>
    public static IReadOnlyList<string[]> Split(IReadOnlyList<string> paths, Func<IDictionary>? environment = null)
    {
        if (paths.Count == 0)
        {
            return [];
        }

        string main = paths[0].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string parent = Path.GetDirectoryName(main) ?? main;
        List<string> relative = [.. paths.Select(path => Relative(parent, path))];
        string prefix = CommonPrefix(relative.Skip(1));
        Lazy<IReadOnlyList<(string Name, string Folder)>> folderVariables = new(
            () => FolderVariables((environment ?? Environment.GetEnvironmentVariables)()), LazyThreadSafetyMode.None);
        return [.. relative.Select((path, index) => index == 0 ? [path] : Segments(path, prefix, paths[index], folderVariables))];
    }

    /// <summary>
    ///  Upstream's <c>AbbreviateFolder</c>: <paramref name="path"/> with its leading folder replaced by the variable of
    ///  <paramref name="folderVariables"/> that holds it, the longest such folder; "%NAME%" on Windows and "$NAME" elsewhere,
    ///  as each system's shell writes it.
    /// </summary>
    public static string AbbreviateFolder(string path, IReadOnlyList<(string Name, string Folder)> folderVariables)
    {
        string? bestVariable = null;
        int bestLength = 0;
        foreach ((string name, string folder) in folderVariables)
        {
            if (folder.Length > bestLength && path.Length > folder.Length && path[folder.Length] == Path.DirectorySeparatorChar
                && path.StartsWith(folder, StringComparison.Ordinal))
            {
                bestVariable = name;
                bestLength = folder.Length;
            }
        }

        return bestVariable is null ? path
            : OperatingSystem.IsWindows() ? $"%{bestVariable}%{path[bestLength..]}"
            : $"${bestVariable}{path[bestLength..]}";
    }

    /// <summary>
    ///  Upstream's <c>GetFolderVariables</c>: the variables of <paramref name="environment"/> that hold a folder, one per
    ///  folder: a special folder's variable first, else the shortest name. Values that are no full path, hold a list of
    ///  paths or name a root folder are skipped.
    /// </summary>
    public static IReadOnlyList<(string Name, string Folder)> FolderVariables(IDictionary environment)
    {
        Dictionary<string, string> nameByFolder = new(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in environment)
        {
            if (entry.Key is not string name || entry.Value is not string value
                || (!OperatingSystem.IsWindows() && _workingFolderVariables.Contains(name, StringComparer.Ordinal))
                || FullFolderPath(value) is not { Length: > 0 } folder)
            {
                continue;
            }

            // Upstream shows a special folder's variable as it always did, e.g. %ONEDRIVE% rather than %OneDrive%.
            int knownIndex = Array.FindIndex(_knownFolderVariables, known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase));
            if (knownIndex >= 0)
            {
                name = _knownFolderVariables[knownIndex];
            }

            if (!nameByFolder.TryGetValue(folder, out string? best) || IsPreferred(name, best))
            {
                nameByFolder[folder] = name;
            }
        }

        return [.. nameByFolder.Select(pair => (pair.Value, pair.Key))];

        static bool IsPreferred(string name, string other)
        {
            int known = KnownRank(name);
            int otherKnown = KnownRank(other);
            return known != otherKnown ? known < otherKnown
                : name.Length != other.Length ? name.Length < other.Length
                : string.CompareOrdinal(name, other) < 0;
        }

        static int KnownRank(string name)
        {
            int index = Array.IndexOf(_knownFolderVariables, name);
            return index >= 0 ? index : int.MaxValue;
        }
    }

    /// <summary>
    ///  Upstream's <c>WorktreeTree.GetCommonPrefix</c>: the longest prefix of <paramref name="paths"/> ending at a folder
    ///  separator, or, when no path has a folder, at a word boundary ("repo_dev" and "repo_test" share "repo_"); empty for
    ///  fewer than two paths.
    /// </summary>
    public static string CommonPrefix(IEnumerable<string> paths)
    {
        string? prefix = null;
        bool hasFolders = false;
        int count = 0;
        foreach (string path in paths)
        {
            count++;
            hasFolders |= path.AsSpan().ContainsAny(_directorySeparators);
            if (prefix is null)
            {
                prefix = path;
                continue;
            }

            int length = 0;
            while (length < Math.Min(prefix.Length, path.Length)
                   && prefix[length] == path[length])
            {
                length++;
            }

            prefix = prefix[..length];
        }

        if (count < 2 || string.IsNullOrEmpty(prefix))
        {
            return "";
        }

        int separator = prefix.AsSpan().LastIndexOfAny(_directorySeparators);
        if (separator >= 0)
        {
            return prefix[..(separator + 1)];
        }

        if (hasFolders)
        {
            return "";
        }

        int boundary = prefix.AsSpan().LastIndexOfAny(_wordBoundaries);
        return boundary < 0 ? "" : prefix[..(boundary + 1)];
    }

    // Upstream's GetPathSegments for a linked worktree: its relative path without the common prefix, split at the folder
    // separators; a path outside the common root (rooted, or through "..") is neither stripped nor split.
    private static string[] Segments(string relativePath, string prefix, string worktreePath,
        Lazy<IReadOnlyList<(string Name, string Folder)>> folderVariables)
    {
        if (!IsOutsideCommonRoot(relativePath))
        {
            string shown = prefix.Length > 0 && relativePath.StartsWith(prefix, StringComparison.Ordinal)
                ? relativePath[prefix.Length..]
                : relativePath;
            string[] segments = shown.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length > 0)
            {
                return segments;
            }
        }

        try
        {
            return [AbbreviateFolder(Path.GetFullPath(worktreePath).TrimEnd(Path.DirectorySeparatorChar), folderVariables.Value)];
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            return [worktreePath];
        }
    }

    private static bool IsOutsideCommonRoot(string relativePath)
        => Path.IsPathRooted(relativePath)
           || relativePath.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]).Contains("..");

    // Upstream's GetFullFolderPath: the value normalized like a worktree's path, without a trailing separator; empty for
    // what is no folder.
    private static string FullFolderPath(string value)
    {
        if (!Path.IsPathFullyQualified(value) || value.Contains(Path.PathSeparator))
        {
            return "";
        }

        try
        {
            string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
            bool isRoot = Path.TrimEndingDirectorySeparator(Path.GetPathRoot(folder.AsSpan())).Length == folder.Length;
            return isRoot ? "" : folder;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            return "";
        }
    }

    // Upstream falls back to the full path when it has no relative one.
    private static string Relative(string parent, string path)
    {
        try
        {
            return Path.GetRelativePath(parent, path);
        }
        catch (ArgumentException)
        {
            return path;
        }
    }
}
