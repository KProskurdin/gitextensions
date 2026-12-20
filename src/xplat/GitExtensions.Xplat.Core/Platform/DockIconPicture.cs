namespace GitExtensions.Xplat.Core.Platform;

/// <summary>
///  The Dock picture of the app run outside a bundle on macOS: the logo on the light rounded tile that macOS itself puts
///  around the bundle's .icns, measured on macOS 2026-12-20 (<c>NSWorkspace iconForFile:</c> of the bundle). The logo alone
///  has no margin, so set as it is it filled the whole Dock tile, larger than every other icon and unlike the bundle's.
/// </summary>
public static class DockIconPicture
{
    /// <summary>
    ///  The picture's width and height in pixels, as macOS draws an app's icon at its largest.
    /// </summary>
    public const int Size = 1024;

    /// <summary>
    ///  The bytes of a pixel, in the logo and in the picture.
    /// </summary>
    public const int BytesPerPixel = 4;

    private const int AlphaIndex = 3;
    private const float MaxChannel = 255f;

    // Apple's icon grid: the tile is 824 of 1024 pixels, centered; its corners, which macOS draws as continuous curves,
    // are within a pixel at the Dock's sizes of a circle of this radius.
    private const float TileInset = 100f;
    private const float TileSize = 824f;
    private const float CornerRadius = 222f;

    // macOS draws the bundle's logo at 690 of 1024 pixels, centered on the tile.
    private const float LogoSize = 690f;

    // The tile's gray, lighter at the top; a light rim along its top and bottom edges, a darker one along its sides.
    private const float TopGray = 232 / MaxChannel;
    private const float BottomGray = 192 / MaxChannel;
    private const float SideRimGray = 188 / MaxChannel;
    private const float RimWidth = 6f;

    // The shadow below the tile: the tile moved down and faded out over this many pixels.
    private const float ShadowOffset = 8f;
    private const float ShadowSpread = 40f;
    private const float ShadowAlpha = 0.18f;

    // Each logo pixel is the mean of this many samples across and down, so that the enlarged logo is smooth.
    private const int SamplesPerPixel = 3;

