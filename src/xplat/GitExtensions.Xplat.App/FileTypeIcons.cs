using System.Collections.Concurrent;
using System.Runtime.Versioning;
using Avalonia.Media.Imaging;
using GitCommands;

namespace GitExtensions.Xplat.App;

/// <summary>
///  The system's icons of file types, read with upstream's <see cref="FileAssociatedIconProvider"/> and kept by extension.
///  Only Windows has them; elsewhere the lists show upstream's default file image.
/// </summary>
internal static class FileTypeIcons
{
    // The provider makes an empty file of this name in the temporary folder to ask Windows for its icon.
    private const string SampleName = "gitextensions-icon";

    private static readonly ConcurrentDictionary<string, Bitmap?> _icons = new(StringComparer.OrdinalIgnoreCase);
    private static readonly FileAssociatedIconProvider _provider = new();

    /// <summary>
    ///  The icon for <paramref name="extension"/> (with its dot); null where the system gives none.
    /// </summary>
    public static Bitmap? Get(string extension)
        => OperatingSystem.IsWindows() ? _icons.GetOrAdd(extension, Read) : null;

    [SupportedOSPlatform("windows")]
    private static Bitmap? Read(string extension)
    {
        if (_provider.Get(Path.GetTempPath(), SampleName + extension) is not { } icon)
        {
            return null;
        }

        using System.Drawing.Bitmap picture = icon.ToBitmap();
        using MemoryStream png = new();
        picture.Save(png, System.Drawing.Imaging.ImageFormat.Png);
        png.Position = 0;
        return new Bitmap(png);
    }
}
