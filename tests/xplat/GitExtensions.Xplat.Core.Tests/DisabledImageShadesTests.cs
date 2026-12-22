using AwesomeAssertions;
using GitExtensions.Xplat.Core.Settings;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class DisabledImageShadesTests
{
    [Test]
    public void TransformRow_should_turn_colors_into_light_grays_and_keep_the_opacity()
    {
        byte[] row = [0, 0, 0, 255, 255, 255, 255, 255, 255, 0, 0, 255, 0, 0, 0, 0];

        DisabledImageShades.TransformRow(row, redFirst: true, premultiplied: false);

        row[..4].Should().Equal(96, 96, 96, 255);
        row[4..8].Should().Equal(226, 226, 226, 255);
        row[8..12].Should().Equal(151, 151, 151, 255);
        row[15].Should().Be(0);
    }

    [Test]
    public void TransformRow_should_not_make_a_half_transparent_pixel_lighter_than_its_opacity_allows()
    {
        byte[] row = [128, 128, 128, 128];

        DisabledImageShades.TransformRow(row, redFirst: false, premultiplied: true);

        row.Should().Equal(113, 113, 113, 128);
    }

    [Test]
    public void TransformRow_should_read_the_colors_in_the_given_order()
    {
        byte[] redFirst = [255, 0, 0, 255];
        byte[] blueFirst = [0, 0, 255, 255];

        DisabledImageShades.TransformRow(redFirst, redFirst: true, premultiplied: false);
        DisabledImageShades.TransformRow(blueFirst, redFirst: false, premultiplied: false);

        blueFirst.Should().Equal(redFirst);
    }
}
