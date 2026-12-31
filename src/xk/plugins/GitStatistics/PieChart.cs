using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Brushes = Avalonia.Media.Brushes;
using Color = Avalonia.Media.Color;
using Control = Avalonia.Controls.Control;
using Pen = Avalonia.Media.Pen;
using Point = Avalonia.Point;
using Size = Avalonia.Size;
using ToolTip = Avalonia.Controls.ToolTip;

namespace GitExtensions.Plugins.GitStatistics;

/// <summary>
///  The statistics window's pie, as upstream's <c>PieChartControl</c> draws it: a pie with depth, one slice per value in
///  upstream's colors, edged a little darker than the slice. The slice under the pointer is lighter and its text is the
///  tooltip. Upstream's <c>PieChart3D</c> draws through System.Drawing; this draws the one style the form sets.
/// </summary>
public sealed class PieChart : Control
{
    private const double PieMargin = 10;

    // Upstream's SetSliceRelativeHeight and the designer's InitialAngle.
    private const double RelativeDepth = 0.2;
    private const double StartAngle = -30;

    // Upstream's ColorUtil.BrightnessEnhancementFactor1.
    private const double BrightnessChange = 0.3;
    private const int NoSlice = -1;

    // Upstream's DecentColors.
    private static readonly Color[] _colors =
    [
        Colors.Red, Colors.Yellow, Colors.DodgerBlue, Colors.LightGreen, Colors.Coral, Colors.Goldenrod, Colors.YellowGreen,
        Colors.MediumPurple, Colors.LightGray, Colors.Brown, Colors.Pink, Colors.DarkBlue, Colors.Purple,
    ];

    private decimal[] _values = [];
    private int _highlighted = NoSlice;

    /// <summary>
    ///  One text per slice, in the order of the values.
    /// </summary>
    public IReadOnlyList<string> ToolTips { get; set; } = [];

    public IReadOnlyList<decimal> Values => _values;

    public void SetValues(decimal[] values)
    {
        _values = values;
        _highlighted = NoSlice;
        InvalidateVisual();
    }

    /// <summary>
    ///  The slice at <paramref name="point"/> (in the control's coordinates), or -1 outside the pie.
    /// </summary>
    public int SliceAt(Point point)
    {
        (Point center, Size radius, double depth) = Shape();
        if (_values.Sum() <= 0 || radius.Width <= 0)
        {
            return NoSlice;
        }

        double x = (point.X - center.X) / radius.Width;
        double y = (point.Y - center.Y) / radius.Height;
        if ((x * x) + (y * y) <= 1)
        {
            return SliceAtAngle(Math.Atan2(y, x) * 180 / Math.PI);
        }

        // The side: below the front half of the edge, as deep as the pie.
        if (Math.Abs(x) > 1)
        {
            return NoSlice;
        }

        double edge = center.Y + (radius.Height * Math.Sqrt(1 - (x * x)));
        return point.Y >= edge && point.Y <= edge + depth ? SliceAtAngle(Math.Acos(x) * 180 / Math.PI) : NoSlice;
    }

    // Square, as upstream's SetPieStyle makes it.
    protected override Size MeasureOverride(Size availableSize)
    {
        double side = Math.Min(availableSize.Width, availableSize.Height);
        return double.IsInfinity(side) ? default : new Size(side, side);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int slice = SliceAt(e.GetPosition(this));
        ToolTip.SetTip(this, slice >= 0 && slice < ToolTips.Count ? ToolTips[slice] : null);
        Highlight(slice);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Highlight(NoSlice);
    }

    public override void Render(DrawingContext context)
    {
        (Point center, Size radius, double depth) = Shape();
        if (_values.Sum() <= 0 || radius.Width <= 0)
        {
            return;
        }

        // The whole control answers to the pointer, so the highlight ends when the pointer leaves a slice.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        List<(double Start, double Sweep)> slices = Slices();
        for (int i = 0; i < slices.Count; i++)
        {
            Color color = ColorOf(i);
            foreach ((double from, double to) in FrontParts(slices[i].Start, slices[i].Start + slices[i].Sweep))
            {
                context.DrawGeometry(SideBrush(color, center, radius), EdgePen(color), Side(center, radius, depth, from, to));
            }
        }

        for (int i = 0; i < slices.Count; i++)
        {
            (double start, double sweep) = slices[i];
            Color color = ColorOf(i);
            IBrush fill = new SolidColorBrush(color);
            if (sweep >= 360)
            {
                context.DrawEllipse(fill, EdgePen(color), center, radius.Width, radius.Height);
            }
            else if (sweep > 0)
            {
                context.DrawGeometry(fill, EdgePen(color), Top(center, radius, start, sweep));
            }
        }
    }

