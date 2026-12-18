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
    public const string CodeFamilies = "Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, Liberation Mono, monospace";

    internal const string ApplicationFamilyKey = "ContentControlThemeFontFamily";
    internal const string ApplicationSizeKey = "ControlContentThemeFontSize";

    // Upstream's application font while none is set (SystemFonts.MessageBoxFont, Segoe UI 9 points): 12 pixels, where
    // Fluent's own is 14, which made every window a sixth larger than upstream's.
    private static readonly double _upstreamApplicationSize = new FontSetting("", 9).SizeInPixels;

    // Fluent's own application font, read before the first change so "(default)" can bring it back.
    private static (FontFamily Family, double Size)? _themeFont;

    public static void Apply(IAppPreferences preferences)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        _themeFont ??= (
            app.TryGetResource(ApplicationFamilyKey, null, out object? family) && family is FontFamily themeFamily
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

        // As upstream, the commit font defaults to the application's, the code and monospace fonts to a monospace one; a
        // family that is not installed falls back to the defaults after it, as upstream's font falls back to the system's.
        Set(app, preferences.GetFont(AppFont.Commit), "CommitFontFamily", "CommitFontSize", applicationFamily,
            fallbacks: null, applicationSize);
        Set(app, preferences.GetFont(AppFont.Code), "DiffFontFamily", "DiffFontSize", new FontFamily(CodeFamilies),
            CodeFamilies, applicationSize);
        Set(app, preferences.GetFont(AppFont.Monospace), "MonospaceFontFamily", "MonospaceFontSize",
            new FontFamily(CodeFamilies), CodeFamilies, applicationSize);
    }

    /// <summary>
    ///  The family each font is while none is set, as the Fonts page names it: the app's own font (Inter) for the application
    ///  and commit fonts, the first installed of <see cref="CodeFamilies"/> for the code and monospace ones.
    /// </summary>
    public static IReadOnlyDictionary<AppFont, string> DefaultFamilyNames()
    {
        string application = (_themeFont?.Family ?? FontManager.Current.DefaultFontFamily).Name;
        HashSet<string> installed = [.. FontManager.Current.SystemFonts.Select(font => font.Name)];
        string code = CodeFamilies.Split(',', StringSplitOptions.TrimEntries).FirstOrDefault(installed.Contains)
            ?? CodeFamilies.Split(',', StringSplitOptions.TrimEntries)[^1];
        return new Dictionary<AppFont, string>
        {
            [AppFont.Application] = application,
            [AppFont.Commit] = application,
            [AppFont.Code] = code,
            [AppFont.Monospace] = code,
        };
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
