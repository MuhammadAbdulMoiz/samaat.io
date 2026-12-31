using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// A circular battery gauge: a full track with an arc for the charge, starting at 12 o'clock. With a <see cref="Tilt"/>
/// it lies on the stage's floor as a ring of light, and the piece standing in it throws a soft shadow.
/// </summary>
public sealed class BatteryRing : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<BatteryRing, double>(nameof(Value));

    /// <summary>False draws only the track (level unknown or not reported).</summary>
    public static readonly StyledProperty<bool> HasValueProperty =
        AvaloniaProperty.Register<BatteryRing, bool>(nameof(HasValue), true);

    public static readonly StyledProperty<double> ThicknessProperty =
        AvaloniaProperty.Register<BatteryRing, double>(nameof(Thickness), 8);

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<BatteryRing, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> ValueBrushProperty =
        AvaloniaProperty.Register<BatteryRing, IBrush?>(nameof(ValueBrush));

    /// <summary>1 faces you; less lies down, as wide as the control and that share as deep.</summary>
    public static readonly StyledProperty<double> TiltProperty =
        AvaloniaProperty.Register<BatteryRing, double>(nameof(Tilt), 1);

    private static readonly RadialGradientBrush Shadow = new()
    {
        GradientStops =
        [
            new GradientStop(Color.FromArgb(0x78, 0, 0, 0), 0),
            new GradientStop(Color.FromArgb(0x30, 0, 0, 0), 0.55),
            new GradientStop(Color.FromArgb(0, 0, 0, 0), 1),
        ],
    };

    static BatteryRing()
    {
        AffectsMeasure<BatteryRing>(TiltProperty, ThicknessProperty);
        AffectsRender<BatteryRing>(TiltProperty, ValueProperty, FilledProperty, HasValueProperty, ThicknessProperty, TrackBrushProperty, ValueBrushProperty);
    }

    /// <summary>0 to 1: how much of the level has been drawn. A device that just came on fills its rings from empty.</summary>
    public static readonly StyledProperty<double> FilledProperty = AvaloniaProperty.Register<BatteryRing, double>(nameof(Filled), 1);

    // A new data context is a different device: its ring fills from empty, because gliding from the previous device's level
    // would read as a battery change that never happened. Value updates for the same device still glide.
    protected override void OnDataContextBeginUpdate()
    {
        base.OnDataContextBeginUpdate();
        SetValue(TransitionsProperty, null);
        Filled = 0;
    }

    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        ClearValue(TransitionsProperty);
        Filled = 1;
    }

    public double Filled
    {
        get => GetValue(FilledProperty);
        set => SetValue(FilledProperty, value);
    }

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool HasValue
    {
        get => GetValue(HasValueProperty);
        set => SetValue(HasValueProperty, value);
    }

    public double Thickness
    {
        get => GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public IBrush? ValueBrush
    {
        get => GetValue(ValueBrushProperty);
        set => SetValue(ValueBrushProperty, value);
    }

    public double Tilt
    {
        get => GetValue(TiltProperty);
        set => SetValue(TiltProperty, value);
    }

    // Lying down, the depth follows from the width.
    protected override Size MeasureOverride(Size availableSize) =>
        Tilt < 1 && double.IsFinite(availableSize.Width)
            ? new Size(0, ((availableSize.Width - Thickness) * Tilt) + Thickness)
            : base.MeasureOverride(availableSize);

    public override void Render(DrawingContext context)
    {
        var size = Tilt < 1 ? Bounds.Width : Math.Min(Bounds.Width, Bounds.Height);
        var radius = (size - Thickness) / 2;
        if (radius <= 0)
        {
            return;
        }

        var depth = radius * Math.Clamp(Tilt, 0.05, 1);

        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        if (Tilt < 1)
        {
            context.DrawEllipse(Shadow, null, center, radius * 0.82, depth * 0.72);
        }

        if (TrackBrush is not null)
        {
            context.DrawEllipse(null, new Pen(TrackBrush, Thickness), center, radius, depth);
        }

        var fraction = Math.Clamp(Value * Filled / 100.0, 0, 1);
        if (!HasValue || ValueBrush is null || fraction <= 0)
        {
            return;
        }

        var pen = new Pen(ValueBrush, Thickness, lineCap: PenLineCap.Round);
        if (fraction >= 0.999)
        {
            context.DrawEllipse(null, pen, center, radius, depth);
            return;
        }

        var angle = fraction * 2 * Math.PI;
        var start = new Point(center.X, center.Y - depth);
        var end = new Point(center.X + radius * Math.Sin(angle), center.Y - depth * Math.Cos(angle));
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(start, false);
            ctx.ArcTo(end, new Size(radius, depth), 0, fraction > 0.5, SweepDirection.Clockwise);
            ctx.EndFigure(false);
        }

        context.DrawGeometry(null, pen, geometry);
    }
}
