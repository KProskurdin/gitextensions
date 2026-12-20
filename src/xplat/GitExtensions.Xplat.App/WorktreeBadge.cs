using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using GitExtensions.Xplat.Core.Repository;

namespace GitExtensions.Xplat.App;

/// <summary>
///  Upstream's <c>AddWorktreeBadge</c> (855bd36c0): the image of a local branch checked out in another worktree, which is the
///  branch's image with a small worktree in its bottom right corner. Upstream adds the two to its image list under the branch
///  images' names with <see cref="RepoObjectNode.WorktreeImageSuffix"/>, which is how the left panel's nodes name them.
/// </summary>
public static class WorktreeBadge
{
    private const string WorktreeImage = "WorkTree";

    // Upstream draws the worktree at 5/8 of the image's size.
    private const int BadgeSizeNumerator = 5;
    private const int BadgeSizeDenominator = 8;

    // Each pixel of the badge is the mean of this many samples across and down, as upstream scales it smoothly.
    private const int SamplesPerPixel = 4;

    private const int BytesPerPixel = 4;
    private const int AlphaIndex = 3;
    private const float MaxChannel = 255f;

    private static readonly Dictionary<string, Bitmap?> _badged = new(StringComparer.Ordinal);

    /// <summary>
    ///  The badged image for a name that ends with <see cref="RepoObjectNode.WorktreeImageSuffix"/>; null for other names.
    /// </summary>
    public static Bitmap? Named(string? name)
    {
        if (name is null || !name.EndsWith(RepoObjectNode.WorktreeImageSuffix, StringComparison.Ordinal))
        {
            return null;
        }

        lock (_badged)
        {
            if (!_badged.TryGetValue(name, out Bitmap? badged))
            {
                badged = Compose(UpstreamImages.Named(name[..^RepoObjectNode.WorktreeImageSuffix.Length]),
                    UpstreamImages.Named(WorktreeImage));
                _badged[name] = badged;
            }

            return badged;
        }
    }

    /// <summary>
    ///  <paramref name="image"/> with <paramref name="badge"/> drawn over its bottom right corner; the image unchanged when
    ///  the two do not have the same 32-bit pixel format.
    /// </summary>
    public static Bitmap? Compose(Bitmap? image, Bitmap? badge)
    {
        if (image is null || badge is null || image.Format != badge.Format || image.AlphaFormat != badge.AlphaFormat
            || image.Format?.BitsPerPixel != BytesPerPixel * 8)
        {
            return image;
        }

        bool premultiplied = image.AlphaFormat != AlphaFormat.Unpremul;
        PixelSize size = image.PixelSize;
        float[] target = ToPremultiplied(Pixels(image), premultiplied);
        float[] source = ToPremultiplied(Pixels(badge), premultiplied);
        int badgeSize = size.Width * BadgeSizeNumerator / BadgeSizeDenominator;
        int left = size.Width - badgeSize;
        int top = size.Height - badgeSize;
        for (int y = 0; y < badgeSize; y++)
        {
            for (int x = 0; x < badgeSize; x++)
            {
                float[] pixel = Sample(source, badge.PixelSize, x, y, badgeSize);
                int offset = (((top + y) * size.Width) + left + x) * BytesPerPixel;
                float coverage = 1 - pixel[AlphaIndex];
                for (int channel = 0; channel < BytesPerPixel; channel++)
                {
                    target[offset + channel] = pixel[channel] + (target[offset + channel] * coverage);
                }
            }
        }

        WriteableBitmap composed = new(size, image.Dpi, image.Format.Value, image.AlphaFormat ?? AlphaFormat.Premul);
        byte[] bytes = FromPremultiplied(target, premultiplied);
        int rowLength = size.Width * BytesPerPixel;
        using ILockedFramebuffer frame = composed.Lock();
        for (int y = 0; y < size.Height; y++)
        {
            Marshal.Copy(bytes, y * rowLength, frame.Address + (y * frame.RowBytes), rowLength);
        }

        return composed;
    }

    // The mean of the source's pixels under the badge's pixel (x, y), with the source scaled to sizeOfBadge.
    private static float[] Sample(float[] source, PixelSize sourceSize, int x, int y, int sizeOfBadge)
    {
        float[] sum = new float[BytesPerPixel];
        for (int sy = 0; sy < SamplesPerPixel; sy++)
        {
            for (int sx = 0; sx < SamplesPerPixel; sx++)
            {
                int u = (int)((x + ((sx + 0.5f) / SamplesPerPixel)) * sourceSize.Width / sizeOfBadge);
                int v = (int)((y + ((sy + 0.5f) / SamplesPerPixel)) * sourceSize.Height / sizeOfBadge);
                int offset = ((Math.Min(v, sourceSize.Height - 1) * sourceSize.Width) + Math.Min(u, sourceSize.Width - 1))
                             * BytesPerPixel;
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

    /// <summary>
    ///  The pixels of a 32-bit <paramref name="bitmap"/>, row by row, in its own format.
    /// </summary>
    internal static byte[] Pixels(Bitmap bitmap)
    {
        PixelSize size = bitmap.PixelSize;
        int stride = size.Width * BytesPerPixel;
        byte[] pixels = new byte[stride * size.Height];
        GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(size), handle.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        return pixels;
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
