using System.Drawing;
using AwesomeAssertions;
using GitExtensions.Xplat.Core.Settings;
using GitExtUtils.GitUI.Theming;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

// Reads upstream's own theme files from src/app/GitUI/Themes, so a change there shows up here.
internal sealed class AppThemeTests
{
    private string _userThemes = null!;
    private UpstreamThemeService _service = null!;

    [SetUp]
    public void Setup()
    {
        _userThemes = Path.Combine(Path.GetTempPath(), "xplat-themes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_userThemes);
        _service = new UpstreamThemeService(
            new AppThemePaths(Path.Combine(TestContext.CurrentContext.TestDirectory, "Themes"), _userThemes));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_userThemes, recursive: true);

    [Test]
    public void GetThemeIds_should_list_the_system_mode_first_then_the_builtin_and_user_themes()
    {
        File.WriteAllText(Path.Combine(_userThemes, "mine.css"), "@import url(\"dark.css\");");

        IReadOnlyList<ThemeId> ids = _service.GetThemeIds();

        ids[0].Should().Be(ThemeId.WindowsAppColorModeId);
        ids.Should().Contain([
            ThemeId.DefaultLight, ThemeId.DefaultDark, new ThemeId("dark+", isBuiltin: true), new ThemeId("mine")
        ]);
    }

    [Test]
    public void Load_should_read_dark_as_a_dark_theme_with_its_graph_colors()
    {
        AppThemeColors colors = _service.Load(ThemeId.DefaultDark, [], systemIsDark: false);

        colors.IsDark.Should().BeTrue();
        colors.Error.Should().BeNull();
        colors.Get(AppColor.GraphBranch1).ToArgb().Should().Be(ColorTranslator.FromHtml("#db5b93").ToArgb());
        colors.Get(AppColor.GraphBranch8).IsEmpty.Should().BeTrue("dark.css leaves this lane color unused");
        colors.SystemColors.Should().BeEmpty("upstream's themes list the system colors only for reference");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Load_should_give_upstreams_invariant_theme_with_light_system_colors(bool isDark)
    {
        AppThemeColors colors = _service.Load(isDark ? ThemeId.DefaultDark : ThemeId.DefaultLight, [], systemIsDark: isDark);

        colors.InvariantTheme.GetNonEmptyColor(KnownColor.Window).ToArgb().Should().Be(Color.White.ToArgb());
        colors.InvariantTheme.GetNonEmptyColor(KnownColor.WindowText).ToArgb().Should().Be(Color.Black.ToArgb());
    }

    [Test]
    public void Load_should_read_the_system_colors_a_user_theme_overrides()
    {
        File.WriteAllText(Path.Combine(_userThemes, "mine.css"),
            "@import url(\"dark.css\");\n.WindowText { color: #f0f0f0; }\n.Highlight { color: #2864b4; }");

        AppThemeColors colors = _service.Load(new ThemeId("mine"), [], systemIsDark: false);

        colors.Get(KnownColor.WindowText).ToArgb().Should().Be(ColorTranslator.FromHtml("#f0f0f0").ToArgb());
        colors.Get(KnownColor.Highlight).ToArgb().Should().Be(ColorTranslator.FromHtml("#2864b4").ToArgb());
        colors.Get(KnownColor.GrayText).IsEmpty.Should().BeTrue();
    }

    [Test]
    public void LaneColors_should_be_upstreams_distinct_theme_colors_so_the_lane_index_is_upstreams()
    {
        AppThemeColors light = _service.Load(ThemeId.DefaultLight, [], systemIsDark: false);
        AppThemeColors dark = _service.Load(ThemeId.DefaultDark, [], systemIsDark: false);

        // GraphBranch8 is empty in both, so upstream cycles through seven colors.
        light.LaneColors().Should().HaveCount(7).And.OnlyHaveUniqueItems();
        dark.LaneColors().Should().HaveCount(7);
        light.LaneColors()[2].ToArgb().Should().Be(Color.FromArgb(0x24, 0xc2, 0x21).ToArgb());

        GitUI.UserControls.RevisionGrid.Graph.RevisionGraphLaneColor.LaneColorCount = light.LaneColors().Count;
        GitUI.UserControls.RevisionGrid.Graph.RevisionGraphLaneColor.GetColorForLane(9).Should().Be(2,
            "9 % 7, as upstream; the fork computed 9 % 8 = 1");
    }

    [Test]
    public void Load_should_follow_imports_and_apply_the_overrides()
    {
        AppThemeColors colors = _service.Load(new ThemeId("dark+", isBuiltin: true), [], systemIsDark: false);

        colors.Get(AppColor.Branch).ToArgb().Should().Be(ColorTranslator.FromHtml("#00d76b").ToArgb());
        colors.Get(AppColor.GraphBranch1).ToArgb().Should()
            .Be(ColorTranslator.FromHtml("#db5b93").ToArgb(), "dark+ imports dark");
    }

    [Test]
    public void Load_should_apply_the_colorblind_variation()
    {
        AppThemeColors colors = _service.Load(ThemeId.DefaultDark, [ThemeVariations.Colorblind], systemIsDark: false);

        colors.Get(AppColor.RemoteBranch).ToArgb().Should().Be(ColorTranslator.FromHtml("#0080ff").ToArgb());
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void Load_should_resolve_the_system_mode_by_the_operating_system(bool systemIsDark, bool expectedDark)
    {
        _service.Load(ThemeId.WindowsAppColorModeId, [], systemIsDark).IsDark.Should().Be(expectedDark);
    }

    [Test]
    public void Load_should_fall_back_to_the_default_theme_when_a_theme_cannot_be_read()
    {
        File.WriteAllText(Path.Combine(_userThemes, "broken.css"), ".NoSuchColor { color: #000000; }");

        AppThemeColors colors = _service.Load(new ThemeId("broken"), [], systemIsDark: true);

        colors.IsDark.Should().BeFalse();
        colors.Error.Should().Contain("user-defined theme broken").And.Contain("NoSuchColor");
    }

    [Test]
    public void GetNonEmpty_should_give_what_upstreams_dark_css_lists_for_a_dark_theme()
    {
        string css = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "app", "GitUI", "Themes", "dark.css"));
        string listed = css[css.IndexOf("SystemColorMode.Dark listed", StringComparison.Ordinal)..css.IndexOf("*/", css.IndexOf("SystemColorMode.Dark listed", StringComparison.Ordinal), StringComparison.Ordinal)];
        AppThemeColors dark = new(ThemeId.DefaultDark, IsDark: true, new Dictionary<AppColor, Color>());

        System.Text.RegularExpressions.MatchCollection rows = System.Text.RegularExpressions.Regex.Matches(listed, @"^(\w+): ff([0-9a-f]{6})\r?$", System.Text.RegularExpressions.RegexOptions.Multiline);

        rows.Should().NotBeEmpty();
        foreach (System.Text.RegularExpressions.Match row in rows)
        {
            KnownColor name = Enum.Parse<KnownColor>(row.Groups[1].Value);
            dark.GetNonEmpty(name).ToArgb().Should().Be(ColorTranslator.FromHtml("#" + row.Groups[2].Value).ToArgb(), name.ToString());
        }
    }

    // Off Windows .NET answers with Windows XP's colors: beige panels.
    [Test]
    public void GetNonEmpty_should_give_what_upstreams_light_css_lists_off_Windows_and_the_users_colors_on_it()
    {
        string css = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "app", "GitUI", "Themes", "invariant.css"));
        AppThemeColors light = new(ThemeId.DefaultLight, IsDark: false, new Dictionary<AppColor, Color>());
        AppThemeColors fallback = AppThemeColors.From(AppThemeColors.DefaultTheme([]), []);

