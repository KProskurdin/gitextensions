using System.Globalization;
using Avalonia;
using Avalonia.Media;
using GitExtensions.Xplat.Core.Settings;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Applies upstream's four fonts to the running app as resources the views use: the application font through Fluent's own
///  font resources, the others through <c>CommitFontFamily</c>, <c>DiffFontFamily</c> and <c>MonospaceFontFamily</c> and
///  their sizes. Upstream needs a restart; here a change shows at once.
/// </summary>
internal static class FontApplier
{
    /// <summary>
    ///  The default code and monospace fonts: the first installed family wins (Windows, macOS, then the usual Linux fonts).
    /// </summary>
    public const string CodeFamilies = "Consolas, Menlo, DejaVu Sans Mono, Liberation Mono, monospace";

    // Upstream's application font on Windows (SystemFonts.MessageBoxFont); Inter comes with the app for the others.
    private const string WindowsFamily = "Segoe UI";

    internal const string ApplicationFamilyKey = "ContentControlThemeFontFamily";
    internal const string ApplicationSizeKey = "ControlContentThemeFontSize";

    // Upstream's application font while none is set (SystemFonts.MessageBoxFont, Segoe UI 9 points): 12 pixels, where
    // Fluent's own is 14, which made every window a sixth larger than upstream's.
    private static readonly double _upstreamApplicationSize = new FontSetting("", 9).SizeInPixels;

    // Upstream's FixedWidthFont and MonospaceFont while none is set: Consolas of 10 and 9 points.
    private static readonly double _upstreamCodeSize = new FontSetting("", 10).SizeInPixels;
    private static readonly double _upstreamMonospaceSize = new FontSetting("", 9).SizeInPixels;

    // GDI+'s MeasureString adds an eighth of the font's size to a line; upstream's row adds 9 pixels to that.
    private const double GdiHeightShare = 8;
    private const double GridRowSpacing = 9;

    // Windows' or Fluent's own application font, read before the first change so "(default)" can bring it back.
    private static (FontFamily Family, double Size)? _themeFont;

    public static void Apply(IAppPreferences preferences)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        _themeFont ??= (
            OperatingSystem.IsWindows() && FontManager.Current.SystemFonts.Any(font => font.Name == WindowsFamily)
                ? new FontFamily(WindowsFamily)
                : app.TryGetResource(ApplicationFamilyKey, null, out object? family) && family is FontFamily themeFamily
                    ? themeFamily
                    : FontFamily.Default,
            _upstreamApplicationSize);

        // Every resource is always set: a view whose dynamic resource disappears does not go back to its inherited size.
        FontSetting? application = preferences.GetFont(AppFont.Application);
        FontFamily applicationFamily =
            application is null ? _themeFont.Value.Family : new FontFamily(application.Family);
        double applicationSize = application?.SizeInPixels ?? _themeFont.Value.Size;
        app.Resources[ApplicationFamilyKey] = applicationFamily;
        app.Resources[ApplicationSizeKey] = applicationSize;
        SetStyle(app, application, "ApplicationFontWeight", "ApplicationFontStyle");
        SetGridSizes(app, applicationFamily, applicationSize);

        // As upstream, the commit font defaults to the application's, the code and monospace fonts to a monospace one; a
        // family that is not installed falls back to the defaults after it, as upstream's font falls back to the system's.
        Set(app, preferences.GetFont(AppFont.Commit), "CommitFontFamily", "CommitFontSize", applicationFamily,
            fallbacks: null, applicationSize);
        Set(app, preferences.GetFont(AppFont.Code), "DiffFontFamily", "DiffFontSize", new FontFamily(CodeFamilies),
            CodeFamilies, _upstreamCodeSize);
        Set(app, preferences.GetFont(AppFont.Monospace), "MonospaceFontFamily", "MonospaceFontSize",
            new FontFamily(CodeFamilies), CodeFamilies, _upstreamMonospaceSize);
    }

    /// <summary>
    ///  The family each font is while none is set, as the Fonts page names it: upstream's on Windows or the app's own (Inter)
    ///  for the application and commit fonts, the first installed of <see cref="CodeFamilies"/> for the code and monospace
    ///  ones.
    /// </summary>
    public static IReadOnlyDictionary<AppFont, string> DefaultFamilyNames()
    {
        string application = (_themeFont?.Family ?? FontManager.Current.DefaultFontFamily).Name;
        string code = CodeFamilies.Split(',', StringSplitOptions.TrimEntries).FirstOrDefault(IsInstalled)
            ?? CodeFamilies.Split(',', StringSplitOptions.TrimEntries)[^1];
        Dictionary<AppFont, string> names = new()
        {
            [AppFont.Application] = application,
            [AppFont.Commit] = application,
            [AppFont.Code] = code,
            [AppFont.Monospace] = code,
        };
        return names;

        // The font the name leads to, not SystemFonts: that list also has the names that were asked for and not found.
        static bool IsInstalled(string family)
            => FontManager.Current.TryGetGlyphTypeface(new Typeface(family), out GlyphTypeface? font)
                && string.Equals(font.FamilyName, family, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///  The height of a revision grid's row in a font, as upstream's <c>UpdateRowHeight</c>: the text's height as GDI+
    ///  measures it, with an eighth of the size added, and 9 pixels.
    /// </summary>
    internal static double GridRowHeight(FontFamily family, double size)
        => Measure("By", family, size).Height + (size / GdiHeightShare) + GridRowSpacing;

    private static FormattedText Measure(string text, FontFamily family, double size)
        => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(family), size, Brushes.Black);

    // Upstream's AvatarColumnProvider (two pixels above and below the picture) and DrawArtificialCount (six pixels above and
    // below the image, the count at least as wide as "88", which TextRenderer measures with a padding of half the size).
    private static void SetGridSizes(Application app, FontFamily family, double size)
    {
        double rowHeight = GridRowHeight(family, size);
        app.Resources["GridRowHeight"] = rowHeight;
        app.Resources["GridAvatarSize"] = rowHeight - 4;
        app.Resources["GridCountImageSize"] = rowHeight - 12;
        app.Resources["GridCountWidth"] = Measure("88", family, size).Width + (size / 2);
    }

    private static void Set(Application app, FontSetting? setting, string familyKey, string sizeKey,
        FontFamily defaultFamily, string? fallbacks, double defaultSize)
    {
        app.Resources[familyKey] = setting is null ? defaultFamily
            : new FontFamily(fallbacks is null ? setting.Family : $"{setting.Family}, {fallbacks}");
        app.Resources[sizeKey] = setting?.SizeInPixels ?? defaultSize;
        SetStyle(app, setting, familyKey.Replace("Family", "Weight"), familyKey.Replace("Family", "Style"));
    }

    // Upstream's font style flags; a font that is not set is regular, as upstream's defaults.
    private static void SetStyle(Application app, FontSetting? setting, string weightKey, string styleKey)
    {
        app.Resources[weightKey] = setting?.Bold == true ? FontWeight.Bold : FontWeight.Normal;
        app.Resources[styleKey] = setting?.Italic == true ? FontStyle.Italic : FontStyle.Normal;
    }
}
