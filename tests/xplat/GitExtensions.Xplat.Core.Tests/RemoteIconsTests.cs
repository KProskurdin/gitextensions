using System.Drawing;
using GitExtensions.Xplat.Core.CommitHistory;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class RemoteIconsTests
{
    private static readonly Color Default = Color.FromArgb(0, 0, 255);

    [Test]
    public void IsColorUnique_should_tell_a_remote_apart_only_when_no_other_has_its_color()
    {
        string[] remotes = ["origin", "upstream", "fork"];
        Dictionary<string, Color> colors = new() { ["upstream"] = Color.Red, ["fork"] = Color.Green };

        RemoteIcons.IsColorUnique("origin", remotes, colors, Default).Should().BeTrue("the only one with the default color");
        RemoteIcons.IsColorUnique("upstream", remotes, colors, Default).Should().BeTrue();
        RemoteIcons.IsColorUnique("origin", remotes, new Dictionary<string, Color> { ["upstream"] = Color.Red }, Default)
            .Should().BeFalse("fork has the default color too");
        RemoteIcons.IsColorUnique("upstream", remotes, new Dictionary<string, Color> { ["upstream"] = Color.Red, ["fork"] = Color.FromArgb(255, 0, 0) }, Default)
            .Should().BeFalse("the same color, however it was given");
        RemoteIcons.IsColorUnique("origin", ["origin"], null, Default).Should().BeTrue("a single remote");
    }

    [Test]
    public void ShortName_should_drop_the_remotes_name_only_when_the_label_starts_with_it()
    {
        RemoteIcons.ShortName("origin", "origin").Should().BeEmpty();
        RemoteIcons.ShortName("origin/feature/x", "origin").Should().Be("feature/x");
        RemoteIcons.ShortName("origins/main", "origin").Should().BeNull();
        RemoteIcons.ShortName("main", "origin").Should().BeNull();
    }
}
