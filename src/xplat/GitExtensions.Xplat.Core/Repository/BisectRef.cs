using GitCommands;
using GitExtensions.Extensibility;
using GitExtensions.Extensibility.Git;
using GitExtUtils;

namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  A ref of a bisect in progress (<c>refs/bisect/bad</c>, <c>refs/bisect/good-*</c>, <c>refs/bisect/skip-*</c>), which
///  upstream's left panel lists in its Bisect tree (750cf7349, <c>BisectTree</c> and <c>BisectNode</c>).
/// </summary>
/// <param name="CompleteName">The full ref name, upstream's node tooltip.</param>
/// <param name="Sha">The commit the ref points at.</param>
public sealed record BisectRef(string CompleteName, string Sha)
{
    /// <summary>
    ///  The arguments that list the bisect refs, a commit and a full name per line, separated by a tab.
    /// </summary>
    public static ArgumentString ListArguments { get; } =
        new GitArgumentBuilder("for-each-ref") { "--format=%(objectname)%09%(refname)", GitRefName.RefsBisectPrefix };

    public bool IsBad => CompleteName.StartsWith(GitRefName.RefsBisectBadPrefix, StringComparison.Ordinal);

    public bool IsGood => CompleteName.StartsWith(GitRefName.RefsBisectGoodPrefix, StringComparison.Ordinal);

    /// <summary>
    ///  Upstream's <c>BisectNode.GetDisplayName</c>: the name below refs/bisect/, a full hash at its end shortened, e.g.
    ///  "good-0123abcd".
    /// </summary>
    public string Display
    {
        get
        {
            string name = CompleteName[GitRefName.RefsBisectPrefix.Length..];
            return name.EndsWith($"-{Sha}", StringComparison.Ordinal) && ObjectId.TryParse(Sha, out ObjectId id)
                ? $"{name[..^Sha.Length]}{id.ToShortString()}"
                : name;
        }
    }

    /// <summary>
    ///  Upstream's <c>BisectNode.ApplyStyle</c> image while its commit is shown.
    /// </summary>
    public string Image => IsBad ? "BisectBad" : IsGood ? "BisectGood" : "BisectSkip";

    /// <summary>
    ///  Upstream's <c>BisectTree.GetBisectRefs</c>: the refs of <see cref="ListArguments"/>' output in display order, the bad
    ///  one first, then the good ones, then the others (skipped), each group in git's order; a ref without a commit is left
    ///  out, as upstream's guard does.
    /// </summary>
    public static IReadOnlyList<BisectRef> Parse(string output)
        => [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('\t', 2, StringSplitOptions.None))
            .Where(parts => parts.Length == 2 && parts[1].StartsWith(GitRefName.RefsBisectPrefix, StringComparison.Ordinal)
                            && ObjectId.TryParse(parts[0], out ObjectId id) && !id.IsZero)
            .Select(parts => new BisectRef(parts[1], parts[0]))
            .OrderBy(bisect => bisect.IsBad ? 0 : bisect.IsGood ? 1 : 2)];
}
