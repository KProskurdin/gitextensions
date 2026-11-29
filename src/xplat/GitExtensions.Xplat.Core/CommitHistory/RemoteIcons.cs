using System.Drawing;

namespace GitExtensions.Xplat.Core.CommitHistory;

/// <summary>
///  Upstream's <c>MessageColumnProvider.TryReplaceRemoteNameWithIcon</c> (a9c0918f4): a remote branch's label shows a cloud
///  instead of its remote's name when the label's color tells the remote apart from the others. Whether the cloud takes less
///  room than the name is the view's to measure.
/// </summary>
public static class RemoteIcons
{
    /// <summary>
    ///  Upstream's <c>IsRemoteColorUnique</c>: no other remote's label has <paramref name="remote"/>'s color, the one set on
    ///  it or else <paramref name="defaultColor"/>.
    /// </summary>
    public static bool IsColorUnique(string remote, IReadOnlyList<string> remotes, IReadOnlyDictionary<string, Color>? colors,
        Color defaultColor)
    {
        int color = ColorOf(remote);
        return remotes.Distinct(StringComparer.Ordinal).Count(other => ColorOf(other) == color) == 1;

        int ColorOf(string name) => (colors?.TryGetValue(name, out Color set) == true ? set : defaultColor).ToArgb();
    }

    /// <summary>
    ///  The label's text without its remote's name: "" for the remote alone, the branch for "<i>remote</i>/<i>branch</i>";
    ///  null when the text does not start with the remote's name.
    /// </summary>
    public static string? ShortName(string text, string remote)
        => text == remote ? ""
            : text.StartsWith(remote + "/", StringComparison.Ordinal) ? text[(remote.Length + 1)..]
            : null;
}
