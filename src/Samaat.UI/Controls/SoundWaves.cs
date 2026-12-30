using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// Concentric rings fading outwards from a point: the "hearing" motif behind the device hero. <see cref="Reach"/> says
/// how much of the outside world comes in, so the rings pull close under noise cancelling and open up in transparency.
/// <see cref="Pulse"/> sends one bright ring outwards, once, when the earbuds connect.
/// </summary>
public sealed class SoundWaves : Control
{
    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<SoundWaves, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<int> CountProperty =
        AvaloniaProperty.Register<SoundWaves, int>(nameof(Count), 7);

    /// <summary>Origin as a fraction of the bounds.</summary>
    public static readonly StyledProperty<RelativePoint> OriginProperty =
        AvaloniaProperty.Register<SoundWaves, RelativePoint>(nameof(Origin), new RelativePoint(0.72, 0.5, RelativeUnit.Relative));

    /// <summary>0 to 1: the share of the rings, from the middle out, that show at full strength.</summary>
    public static readonly StyledProperty<double> ReachProperty =
        AvaloniaProperty.Register<SoundWaves, double>(nameof(Reach), 1);

    /// <summary>0 to 1: how far the connect ring has travelled. It doesn't show at either end.</summary>
    public static readonly StyledProperty<double> PulseProperty =
        AvaloniaProperty.Register<SoundWaves, double>(nameof(Pulse));

    /// <summary>How strong the innermost ring is.</summary>
    public static readonly StyledProperty<double> RingOpacityProperty =
        AvaloniaProperty.Register<SoundWaves, double>(nameof(RingOpacity), 1);

    public static readonly StyledProperty<double> RingThicknessProperty =
        AvaloniaProperty.Register<SoundWaves, double>(nameof(RingThickness), 1);

    /// <summary>What's left of a ring beyond the reach: enough to see that sound is being held back, not missing.</summary>
    private const double Hushed = 0.16;

    /// <summary>What's left of the outermost ring's strength inside the reach.</summary>
    private const double Farthest = 0.35;

    static SoundWaves()
    {
        AffectsRender<SoundWaves>(StrokeProperty, CountProperty, OriginProperty, ReachProperty, PulseProperty, RingOpacityProperty, RingThicknessProperty);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public int Count
    {
        get => GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }

    public RelativePoint Origin
    {
        get => GetValue(OriginProperty);
        set => SetValue(OriginProperty, value);
    }

    public double Reach
    {
        get => GetValue(ReachProperty);
        set => SetValue(ReachProperty, value);
    }

    public double Pulse
    {
        get => GetValue(PulseProperty);
        set => SetValue(PulseProperty, value);
    }

    public double RingOpacity
    {
        get => GetValue(RingOpacityProperty);
        set => SetValue(RingOpacityProperty, value);
    }

    public double RingThickness
    {
        get => GetValue(RingThicknessProperty);
        set => SetValue(RingThicknessProperty, value);
    }

    /// <summary>The strength of ring <paramref name="ring"/> (1 is the innermost) of <paramref name="count"/>, before <see cref="RingOpacity"/>.</summary>
    public static double RingStrength(int ring, int count, double reach)
    {
        var fade = 1 - ((1 - Farthest) * (ring - 1) / Math.Max(1, count - 1));
        // The edge of the reach is one ring wide, so it glides instead of ticking from ring to ring.
        var inside = Math.Clamp((Math.Clamp(reach, 0, 1) * count) - ring + 1, 0, 1);
        return fade * (Hushed + ((1 - Hushed) * inside));
    }

    public override void Render(DrawingContext context)
    {
        if (Stroke is null || Count <= 0)
        {
            return;
        }

        var center = Origin.ToPixels(Bounds.Size);
        var step = Math.Max(Bounds.Width, Bounds.Height) / (Count + 1) * 0.75;
        for (var i = 1; i <= Count; i++)
        {
            using (context.PushOpacity(RingOpacity * RingStrength(i, Count, Reach)))
            {
                var radius = step * i;
                context.DrawEllipse(null, new Pen(Stroke, RingThickness), center, radius, radius);
            }
        }

        if (Pulse is > 0 and < 1)
        {
            using (context.PushOpacity(0.8 * (1 - Pulse)))
            {
                var radius = step * Count * Pulse;
                context.DrawEllipse(null, new Pen(Stroke, RingThickness + 1), center, radius, radius);
            }
        }
    }
}
