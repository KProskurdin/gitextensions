using GitCommands.DiffMergeTools;

namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  LibreMerge, WinMerge's port to macOS and Linux (https://github.com/iagodpassos/libremerge), which neither upstream nor
///  git knows. Upstream's <see cref="RegisteredDiffMergeTools"/> finds every subclass of <see cref="DiffMergeTool"/> in the
///  loaded assemblies, so this one is a tool as upstream's own, with no change to them. There is no LibreMerge for Windows,
///  where WinMerge itself is among upstream's tools.
/// </summary>
internal sealed class LibreMerge : DiffMergeTool
{
    /// <summary>
    ///  The tool's name in git config, as LibreMerge's own instructions for git have it, and its command on Linux.
    /// </summary>
    public const string ToolName = "libremerge";

    public override string Name => ToolName;

    public override string ExeFileName => ToolName;

    // As upstream's WinMerge: Esc closes the window, and the files stay out of the recent comparisons.
    public override string DiffCommand => "-e -u \"$LOCAL\" \"$REMOTE\"";

    // LibreMerge's instructions for git: the merged file is edited in place in the middle, between the two read-only sides.
    // Upstream's WinMerge command has the base there and saves it with -o; this one also works without a base, and starts
    // from what git has merged already.
    public override string MergeCommand =>
        "-e -u -wl -wr -fm -dl Local -dm Merged -dr Remote \"$LOCAL\" \"$MERGED\" \"$REMOTE\"";

    public override bool IsDiffTool => !OperatingSystem.IsWindows();

    public override bool IsMergeTool => !OperatingSystem.IsWindows();

    // Upstream's folders are Windows' program folders; AppBundleDiffMergeTools and LinuxDiffMergeTools find the program.
    public override IEnumerable<string> SearchPaths => [];

    public static bool Is(string tool) => string.Equals(tool.Trim(), ToolName, StringComparison.OrdinalIgnoreCase);
}
