using GitExtensions.Xplat.Core.Platform;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

/// <summary>
///  The Dock picture outside a bundle on macOS: the logo on the tile macOS draws around the bundle's icon, at the places
///  measured on macOS' own picture of the bundle.
/// </summary>
internal sealed class DockIconPictureTests
{
    private const int LogoSize = 8;
    private const byte Red = 200;
    private const int Alpha = 3;

    [Test]
    public void Compose_should_put_the_logo_on_macOS_tile_with_its_margin_not_over_the_whole_picture()
    {
        byte[] picture = DockIconPicture.Compose(SolidLogo(), LogoSize, premultiplied: false);

        picture.Should().HaveCount(DockIconPicture.Size * DockIconPicture.Size * DockIconPicture.BytesPerPixel);

        // The margin around the tile, its rounded corners included, stays clear; the shadow shows below it only.
        Pixel(picture, 50, 512)[Alpha].Should().Be(0);
        Pixel(picture, 512, 50)[Alpha].Should().Be(0);
        Pixel(picture, 110, 110)[Alpha].Should().Be(0);
        Pixel(picture, 512, 1010)[Alpha].Should().Be(0);
        Pixel(picture, 512, 930)[Alpha].Should().BeInRange(1, 80);

        // The tile: opaque gray, lighter at the top than at the bottom.
        byte[] top = Pixel(picture, 512, 140);
        byte[] bottom = Pixel(picture, 512, 880);
        top[Alpha].Should().Be(255);
        bottom[Alpha].Should().Be(255);
        top[0].Should().Be(top[1]).And.Be(top[2]);
        top[0].Should().BeGreaterThan(bottom[0]);
        byte[] side = Pixel(picture, 140, 512);
        side.Should().Equal(side[0], side[0], side[0], (byte)255);

        // The logo, centered at 690 of 1024 pixels, as macOS draws the bundle's.
        Pixel(picture, 512, 512).Should().Equal(Red, 0, 0, 255);
        Pixel(picture, 168, 512).Should().Equal(Red, 0, 0, 255);
        Pixel(picture, 855, 512).Should().Equal(Red, 0, 0, 255);
        Pixel(picture, 165, 512)[1].Should().NotBe(0);
        Pixel(picture, 858, 512)[1].Should().NotBe(0);
    }

    [Test]
    public void Compose_should_keep_premultiplied_colors_premultiplied()
    {
        byte[] logo = SolidLogo();
        for (int i = 0; i < logo.Length; i += DockIconPicture.BytesPerPixel)
        {
            logo[i] = Red / 2;
            logo[i + Alpha] = 128;
        }

        byte[] picture = DockIconPicture.Compose(logo, LogoSize, premultiplied: true);

        // Half the logo's red over the tile's gray, which shows through the other half.
        byte[] tile = DockIconPicture.Compose(new byte[LogoSize * LogoSize * DockIconPicture.BytesPerPixel], LogoSize, premultiplied: true);
        byte[] center = Pixel(picture, 512, 512);
        byte gray = Pixel(tile, 512, 512)[1];
        center[Alpha].Should().Be(255);
        center[1].Should().BeCloseTo((byte)(gray * 127 / 255), 1);
        center[0].Should().BeCloseTo((byte)((Red / 2) + (gray * 127 / 255)), 1);
    }

    [Test]
    public void Compose_should_refuse_a_logo_that_is_not_square_pixels_of_four_bytes()
    {
        Action compose = () => DockIconPicture.Compose(new byte[10], LogoSize, premultiplied: false);

        compose.Should().Throw<ArgumentException>();
    }

    private static byte[] SolidLogo()
    {
        byte[] logo = new byte[LogoSize * LogoSize * DockIconPicture.BytesPerPixel];
        for (int i = 0; i < logo.Length; i += DockIconPicture.BytesPerPixel)
        {
            logo[i] = Red;
            logo[i + Alpha] = 255;
        }

        return logo;
    }

    private static byte[] Pixel(byte[] picture, int x, int y)
        => picture.AsSpan(((y * DockIconPicture.Size) + x) * DockIconPicture.BytesPerPixel, DockIconPicture.BytesPerPixel).ToArray();
}
