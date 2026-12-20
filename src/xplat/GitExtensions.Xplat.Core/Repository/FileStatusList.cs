using System.Text;
using System.Text.RegularExpressions;
using GitCommands;
using GitExtensions.Extensibility.Git;

namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  Upstream's file list (<c>FileStatusList</c>) rules that need no UI: the status image of a file, the order of the
///  group-by choices, and the file name filter.
/// </summary>
public static class FileStatusList
{
    /// <summary>
    ///  Upstream's <c>StoreNextItemToSelect</c>, before files are staged or unstaged: in the list's order, the first file
    ///  after the first selected row that is not selected itself, else the list's first file. Folder rows of a tree are
    ///  passed over, as upstream's nodes without a file.
    /// </summary>
    /// <param name="rows">The list's rows in their order: files of type <typeparamref name="T"/> and folder rows.</param>
    /// <param name="selected">The selected rows.</param>
    public static T? NextToSelect<T>(IEnumerable<object> rows, IReadOnlyCollection<object> selected)
        where T : class
    {
        List<object> all = [.. rows];
        bool found = false;
        foreach (object row in all)
        {
            if (selected.Contains(row))
            {
                found = true;
                continue;
            }

            if (found && row is T file)
            {
                return file;
            }
        }

        return all.OfType<T>().FirstOrDefault();
    }

    /// <summary>
    ///  Git's status letter for a working directory or index change, as the file list menu's rules read it.
    /// </summary>
    public static string StatusLetter(ChangeKind kind)
        => kind switch
        {
            ChangeKind.Added => "A",
            ChangeKind.Untracked => "?",
            ChangeKind.Deleted => "D",
            ChangeKind.Renamed => "R",
            ChangeKind.Conflict => "U",
            _ => "M"
        };

    /// <summary>
    ///  Upstream's <c>GitItemStatus.IsNew</c>: git's status letter of an added or untracked file.
    /// </summary>
    public static bool IsNew(string status) => status is "A" or "?";

    /// <summary>
    ///  Upstream's <c>GetItemImageKey</c> for a working directory or index file: deleted, then new or untracked, then
    ///  unmerged, then changed, then renamed.
    /// </summary>
    public static string ImageFor(ChangeKind kind) => kind switch
    {
        ChangeKind.Deleted => "FileStatusRemoved",
        ChangeKind.Added or ChangeKind.Untracked => "FileStatusAdded",
        ChangeKind.Conflict => "Unmerged",
        ChangeKind.Renamed => "FileStatusRenamed",
        _ => "FileStatusModified",
    };

    /// <summary>
    ///  Upstream's <c>GetItemImageKey</c> for a file of a commit or of a diff between two revisions, by git's status letter:
    ///  deleted, new (or untracked), unmerged, changed, renamed, copied, else unknown.
    /// </summary>
    public static string ImageForStatus(string status) => status switch
    {
        "D" => "FileStatusRemoved",
        "A" or "?" => "FileStatusAdded",
        "U" => "Unmerged",
        "M" or "T" => "FileStatusModified",
        "R" => "FileStatusRenamed",
        "C" => "FileStatusCopied",
        _ => "FileStatusUnknown",
    };

    /// <summary>
    ///  <see cref="ImageForStatus(string)"/> with upstream's image of the change's side in a BASE group
    ///  (<c>DiffBranchStatus</c>): A only, B only, the same in both, or different, as "FileStatusAddedOnlyA".
    /// </summary>
    public static string ImageForStatus(string status, DiffBranchStatus diffStatus)
    {
        string image = ImageForStatus(status);
        string? suffix = diffStatus switch
        {
            DiffBranchStatus.OnlyAChange => "OnlyA",
            DiffBranchStatus.OnlyBChange => "OnlyB",
            DiffBranchStatus.SameChange => "Same",
            DiffBranchStatus.UnequalChange => "Unequal",
            _ => null,
        };
        return suffix is not null && image is "FileStatusRemoved" or "FileStatusAdded" or "FileStatusModified"
                   or "FileStatusRenamed" or "FileStatusCopied"
            ? image + suffix
            : image;
    }

