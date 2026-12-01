namespace GitExtensions.Xplat.Core.Platform;

/// <summary>
///  The macOS bundle (<c>Git Extensions.app</c>) the app runs from, if any. What macOS gives a bundled app on its own, its
///  Dock icon and a new instance through <c>open -n</c>, the app does itself outside one (<c>dotnet run</c>, the
///  executable).
/// </summary>
public static class AppBundle
{
    private const string BundleExecutableFolder = ".app/Contents/MacOS/";
    private const string BundleSuffix = ".app";

    /// <summary>
    ///  The bundle of the running app, or <see langword="null"/> outside one or on another OS.
    /// </summary>
    public static string? Current => Of(AppExecutable.Current, OperatingSystem.IsMacOS());

    /// <summary>
    ///  The bundle whose executable is <paramref name="processPath"/>, or <see langword="null"/> when it is in none or
    ///  <paramref name="isMacOS"/> is false.
    /// </summary>
    public static string? Of(string? processPath, bool isMacOS)
    {
        if (!isMacOS || processPath is null)
        {
            return null;
        }

        int bundleEnd = processPath.LastIndexOf(BundleExecutableFolder, StringComparison.Ordinal);
        return bundleEnd < 0 ? null : processPath[..(bundleEnd + BundleSuffix.Length)];
    }
}
