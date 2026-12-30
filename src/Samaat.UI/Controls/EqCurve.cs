using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// An equalizer preset as a curve: low notes on the left, high notes on the right, louder above the middle line.
/// It draws the gains the earbuds reported and nothing when they reported none.
/// </summary>
public sealed class EqCurve : Control
{
    public static readonly StyledProperty<IReadOnlyList<int>?> GainsProperty =
        AvaloniaProperty.Register<EqCurve, IReadOnlyList<int>?>(nameof(Gains));

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<EqCurve, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<EqCurve, IBrush?>(nameof(Fill));

    /// <summary>The middle line: no change.</summary>
    public static readonly StyledProperty<IBrush?> AxisBrushProperty = AvaloniaProperty.Register<EqCurve, IBrush?>(nameof(AxisBrush));

    /// <summary>The gain that reaches the top or bottom edge; a stronger one stretches the scale instead of leaving it.</summary>
    private const double FullScale = 8;

    private const double LineThickness = 2;

    static EqCurve() => AffectsRender<EqCurve>(GainsProperty, StrokeProperty, FillProperty, AxisBrushProperty);

    public IReadOnlyList<int>? Gains
    {
        get => GetValue(GainsProperty);
        set => SetValue(GainsProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public IBrush? AxisBrush
    {
        get => GetValue(AxisBrushProperty);
        set => SetValue(AxisBrushProperty, value);
    }

    /// <summary>Where each gain sits in a box of <paramref name="size"/>.</summary>
    public static IReadOnlyList<Point> PointsFor(IReadOnlyList<int> gains, Size size)
    {
        var scale = Math.Max(FullScale, gains.Max(Math.Abs));
        var (middle, reach) = (size.Height / 2, (size.Height / 2) - LineThickness);
        return [.. gains.Select((g, i) => new Point(size.Width * i / (gains.Count - 1), middle - (g / scale * reach)))];
    }

    public override void Render(DrawingContext context)
    {
        var middle = Bounds.Height / 2;
        if (Gains is not { Count: > 1 } gains || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        if (AxisBrush is not null)
        {
            context.DrawLine(new Pen(AxisBrush, 1, new DashStyle([3, 4], 0)), new Point(0, middle), new Point(Bounds.Width, middle));
        }

        var points = PointsFor(gains, Bounds.Size);
        if (Fill is not null)
        {
            context.DrawGeometry(Fill, null, Smooth(points, closeAt: middle));
        }

        if (Stroke is not null)
        {
            context.DrawGeometry(null, new Pen(Stroke, LineThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Smooth(points, closeAt: null));
        }
    }

    /// <summary>
    /// The slope at each point (Fritsch and Carlson): the line passes through every gain without swinging past one,
    /// and runs straight through a steady rise instead of flattening at each step.
    /// </summary>
    internal static double[] Slopes(IReadOnlyList<Point> points)
    {
        var steps = points.Zip(points.Skip(1), (a, b) => (b.Y - a.Y) / (b.X - a.X)).ToArray();
        var slopes = new double[points.Count];
        (slopes[0], slopes[^1]) = (steps[0], steps[^1]);
        for (var i = 1; i < steps.Length; i++)
        {
            slopes[i] = steps[i - 1] * steps[i] <= 0 ? 0 : 2 * steps[i - 1] * steps[i] / (steps[i - 1] + steps[i]);
        }

        return slopes;
    }

    private static StreamGeometry Smooth(IReadOnlyList<Point> points, double? closeAt)
    {
        var slopes = Slopes(points);
        var geometry = new StreamGeometry();
        using var path = geometry.Open();
        path.BeginFigure(closeAt is { } y ? new Point(points[0].X, y) : points[0], closeAt is not null);
        if (closeAt is not null)
        {
            path.LineTo(points[0]);
        }

        for (var i = 1; i < points.Count; i++)
        {
            var (from, to) = (points[i - 1], points[i]);
            var third = (to.X - from.X) / 3;
            path.CubicBezierTo(new Point(from.X + third, from.Y + (slopes[i - 1] * third)), new Point(to.X - third, to.Y - (slopes[i] * third)), to);
        }

        if (closeAt is { } end)
        {
            path.LineTo(new Point(points[^1].X, end));
        }

        path.EndFigure(closeAt is not null);
        return geometry;
    }
}
