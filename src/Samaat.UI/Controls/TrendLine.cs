using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// A battery's level over time. Each run is one watched stretch (x and y from 0 to 1); between two runs nothing was seen,
/// so nothing is drawn there. The newest level carries a dot.
/// </summary>
public sealed class TrendLine : Control
{
    public static readonly StyledProperty<IReadOnlyList<IReadOnlyList<Point>>?> RunsProperty =
        AvaloniaProperty.Register<TrendLine, IReadOnlyList<IReadOnlyList<Point>>?>(nameof(Runs));

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<TrendLine, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<TrendLine, IBrush?>(nameof(Fill));

    /// <summary>The lines at empty, half and full.</summary>
    public static readonly StyledProperty<IBrush?> GridBrushProperty = AvaloniaProperty.Register<TrendLine, IBrush?>(nameof(GridBrush));

    private const double Dot = 4;

    static TrendLine() => AffectsRender<TrendLine>(RunsProperty, StrokeProperty, FillProperty, GridBrushProperty);

    public IReadOnlyList<IReadOnlyList<Point>>? Runs
    {
        get => GetValue(RunsProperty);
        set => SetValue(RunsProperty, value);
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

    public IBrush? GridBrush
    {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        // Room for the dot, so the newest level isn't cut in half at the edge.
        var area = new Rect(Bounds.Size).Deflate(Dot);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        if (GridBrush is not null)
        {
            foreach (var share in new[] { 0, 0.5, 1 })
            {
                var y = area.Y + (area.Height * share);
                context.DrawLine(new Pen(GridBrush, 1, share == 1 ? null : new DashStyle([3, 4], 0)), new Point(0, y), new Point(Bounds.Width, y));
            }
        }

        if (Runs is not { Count: > 0 } runs || Stroke is null)
        {
            return;
        }

        Point Place(Point p) => new(area.X + (area.Width * p.X), area.Bottom - (area.Height * p.Y));
        var pen = new Pen(Stroke, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        foreach (var run in runs.Where(r => r.Count > 0))
        {
            var points = run.Select(Place).ToList();
            if (Fill is not null && points.Count > 1)
            {
                context.DrawGeometry(Fill, null, new PolylineGeometry(
                    [points[0].WithY(area.Bottom), .. points, points[^1].WithY(area.Bottom)], isFilled: true));
            }

            if (points.Count > 1)
            {
                context.DrawGeometry(null, pen, new PolylineGeometry(points, isFilled: false));
            }
            else
            {
                context.DrawEllipse(Stroke, null, points[0], 1, 1);
            }
        }

        if (runs[^1].Count > 0)
        {
            context.DrawEllipse(Stroke, null, Place(runs[^1][^1]), Dot, Dot);
        }
    }
}
