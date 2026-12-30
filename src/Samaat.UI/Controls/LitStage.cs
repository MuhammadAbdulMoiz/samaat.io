using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Samaat.UI.Controls;

/// <summary>
/// The stage a device stands on: a wall, a floor and a pool of light, in the tone of the device's own picture
/// (<see cref="StageTone"/>). Sound runs over the floor as rings: <see cref="Reach"/> says how much of the outside world
/// comes in, so they stop close by under noise cancelling and run on in transparency, and <see cref="Pulse"/> sends one
/// ring outwards, once, when the earbuds connect.
/// </summary>
public sealed class LitStage : Control
{
    /// <summary>How flat a circle on the floor looks. The battery rings lie on the same floor (<see cref="BatteryRing.Tilt"/>).</summary>
    public const double FloorTilt = 0.27;

    public static readonly StyledProperty<Color> ToneProperty =
        AvaloniaProperty.Register<LitStage, Color>(nameof(Tone), StageTone.Neutral);

    /// <summary>How far above the anchor's bottom edge the floor's middle is, at the anchor's own scale.</summary>
    public static readonly StyledProperty<double> FloorProperty = AvaloniaProperty.Register<LitStage, double>(nameof(Floor), 90);

    /// <summary>
    /// What stands on the floor: while it shows, the light and the sound rings gather around its middle, at its bottom
    /// edge less <see cref="Floor"/>. Without it the stage is only the light, for a page's short header.
    /// </summary>
    public static readonly StyledProperty<Visual?> AnchorProperty = AvaloniaProperty.Register<LitStage, Visual?>(nameof(Anchor));

    /// <summary>The first sound ring's radius, outside everything that stands on the floor, at the anchor's own scale.</summary>
    public static readonly StyledProperty<double> InnerRingProperty = AvaloniaProperty.Register<LitStage, double>(nameof(InnerRing), 330);

    public static readonly StyledProperty<double> ReachProperty = AvaloniaProperty.Register<LitStage, double>(nameof(Reach), 1);

    public static readonly StyledProperty<double> PulseProperty = AvaloniaProperty.Register<LitStage, double>(nameof(Pulse));

    /// <summary>How flat the ring that Cancelling closes is: a little rounder where the pieces' levels are written inside it.</summary>
    public static readonly StyledProperty<double> ShieldTiltProperty = AvaloniaProperty.Register<LitStage, double>(nameof(ShieldTilt), FloorTilt);

    /// <summary>1 with the lights up, 0 with them turned down: the device isn't connected here.</summary>
    public static readonly StyledProperty<double> LightProperty = AvaloniaProperty.Register<LitStage, double>(nameof(Light), 1);

    private const int Rings = 7;

    /// <summary>What's left of a ring beyond the reach: enough to see that sound is being held back, not missing.</summary>
    private const double Hushed = 0.16;

    /// <summary>What's left of the outermost ring's strength inside the reach.</summary>
    private const double Farthest = 0.35;

    static LitStage() => AffectsRender<LitStage>(ToneProperty, AnchorProperty, FloorProperty, InnerRingProperty, ReachProperty, PulseProperty, LightProperty, ShieldTiltProperty);

    private Rect? _drawnAt;

    public LitStage()
    {
        IsHitTestVisible = false;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        // The anchor can move without this control being laid out again: a longer name wraps, a warning appears.
        LayoutUpdated += (_, _) =>
        {
            if (AnchorBox() != _drawnAt)
            {
                InvalidateVisual();
            }
        };
    }

    /// <summary>How closed the ring around the device is: 1 when hardly any sound comes in, 0 from halfway on.</summary>
    public static double Shield(double reach) => Math.Clamp((0.6 - reach) / 0.35, 0, 1);

    /// <summary>The strength of ring <paramref name="ring"/> (1 is the innermost) of <paramref name="count"/>, before <see cref="RingOpacity"/>.</summary>
    public static double RingStrength(int ring, int count, double reach)
    {
        var fade = 1 - ((1 - Farthest) * (ring - 1) / Math.Max(1, count - 1));
        // The edge of the reach is one ring wide, so it glides instead of ticking from ring to ring.
        var inside = Math.Clamp((Math.Clamp(reach, 0, 1) * count) - ring + 1, 0, 1);
        return fade * (Hushed + ((1 - Hushed) * inside));
    }

    /// <summary>Where the anchor is on the stage, or null while it isn't shown.</summary>
    private Rect? AnchorBox() =>
        Anchor is { IsEffectivelyVisible: true } anchor && anchor.Bounds.Width > 0 && anchor.TransformToVisual(this) is { } place
            ? new Rect(anchor.Bounds.Size).TransformToAABB(place)
            : null;