        int checkedColors = 0;
        foreach (System.Text.RegularExpressions.Match row in System.Text.RegularExpressions.Regex.Matches(css, @"^\.(\w+)\s*\{ color: (#[0-9a-f]{6}); \}", System.Text.RegularExpressions.RegexOptions.Multiline))
        {
            if (!Enum.TryParse(row.Groups[1].Value, out KnownColor name) || !Color.FromKnownColor(name).IsSystemColor)
            {
                continue;
            }

            Color expected = OperatingSystem.IsWindows() ? Color.FromKnownColor(name) : ColorTranslator.FromHtml(row.Groups[2].Value);
            light.GetNonEmpty(name).ToArgb().Should().Be(expected.ToArgb(), name.ToString());
            fallback.GetNonEmpty(name).ToArgb().Should().Be(expected.ToArgb(), $"the default theme's {name}");
            checkedColors++;
        }

        checkedColors.Should().BeGreaterThan(30);
    }

    [Test]
    public void GetNonEmpty_should_prefer_what_the_theme_sets()
    {
        Color own = Color.FromArgb(1, 2, 3);
        AppThemeColors colors = new(ThemeId.DefaultDark, IsDark: true, new Dictionary<AppColor, Color>(),
            SystemColors: new Dictionary<KnownColor, Color> { [KnownColor.Window] = own });

        colors.GetNonEmpty(KnownColor.Window).Should().Be(own);
    }

    private static string RepositoryRoot([System.Runtime.CompilerServices.CallerFilePath] string file = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", "..", ".."));
}
