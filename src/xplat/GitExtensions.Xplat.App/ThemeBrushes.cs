using Avalonia.Media;
using GitExtensions.Xplat.Core.Diff;
using GitExtensions.Xplat.Core.Settings;
using GitExtUtils.GitUI.Theming;
using DrawingColor = System.Drawing.Color;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Colors that carry meaning (diff lines, graph lanes, ref labels), taken from the active upstream theme's
///  <see cref="AppColor"/> values as upstream uses them: diff lines on the green and red terminal background colors, hunk
///  headers on <see cref="AppColor.DiffSection"/>, labels in the branch, remote branch and tag colors, lanes in the graph
///  branch colors, bisect marks in the terminal green and red. The text, warning and banner colors have no AppColor
///  upstream and follow the light or dark set; the banners are upstream's notification bar colors (LightSkyBlue, or Orange
///  when there are conflicts), darkened for a dark theme.
/// </summary>
internal static class ThemeBrushes
{
    private static readonly IReadOnlyList<string> _noVariations = [];

    /// <summary>
    ///  The palette of the theme <see cref="ThemeApplier"/> applied last; upstream's default theme until then.
    /// </summary>
    public static Palette Current { get; private set; } = Create(
        AppThemeColors.From(Theme.CreateDefaultTheme(), _noVariations));

    public static void Use(AppThemeColors colors) => Current = Create(colors);

    public static IBrush? BackgroundFor(DiffLineKind kind)
    {
        Palette palette = Current;
        return kind switch
        {
            DiffLineKind.Added => palette.AddedBackground,
            DiffLineKind.Removed => palette.RemovedBackground,
            DiffLineKind.Hunk => palette.HunkBackground,
            _ => null,
        };
    }

    public static IBrush LineForeground => Current.Context;

    /// <summary>
    ///  A syntax definition's color (a name or "#rrggbb"), made readable on the theme's background as upstream's editor
    ///  adapts the definitions' colors (<c>ColorHelper.AdaptForeColor</c>); null for a color that cannot be read.
    /// </summary>
    public static IBrush? Syntax(string color)
    {
        Palette palette = Current;
        if (palette.SyntaxBrushes.TryGetValue(color, out IBrush? brush))
        {
            return brush;
        }

        if (!Color.TryParse(color, out Color parsed))
        {
            palette.SyntaxBrushes[color] = null;
            return null;
        }

        DrawingColor background = palette.IsDark ? DrawingColor.FromArgb(0x1E, 0x1E, 0x1E) : DrawingColor.White;
        DrawingColor adapted = DrawingColor.FromArgb(parsed.A, parsed.R, parsed.G, parsed.B).AdaptForeColor(background);
        brush = Brush(adapted);
        palette.SyntaxBrushes[color] = brush;
        return brush;
    }

    private static Palette Create(AppThemeColors colors)
    {
        bool dark = colors.IsDark;

        // Upstream's lane colors; the graph picks a lane's index from their count, as upstream does.
        IReadOnlyList<DrawingColor> laneColors = colors.LaneColors();
        GitUI.UserControls.RevisionGrid.Graph.RevisionGraphLaneColor.LaneColorCount = laneColors.Count;
        List<IBrush> lanes = [.. laneColors.Select(Brush)];

        // Upstream's SpaceMarkers, TabMarkers and EOLMarkers: its text editor's own colors, or in dark mode the one of
        // ThemeModule.UpdateEditorSettings.
        IBrush? darkMark = dark ? Brush(colors.GetNonEmpty(System.Drawing.KnownColor.ControlDarkDark)) : null;
        return new Palette(
            IsDark: dark,
            AddedBackground: Brush(colors.Get(AppColor.AnsiTerminalGreenBackNormal)),
            RemovedBackground: Brush(colors.Get(AppColor.AnsiTerminalRedBackNormal)),
            HunkBackground: Brush(colors.Get(AppColor.DiffSection)),
            Removed: Brush(colors.Get(AppColor.AnsiTerminalRedForeNormal)),
            Context: Brush(dark ? "#E6EDF3" : "#1F2328"),
            SpaceMark: darkMark ?? Brush("#B6B6C0"),
            EndOfLineMark: darkMark ?? Brush("#CACAD2"),
            BranchLabel: Brush(colors.Get(AppColor.Branch)),
            RemoteBranchLabel: Brush(colors.Get(AppColor.RemoteBranch)),
            TagLabel: Brush(colors.Get(AppColor.Tag)),
            BisectGoodLabel: Brush(colors.Get(AppColor.AnsiTerminalGreenForeNormal)),
            BisectBadLabel: Brush(colors.Get(AppColor.AnsiTerminalRedForeNormal)),
            Warning: Brush(dark ? "#D29922" : "#9A6700"),
            InfoBanner: Brush(dark ? "#1E4A66" : "#87CEFA"),
            ConflictBanner: Brush(dark ? "#7A4A00" : "#FFA500"),
            Lanes: lanes.Count > 0 ? lanes : [Brush(colors.Get(AppColor.GraphNonRelativeBranch))],
            NonRelativeLane: Brush(colors.Get(AppColor.GraphNonRelativeBranch)),
            Colors: colors);
    }

    private static readonly Dictionary<DrawingColor, IBrush> _colorBrushes = [];

    /// <summary>
    ///  A brush of a color git gave a part of a line.
    /// </summary>
    public static IBrush OfColor(DrawingColor color)
    {
        if (!_colorBrushes.TryGetValue(color, out IBrush? brush))
        {
            brush = Brush(color);
            _colorBrushes[color] = brush;
        }

        return brush;
    }

    private static IBrush Brush(DrawingColor color)
        => new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B)).ToImmutable();

    private static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color)).ToImmutable();

    internal sealed record Palette(
        bool IsDark,
        IBrush AddedBackground,
        IBrush RemovedBackground,
        IBrush HunkBackground,
        IBrush Removed,
        IBrush Context,
        IBrush SpaceMark,
        IBrush EndOfLineMark,
        IBrush BranchLabel,
        IBrush RemoteBranchLabel,
        IBrush TagLabel,
        IBrush BisectGoodLabel,
        IBrush BisectBadLabel,
        IBrush Warning,
        IBrush InfoBanner,
        IBrush ConflictBanner,
        IReadOnlyList<IBrush> Lanes,
        IBrush NonRelativeLane,
        AppThemeColors Colors)
    {
        // The syntax colors made for this palette, by the definition's color text.
        public Dictionary<string, IBrush?> SyntaxBrushes { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