    public Color Tone
    {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public Visual? Anchor
    {
        get => GetValue(AnchorProperty);
        set => SetValue(AnchorProperty, value);
    }

    public double Floor
    {
        get => GetValue(FloorProperty);
        set => SetValue(FloorProperty, value);
    }

    public double InnerRing
    {
        get => GetValue(InnerRingProperty);
        set => SetValue(InnerRingProperty, value);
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

    public double ShieldTilt
    {
        get => GetValue(ShieldTiltProperty);
        set => SetValue(ShieldTiltProperty, value);
    }

    public double Light
    {
        get => GetValue(LightProperty);
        set => SetValue(LightProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var dark = ActualThemeVariant != ThemeVariant.Light;
        var shades = StageTone.For(Tone, dark, Light);
        var box = _drawnAt = AnchorBox();
        // A page's short header has light from above and nothing on the floor.
        var scale = box is { } b && Anchor is { } standing ? b.Width / standing.Bounds.Width : 1;
        var center = box is { } at ? new Point(at.Center.X, at.Bottom - (Floor * scale)) : new Point(width * 0.7, height);
        var inner = InnerRing * scale;
        var area = new Rect(0, 0, width, height);
        using var clip = context.PushClip(area);

        // The wall meets the floor in a curve, not a line, and the front of the floor is as dark as the page it runs into.
        var horizon = box is null ? 0.9 : Math.Clamp((center.Y - (76 * scale)) / height, 0.05, 0.9);
        context.FillRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(shades.Top, 0),
                new GradientStop(shades.Wall, horizon * 0.8),
                new GradientStop(shades.Floor, Math.Min(0.96, horizon + 0.08)),
                new GradientStop(shades.Front, 1),
            ],
        }, area);

        if (box is null)
        {
            // A page's short header: the same light from further away.
            Glow(new Point(width * 0.72, height * 0.3), width * 0.55, height * 0.7, shades.Pool, 0.8);
            FadeOut();
            return;
        }

        // The light behind the device, then the pool it stands in with a bright spot in the middle.
        Glow(new Point(center.X, center.Y - (inner * 0.32)), inner * 1.5, inner * 0.95, shades.Halo, 1);
        Glow(center, inner * 1.55, Math.Max(130 * scale, 90), shades.Pool, 1);
        Glow(new Point(center.X, center.Y - (14 * scale)), inner * 1.02, inner * 0.3, shades.Core, 0.9);
        FadeOut();

        // Everything is out by the front edge, where the page goes on (StageGlow).
        void FadeOut()
        {
            var fade = Math.Min(72, height / 3);
            context.FillRectangle(new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = [new GradientStop(Color.FromArgb(0, shades.Front.R, shades.Front.G, shades.Front.B), 0), new GradientStop(shades.Front, 1)],
            }, new Rect(0, height - fade, width, fade));
        }

        void Glow(Point middle, double across, double down, Color color, double strength)
        {
            Color Faded(double share) => Color.FromArgb((byte)(255 * strength * share), color.R, color.G, color.B);
            context.DrawEllipse(new RadialGradientBrush
            {
                // Close to how a real spot falls off; two stops alone leave a visible edge.
                GradientStops =
                [
                    new GradientStop(Faded(1), 0), new GradientStop(Faded(0.82), 0.25), new GradientStop(Faded(0.44), 0.5),
                    new GradientStop(Faded(0.14), 0.75), new GradientStop(Faded(0), 1),
                ],
            }, null, middle, across, down);
        }

        if (inner <= 0)
        {
            return;
        }

        var ink = dark ? Colors.White : Color.FromRgb(0x12, 0x16, 0x1B);
        var step = Math.Max(44, (Math.Max(center.X, width - center.X) - inner) / (Rings - 1.5));
        void Ring(double radius, double opacity, double thickness, double tilt = FloorTilt)
        {
            if (opacity > 0.004)
            {
                // Fainter toward the front, where the pieces' levels are written
                var front = Color.FromArgb((byte)(255 * opacity * 0.4), ink.R, ink.G, ink.B);
                var back = Color.FromArgb((byte)(255 * opacity), ink.R, ink.G, ink.B);
                var line = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                    GradientStops = [new GradientStop(back, 0.45), new GradientStop(front, 0.7)],
                };
                context.DrawEllipse(null, new Pen(line, thickness), center, radius, radius * tilt);
            }
        }

        for (var i = 1; i <= Rings; i++)
        {
            Ring(inner + (step * (i - 1)), (dark ? 0.34 : 0.26) * (0.4 + (0.6 * Light)) * RingStrength(i, Rings, Reach), 1.25);
        }

        // Cancelling closes a ring of light around the device; Adaptive closes it part of the way.
        if (Shield(Reach) * Light is > 0.01 and var shield)
        {
            var closed = Math.Min(inner, Math.Min(center.X, width - center.X) - (10 * scale)); // whole, also on a narrow stage
            var around = closed * (1.14 - (0.14 * shield));
            Ring(around, 0.10 * shield, 14 * scale, ShieldTilt);
            Ring(around, 0.16 * shield, 7 * scale, ShieldTilt);
            Ring(around, 0.85 * shield, 2, ShieldTilt);
        }

        if (Pulse is > 0 and < 1)
        {
            Ring((inner * 0.5) + (step * Rings * Pulse), 0.7 * (1 - Pulse), 2.5);
        }
    }
}