    /// <summary>
    ///  The picture, <see cref="Size"/> pixels square, 4 bytes a pixel with the alpha last, from a square logo of
    ///  <paramref name="logoSize"/> pixels in the same layout; the colors are multiplied by the alpha in both when
    ///  <paramref name="premultiplied"/> is set. The channels other than the alpha keep the logo's order, as the tile is gray.
    /// </summary>
    public static byte[] Compose(byte[] logo, int logoSize, bool premultiplied)
    {
        ArgumentNullException.ThrowIfNull(logo);
        if (logoSize <= 0 || logo.Length != logoSize * logoSize * BytesPerPixel)
        {
            throw new ArgumentException($"The logo must be {logoSize} pixels square, {BytesPerPixel} bytes a pixel.", nameof(logo));
        }

        float[] source = ToPremultiplied(logo, premultiplied);
        float[] picture = new float[Size * Size * BytesPerPixel];
        float logoLeft = (Size - LogoSize) / 2;
        float logoTop = (Size - LogoSize) / 2;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int offset = ((y * Size) + x) * BytesPerPixel;
                float centerX = x + 0.5f;
                float centerY = y + 0.5f;
                float inside = -TileDistance(centerX, centerY);

                // The tile over its shadow: the coverage of its edge is the pixel's area inside it.
                float coverage = Math.Clamp(inside + 0.5f, 0, 1);
                float shadow = ShadowAlpha * (1 - Smooth(Math.Max(0, TileDistance(centerX, centerY - ShadowOffset)) / ShadowSpread));
                float gray = TileGray(centerY, inside);
                float alpha = coverage + (shadow * (1 - coverage));
                for (int channel = 0; channel < AlphaIndex; channel++)
                {
                    picture[offset + channel] = gray * coverage;
                }

                picture[offset + AlphaIndex] = alpha;

                float u = x - logoLeft;
                float v = y - logoTop;
                if (u >= 0 && v >= 0 && u < LogoSize && v < LogoSize)
                {
                    DrawOver(picture, offset, Sample(source, logoSize, u, v));
                }
            }
        }

        return FromPremultiplied(picture, premultiplied);
    }

    // The distance from the tile's edge, negative inside it.
    private static float TileDistance(float x, float y)
    {
        float half = TileSize / 2;
        float center = TileInset + half;
        float dx = Math.Abs(x - center) - (half - CornerRadius);
        float dy = Math.Abs(y - center) - (half - CornerRadius);
        float outside = MathF.Sqrt((Math.Max(dx, 0) * Math.Max(dx, 0)) + (Math.Max(dy, 0) * Math.Max(dy, 0)));
        return outside + Math.Min(Math.Max(dx, dy), 0) - CornerRadius;
    }

    private static float TileGray(float y, float inside)
    {
        float down = Math.Clamp((y - TileInset) / TileSize, 0, 1);
        float gray = TopGray + ((BottomGray - TopGray) * down);
        if (inside >= RimWidth)
        {
            return gray;
        }

        // Light where the edge runs across (top and bottom), dark where it runs down (the sides).
        float across = Math.Abs((down * 2) - 1);
        float rim = SideRimGray + ((1 - SideRimGray) * across * across);
        float weight = 1 - (Math.Max(inside, 0) / RimWidth);
        return gray + ((rim - gray) * weight);
    }

    private static float Smooth(float t)
    {
        float clamped = Math.Clamp(t, 0, 1);
        return clamped * clamped * (3 - (2 * clamped));
    }

    private static void DrawOver(float[] picture, int offset, float[] pixel)
    {
        float coverage = 1 - pixel[AlphaIndex];
        for (int channel = 0; channel < BytesPerPixel; channel++)
        {
            picture[offset + channel] = pixel[channel] + (picture[offset + channel] * coverage);
        }
    }

    // The mean of the logo's pixels under the picture's pixel whose corner is (u, v) in the logo's square.
    private static float[] Sample(float[] source, int sourceSize, float u, float v)
    {
        float[] sum = new float[BytesPerPixel];
        float scale = sourceSize / LogoSize;
        for (int sy = 0; sy < SamplesPerPixel; sy++)
        {
            for (int sx = 0; sx < SamplesPerPixel; sx++)
            {
                int column = Math.Min((int)((u + ((sx + 0.5f) / SamplesPerPixel)) * scale), sourceSize - 1);
                int row = Math.Min((int)((v + ((sy + 0.5f) / SamplesPerPixel)) * scale), sourceSize - 1);
                int offset = ((row * sourceSize) + column) * BytesPerPixel;
                for (int channel = 0; channel < BytesPerPixel; channel++)
                {
                    sum[channel] += source[offset + channel];
                }
            }
        }

        for (int channel = 0; channel < BytesPerPixel; channel++)
        {
            sum[channel] /= SamplesPerPixel * SamplesPerPixel;
        }

        return sum;
    }

    // Each channel from 0 to 1, the colors multiplied by the alpha, so that scaling and drawing over are plain sums.
    private static float[] ToPremultiplied(byte[] pixels, bool premultiplied)
    {
        float[] values = new float[pixels.Length];
        for (int i = 0; i < pixels.Length; i += BytesPerPixel)
        {
            float alpha = pixels[i + AlphaIndex] / MaxChannel;
            for (int channel = 0; channel < BytesPerPixel; channel++)
            {
                float value = pixels[i + channel] / MaxChannel;
                values[i + channel] = premultiplied || channel == AlphaIndex ? value : value * alpha;
            }
        }

        return values;
    }

    private static byte[] FromPremultiplied(float[] values, bool premultiplied)
    {
        byte[] pixels = new byte[values.Length];
        for (int i = 0; i < values.Length; i += BytesPerPixel)
        {
            float alpha = values[i + AlphaIndex];
            for (int channel = 0; channel < BytesPerPixel; channel++)
            {
                float value = premultiplied || channel == AlphaIndex || alpha == 0 ? values[i + channel] : values[i + channel] / alpha;
                pixels[i + channel] = (byte)Math.Clamp(MathF.Round(value * MaxChannel), 0, MaxChannel);
            }
        }

        return pixels;
    }
}
