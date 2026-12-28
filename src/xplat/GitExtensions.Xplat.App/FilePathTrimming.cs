using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Media;
using GitCommands;
using GitExtensions.Xplat.Core.Repository;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's "Truncate long filenames" (<c>TruncatePathMethod</c>) for the file lists: the trimming the path text uses,
///  as the <c>FilePathTrimming</c> resource, whether the lists scroll sideways instead, as the <c>FilePathScrollBar</c>
///  resource, and the path text itself (<see cref="Text"/>).
/// </summary>
public static class FilePathTrimming
{
    public const string ResourceKey = "FilePathTrimming";
    public const string ScrollBarResourceKey = "FilePathScrollBar";

    /// <summary>
    ///  The path text of a file list item: the file name only when the setting asks for it.
    /// </summary>
    public static IValueConverter Text { get; } = new FuncValueConverter<string?, string>(path =>
        FilePathDisplay.Text(path ?? "", AppServices.Preferences.TruncatePathMethod));

    /// <summary>
    ///  Sets the resource for the setting: upstream's "Compact" keeps both ends of the path (as Windows'
    ///  <c>PathCompactPathEx</c>), "Trim start" drops its start; "None" cuts nothing, and the list scrolls sideways. A list
    ///  shows the new text when it is filled again.
    /// </summary>
    public static void Apply(IAppPreferences preferences)
    {
        if (Application.Current is { } app)
        {
            app.Resources[ResourceKey] = preferences.TruncatePathMethod switch
            {
                TruncatePathMethod.Compact => TextTrimming.PathSegmentEllipsis,
                TruncatePathMethod.TrimStart => TextTrimming.LeadingCharacterEllipsis,
                TruncatePathMethod.FileNameOnly => TextTrimming.CharacterEllipsis,
                _ => TextTrimming.None,
            };

            // A list that scrolls sideways gives its rows any width, so nothing would be shortened in it.
            app.Resources[ScrollBarResourceKey] = preferences.TruncatePathMethod == TruncatePathMethod.None
                ? ScrollBarVisibility.Auto
                : ScrollBarVisibility.Disabled;
        }
    }
}