    /// <summary>
    ///  The kind of change git's status letter stands for, for the group-by order.
    /// </summary>
    public static ChangeKind KindOf(string status) => status switch
    {
        "D" => ChangeKind.Deleted,
        "A" => ChangeKind.Added,
        "?" => ChangeKind.Untracked,
        "U" => ChangeKind.Conflict,
        "R" or "C" => ChangeKind.Renamed,
        _ => ChangeKind.Modified,
    };

    /// <summary>
    ///  The files in the order of upstream's group-by choice (<c>DiffListSorting</c>): by path, by extension and then path, or
    ///  by status (in the order of upstream's status images: unmerged, modified, renamed, added, removed) and then path. The
    ///  list is flat, so the tree and flat variants of a choice give the same order.
    /// </summary>
    public static IReadOnlyList<FileChange> Sort(IEnumerable<FileChange> files, DiffListSortType sorting)
        => Sort(files, sorting, file => file.Path, file => file.Kind);

    /// <summary>
    ///  <see cref="Sort(IEnumerable{FileChange}, DiffListSortType)"/> for any file, by its path and kind of change.
    /// </summary>
    public static IReadOnlyList<T> Sort<T>(IEnumerable<T> files, DiffListSortType sorting, Func<T, string> path,
        Func<T, ChangeKind> kind)
    {
        IOrderedEnumerable<T> ordered = sorting switch
        {
            DiffListSortType.FileExtension or DiffListSortType.FileExtensionFlat
                => files.OrderBy(file => Path.GetExtension(path(file)), StringComparer.OrdinalIgnoreCase),
            DiffListSortType.FileStatus or DiffListSortType.FileStatusFlat
                => files.OrderBy(file => StatusRank(kind(file))),
            _ => files.OrderBy(_ => 0),
        };
        return [.. ordered.ThenBy(path, StringComparer.Ordinal)];

        static int StatusRank(ChangeKind kind) => kind switch
        {
            ChangeKind.Conflict => 0,
            ChangeKind.Modified => 1,
            ChangeKind.Renamed => 2,
            ChangeKind.Added or ChangeKind.Untracked => 3,
            _ => 4,
        };
    }

    /// <summary>
    ///  Upstream RevisionDiffControl's <c>ShowSelectedFolderAsync</c> description of a selected folder (or group node, the
    ///  root folder ""): its path with a trailing '/', and as text the number of files and the path, then each file's path
    ///  below the folder.
    /// </summary>
    public static (string Path, string Text) FolderDescription(string folder, IReadOnlyList<string> files)
    {
        string path = folder;
        int nameStart = path.Length;
        if (!path.EndsWith('/'))
        {
            path += '/';
            if (path.Length > 1)
            {
                nameStart++;
            }
        }

        StringBuilder text = new();
        text.Append('(').Append(files.Count).Append(") ").AppendLine(path);
        foreach (string file in files)
        {
            text.AppendLine().Append(file.Length >= nameStart ? file[nameStart..] : file);
        }

        return (path, text.ToString());
    }

    /// <summary>
    ///  Upstream's filter box: a regular expression matched against the path, ignoring case. An empty text shows every file;
    ///  an invalid expression gives null and <paramref name="error"/>, and upstream then keeps the list as it was.
    /// </summary>
    public static Regex? Filter(string? text, out string? error)
    {
        error = null;
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        try
        {
            return new Regex(text, RegexOptions.IgnoreCase);
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return null;
        }
    }
}

/// <summary>
///  Git's index flags that upstream's file lists set: skip-worktree and assume-unchanged.
/// </summary>
public enum IndexFlag
{
    SkipWorktree,
    AssumeUnchanged,
}
