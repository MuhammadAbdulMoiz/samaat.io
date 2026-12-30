using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// The line between two devices with the earbuds (the child) somewhere on it: 0 is the left device, 1 the right one.
/// It shows where a move has got to, which a line of text can't.
/// </summary>
public sealed class MoveTrack : Decorator
{
    public static readonly StyledProperty<double> PositionProperty =
        AvaloniaProperty.Register<MoveTrack, double>(nameof(Position));

    public static readonly StyledProperty<IBrush?> LineBrushProperty =
        AvaloniaProperty.Register<MoveTrack, IBrush?>(nameof(LineBrush));

    private const double LineThickness = 2;
    private const double Gap = 8;

    static MoveTrack()
    {
        AffectsArrange<MoveTrack>(PositionProperty);
        AffectsRender<MoveTrack>(PositionProperty, LineBrushProperty);
    }

    public double Position
    {
        get => GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    public IBrush? LineBrush
    {
        get => GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    // Other earbuds, other place: jump there. Gliding would show a move that never happened (BatteryRing does the same).
    protected override void OnDataContextBeginUpdate()
    {
        base.OnDataContextBeginUpdate();
        SetValue(TransitionsProperty, null);
    }

    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        ClearValue(TransitionsProperty);
    }

    private double ChildLeft(double width, double childWidth) =>
        Math.Max(0, width - childWidth) * Math.Clamp(Position, 0, 1);

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is { } child)
        {
            var size = child.DesiredSize;
            child.Arrange(new Rect(ChildLeft(finalSize.Width, size.Width), (finalSize.Height - size.Height) / 2, size.Width, size.Height));
        }

        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        if (LineBrush is null)
        {
            return;
        }

        // The line stops short of the earbuds on both sides, so they sit in it instead of on it.
        var childWidth = Child?.DesiredSize.Width ?? 0;
        var left = ChildLeft(Bounds.Width, childWidth);
        var y = Bounds.Height / 2;
        var pen = new Pen(LineBrush, LineThickness, lineCap: PenLineCap.Round);
        Line(LineThickness, left - Gap);
        Line(left + childWidth + Gap, Bounds.Width - LineThickness);

        void Line(double from, double to)
        {
            if (to - from > LineThickness)
            {
                context.DrawLine(pen, new Point(from, y), new Point(to, y));
            }
        }
    }
}
