namespace GitExtensions.Xplat.Core.Repository;

/// <summary>
///  The image of a file by its type, as upstream's <c>FileStatusList</c> keys its image list by extension: a name that the
///  view turns into the system's icon for that extension, or into upstream's default file image where there is none.
/// </summary>
public static class FileTypeImage
{
    /// <summary>
    ///  Upstream's <c>DefaultFileImage</c>.
    /// </summary>
    public const string Default = "File";

    // No upstream image has a dot in its name.
    private const string Prefix = Default + ".";

    /// <summary>
    ///  The image's name for <paramref name="path"/>; the default image's for a file without an extension.
    /// </summary>
    public static string Of(string path) => Default + Path.GetExtension(path);

    /// <summary>
    ///  The extension, with its dot, in a name <see cref="Of"/> gave; null for another image's name.
    /// </summary>
    public static string? ExtensionOf(string name)
        => name.StartsWith(Prefix, StringComparison.Ordinal) ? name[Default.Length..] : null;
}
