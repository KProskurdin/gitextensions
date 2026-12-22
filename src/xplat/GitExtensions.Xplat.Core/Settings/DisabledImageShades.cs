namespace GitExtensions.Xplat.Core.Settings;

/// <summary>
///  The colors of WinForms' disabled pictures (the matrix of <c>ToolStripRenderer.CreateDisabledImage</c>): the brightness as
///  a gray that starts well above black.
/// </summary>
public static class DisabledImageShades
{
    private const double RedShare = 0.2125;
    private const double GreenShare = 0.2577;
    private const double BlueShare = 0.0361;
    private const double Lightest = 0.38;
    private const int BytesPerPixel = 4;
    private const int GreenOffset = 1;
    private const int AlphaOffset = 3;
    private const int Opaque = 255;

    /// <summary>
    ///  Grays a row of 32-bit pixels in place.
    /// </summary>
    /// <param name="row">The pixels: red or blue, green, blue or red, opacity.</param>
    /// <param name="redFirst">True for red, green, blue; false for blue, green, red.</param>
    /// <param name="premultiplied">True when the color bytes are scaled by the opacity, as a decoder's usually are.</param>
    public static void TransformRow(Span<byte> row, bool redFirst, bool premultiplied)
    {
        (int red, int blue) = redFirst ? (0, 2) : (2, 0);
        for (int offset = 0; offset < row.Length; offset += BytesPerPixel)
        {
            int scale = premultiplied ? row[offset + AlphaOffset] : Opaque;
            double gray = (row[offset + red] * RedShare) + (row[offset + GreenOffset] * GreenShare)
                          + (row[offset + blue] * BlueShare) + (Lightest * scale);
            byte shade = (byte)Math.Min(scale, gray);
            row[offset + red] = row[offset + GreenOffset] = row[offset + blue] = shade;
        }
    }
}