    private Color ColorOf(int slice)
    {
        Color color = _colors[slice % _colors.Length];
        return slice == _highlighted ? Lighter(color) : color;
    }

    private void Highlight(int slice)
    {
        if (_highlighted != slice)
        {
            _highlighted = slice;
            InvalidateVisual();
        }
    }

    // The top ellipse's center and radii, and the height of the side under it.
    private (Point Center, Size Radius, double Depth) Shape()
    {
        double width = Math.Max(0, Bounds.Width - (2 * PieMargin));
        double height = Math.Max(0, Bounds.Height - (2 * PieMargin));
        Size radius = new(width / 2, height * (1 - RelativeDepth) / 2);
        return (new Point(PieMargin + radius.Width, PieMargin + radius.Height), radius, height * RelativeDepth);
    }

    private int SliceAtAngle(double angle)
    {
        double fromStart = (((angle - StartAngle) % 360) + 360) % 360;
        List<(double Start, double Sweep)> slices = Slices();
        int slice = slices.FindIndex(slice => fromStart <= slice.Start - StartAngle + slice.Sweep);
        return slice >= 0 ? slice : slices.Count - 1;
    }

    private List<(double Start, double Sweep)> Slices()
    {
        decimal total = _values.Sum();
        List<(double Start, double Sweep)> slices = [];
        double start = StartAngle;
        foreach (decimal value in _values)
        {
            double sweep = (double)(value / total) * 360;
            slices.Add((start, sweep));
            start += sweep;
        }

        return slices;
    }

    private static Color Darker(Color color, double change)
        => Color.FromArgb(color.A, (byte)(color.R * (1 - change)), (byte)(color.G * (1 - change)), (byte)(color.B * (1 - change)));

    private static Pen EdgePen(Color color) => new(new SolidColorBrush(Darker(color, BrightnessChange)));

    // The parts of an arc on the front half of the pie (0 to 180 degrees, y downwards), where its side is visible.
    private static IEnumerable<(double From, double To)> FrontParts(double start, double end)
    {
        for (double front = 0; front <= 360; front += 360)
        {
            double from = Math.Max(start, front);
            double to = Math.Min(end, front + 180);
            if (to > from)
            {
                yield return (from, to);
            }
        }
    }

    private static Color Lighter(Color color)
    {
        return Color.FromArgb(color.A, Change(color.R), Change(color.G), Change(color.B));

        static byte Change(byte part) => (byte)(part + ((255 - part) * BrightnessChange));
    }

    private static Point PointAt(Point center, Size radius, double angle)
    {
        double radians = angle * Math.PI / 180;
        return new Point(center.X + (radius.Width * Math.Cos(radians)), center.Y + (radius.Height * Math.Sin(radians)));
    }

    private static StreamGeometry Side(Point center, Size radius, double depth, double from, double to)
    {
        Point down = new(0, depth);
        StreamGeometry geometry = new();
        using StreamGeometryContext path = geometry.Open();
        path.BeginFigure(PointAt(center, radius, from), isFilled: true);
        path.ArcTo(PointAt(center, radius, to), radius, 0, isLargeArc: false, SweepDirection.Clockwise);
        path.LineTo(PointAt(center, radius, to) + down);
        path.ArcTo(PointAt(center, radius, from) + down, radius, 0, isLargeArc: false, SweepDirection.CounterClockwise);
        path.EndFigure(isClosed: true);
        return geometry;
    }

    // Upstream's CreateBrushForPeriphery: lit near the left edge, darkest at the right.
    private static LinearGradientBrush SideBrush(Color color, Point center, Size radius)
        => new()
        {
            StartPoint = new RelativePoint(center.X - radius.Width, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(center.X + radius.Width, 0, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(Darker(color, BrightnessChange / 2), 0),
                new GradientStop(color, 0.1),
                new GradientStop(Darker(color, BrightnessChange), 1),
            },
        };

    private static StreamGeometry Top(Point center, Size radius, double startAngle, double sweep)
    {
        StreamGeometry geometry = new();
        using StreamGeometryContext path = geometry.Open();
        path.BeginFigure(center, isFilled: true);
        path.LineTo(PointAt(center, radius, startAngle));
        path.ArcTo(PointAt(center, radius, startAngle + sweep), radius, 0, sweep > 180, SweepDirection.Clockwise);
        path.EndFigure(isClosed: true);
        return geometry;
    }
}
