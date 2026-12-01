using System.Runtime.CompilerServices;
using System.Xml;
using AwesomeAssertions;
using GitExtensions.Xplat.Core.Diff;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class SyntaxHighlightingTests
{
    [Test]
    public void Every_upstream_definition_is_read()
    {
        SyntaxDefinitions.All.Count.Should().BeGreaterThan(80);
        SyntaxDefinitions.ForFile("src/Program.cs")!.Name.Should().Be("C#");
        SyntaxDefinitions.ForFile("run.BAT")!.Name.Should().Be("Batch");
        SyntaxDefinitions.ForFile("README").Should().BeNull();
    }

    // Upstream chooses a definition by SyntaxModes.xml's extensions, which some .xshd files list differently (C's ".h",
    // SQL's ".tsql", YAML's ".yaml,.yml"); and every definition must load (YAML's has no RuleSets element around its rule
    // set, and was dropped with "No default rule set"). An extension two modes list goes to the later one, case aside, as in
    // upstream's dictionary: ".c" and ".h" are C++.
    [Test]
    public void Every_extension_of_upstreams_syntax_modes_finds_its_definition()
    {
        XmlDocument modes = new() { XmlResolver = null };
        modes.Load(UpstreamResource("SyntaxModes.xml"));
        Dictionary<string, string> expected = new(StringComparer.OrdinalIgnoreCase);
        foreach (XmlElement mode in modes.GetElementsByTagName("Mode").OfType<XmlElement>())
        {
            foreach (string extension in mode.GetAttribute("extensions").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                expected[extension] = mode.GetAttribute("name");
            }
        }

        expected.ToDictionary(entry => entry.Key, entry => SyntaxDefinitions.ForFile($"dir/file{entry.Key}")?.Name)
            .Should().BeEquivalentTo(expected);
        SyntaxDefinitions.All.Should().HaveCount(modes.GetElementsByTagName("Mode").Count);
        SyntaxDefinitions.ForFile("a.vcxproj.filters")!.Name.Should().Be("XML", "upstream matches the end of the name");
        SyntaxDefinitions.ForFile("x.c")!.Name.Should().Be("C++");
    }

    // Upstream added these to the .xshd files only, which its lookup never reads; the app finds them there after
    // SyntaxModes.xml's.
    [TestCase("GitExtensions.slnx", "XML")]
    [TestCase("a.slnf", "JSON")]
    [TestCase(".vsconfig", "JSON")]
    public void An_extension_only_a_definition_lists_finds_it(string path, string name)
        => SyntaxDefinitions.ForFile(path)!.Name.Should().Be(name);

    [Test]
    public void A_yaml_line_has_upstreams_key_comment_and_keyword_colors()
    {
        SyntaxHighlighter highlighter = new(SyntaxDefinitions.ForFile("ci.yml")!);
        const string line = "enabled: true # note";

        IReadOnlyList<SyntaxRun> runs = highlighter.HighlightLine(line);

        StyleOf(line, runs, "enabled").Should().Be("Blue");
        StyleOf(line, runs, " true").Should().Be("Purple");
        StyleOf(line, runs, "# note").Should().Be("Green");
    }

    [Test]
    public void A_csharp_line_has_upstreams_keyword_string_comment_and_number_colors()
    {
        SyntaxHighlighter highlighter = new(SyntaxDefinitions.ForFile("a.cs")!);
        const string line = "int x = 42; string s = \"hi\"; // note";

        IReadOnlyList<SyntaxRun> runs = highlighter.HighlightLine(line);

        StyleOf(line, runs, "int").Should().Be("#2d7c6d", "upstream colors type keywords apart");
        StyleOf(line, runs, "42").Should().Be("DarkBlue");
        StyleOf(line, runs, "\"hi\"").Should().Be("Maroon");
        StyleOf(line, runs, "// note").Should().Be("Green");
        StyleOf(line, runs, "x").Should().BeNull();
        runs.Sum(run => run.Length).Should().Be(line.Length);
    }

    [Test]
    public void A_block_comment_carries_on_to_the_next_line_until_it_ends()
    {
        SyntaxHighlighter highlighter = new(SyntaxDefinitions.ForFile("a.cs")!);

        highlighter.HighlightLine("int a; /* start");
        IReadOnlyList<SyntaxRun> second = highlighter.HighlightLine("still int */ int b;");

        StyleOf("still int */ int b;", second, "still").Should().Be("Green");
        StyleOf("still int */ int b;", second, " int b").Should().Be("#2d7c6d");

        highlighter.HighlightLine("int a; /* again");
        highlighter.Reset();
        StyleOf("int c;", highlighter.HighlightLine("int c;"), "int").Should().Be("#2d7c6d");
    }

    private static Stream UpstreamResource(string name, [CallerFilePath] string thisFile = "")
        => File.OpenRead(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..",
            "externals", "ICSharpCode.TextEditor", "Project", "Resources", name)));

    // The color of the run that covers the first character of the first occurrence of the text (after leading spaces).
    private static string? StyleOf(string line, IReadOnlyList<SyntaxRun> runs, string text)
    {
        int index = line.IndexOf(text, StringComparison.Ordinal) + (text.Length - text.TrimStart().Length);
        return runs.Single(run => run.Start <= index && index < run.Start + run.Length).Style?.Color;
    }
}
