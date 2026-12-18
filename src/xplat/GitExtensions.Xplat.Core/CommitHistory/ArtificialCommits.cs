using GitExtensions.Extensibility.Git;

namespace GitExtensions.Xplat.Core.CommitHistory;

/// <summary>
///  Upstream's artificial commits of the revision grid: the working directory (its changes not yet staged) and the commit
///  index (the staged ones), shown just above HEAD with HEAD as the index's parent (<c>RevisionGridControl
///  .AddArtificialRevisions</c>, upstream setting <c>revisiongraphshowworkingdirchanges</c>).
/// </summary>
public static class ArtificialCommits
{
    /// <summary>
    ///  Upstream's <c>TranslatedStrings.Workspace</c>.
    /// </summary>
    public const string WorkTreeSubject = "Working directory";

    /// <summary>
    ///  Upstream's <c>TranslatedStrings.Index</c>.
    /// </summary>
    public const string IndexSubject = "Commit index";

    public static string WorkTreeHash { get; } = ObjectId.WorkTreeId.ToString();

    public static string IndexHash { get; } = ObjectId.IndexId.ToString();

    public static bool IsArtificial(string hash) => hash == WorkTreeHash || hash == IndexHash;

    /// <summary>
    ///  The two rows, by the user's name; the index's parent is <paramref name="head"/> (none before the first commit).
    /// </summary>
    public static IReadOnlyList<CommitRow> Rows(string author, string? head)
        =>
        [
            new CommitRow(WorkTreeHash, "", WorkTreeSubject, author, "", [IndexHash], [], []),
            new CommitRow(IndexHash, "", IndexSubject, author, "", head is null ? [] : [head], [], []),
        ];

    /// <summary>
    ///  <paramref name="rows"/> with the artificial rows just before HEAD's row, as upstream inserts them. When HEAD is not
    ///  among the rows (a filter hides it), they go before the nearest listed one of its <paramref name="ancestors"/>, else
    ///  to the top; with <paramref name="more"/> commits to load that may have HEAD, they are left out instead.
    /// </summary>
    /// <param name="ancestors">HEAD's history, nearest first; read only when HEAD is not among the rows.</param>
    public static IReadOnlyList<CommitRow> Insert(IReadOnlyList<CommitRow> rows, string author, string? head,
        Func<IReadOnlyList<string>> ancestors, bool more = false)
    {
        if (head is null)
        {
            return rows.Count == 0 ? Rows(author, null) : rows;
        }

        Dictionary<string, int> places = new(rows.Count);
        for (int place = 0; place < rows.Count; place++)
        {
            places.TryAdd(rows[place].Hash, place);
        }

        if (!places.TryGetValue(head, out int index))
        {
            string? nearest = ancestors().FirstOrDefault(places.ContainsKey);
            if (nearest is null && more)
            {
                return rows;
            }

            index = nearest is null ? 0 : places[nearest];
        }

        return [.. rows.Take(index), .. Rows(author, head), .. rows.Skip(index)];
    }
}
