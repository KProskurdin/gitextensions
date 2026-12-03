using System.Buffers;

namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  The left panel's worktree names, as upstream's <c>WorktreeTree.FillWorktreeTree</c> makes them: each path relative to
///  the main worktree's parent folder ("demo", "demo.worktrees/feature"), the linked worktrees without the prefix they all
///  share; <c>GitWorktree.GetDisplayName</c> then adds the branch.
/// </summary>
public static class WorktreeTreeNames
{
    private static readonly SearchValues<char> _directorySeparators =
        SearchValues.Create([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);

    private static readonly SearchValues<char> _wordBoundaries = SearchValues.Create(['_', '-', '.', ' ']);

    /// <summary>
    ///  The names of the worktrees at <paramref name="paths"/>, the main worktree first as git lists it.
    /// </summary>
    public static IReadOnlyList<string> Of(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return [];
        }

        string main = paths[0].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string parent = Path.GetDirectoryName(main) ?? main;
        List<string> relative = [.. paths.Select(path => Relative(parent, path))];
        string prefix = CommonPrefix(relative.Skip(1));
        return
        [
            .. relative.Select((path, index) => index > 0 && prefix.Length > 0
                                                && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? path[prefix.Length..]
                : path)
        ];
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
                   && char.ToUpperInvariant(prefix[length]) == char.ToUpperInvariant(path[length]))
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
