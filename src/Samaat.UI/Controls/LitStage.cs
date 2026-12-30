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

    /// <summary>1 with the lights up, 0 with them turned down: the device isn't connected here.</summary>
    public static readonly StyledProperty<double> LightProperty = AvaloniaProperty.Register<LitStage, double>(nameof(Light), 1);

    private const int Rings = 7;

    static LitStage() => AffectsRender<LitStage>(ToneProperty, AnchorProperty, FloorProperty, InnerRingProperty, ReachProperty, PulseProperty, LightProperty);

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
        var horizon = box is null ? 0.95 : Math.Clamp((center.Y - (70 * scale)) / height, 0.05, 0.95);
        context.FillRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(shades.Top, 0),
                new GradientStop(shades.Wall, horizon),
                new GradientStop(shades.Floor, Math.Min(1, horizon + 0.05)),
                new GradientStop(shades.Front, 1),
            ],
        }, new Rect(0, 0, width, height));

        using var clip = context.PushClip(new Rect(0, 0, width, height));
        var pool = box is null ? new Size(width * 0.6, height) : new Size(inner * 1.6, Math.Max(130 * scale, 90));
        context.DrawEllipse(new RadialGradientBrush
        {
            GradientStops = [new GradientStop(shades.Pool, 0), new GradientStop(shades.Pool, 0.25), new GradientStop(Color.FromArgb(0, shades.Pool.R, shades.Pool.G, shades.Pool.B), 1)],
        }, null, center, pool.Width, pool.Height);

        if (box is null || inner <= 0)
        {
            return;
        }

        var ink = dark ? Colors.White : Color.FromRgb(0x12, 0x16, 0x1B);
        var step = Math.Max(44, (Math.Max(center.X, width - center.X) - inner) / (Rings - 1.5));
        void Ring(double radius, double opacity, double thickness)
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
                context.DrawEllipse(null, new Pen(line, thickness), center, radius, radius * FloorTilt);
            }
        }

        for (var i = 1; i <= Rings; i++)
        {
            Ring(inner + (step * (i - 1)), (dark ? 0.26 : 0.2) * (0.4 + (0.6 * Light)) * SoundWaves.RingStrength(i, Rings, Reach), 1.25);
        }

        if (Pulse is > 0 and < 1)
        {
            Ring((inner * 0.5) + (step * Rings * Pulse), 0.7 * (1 - Pulse), 2.5);
        }
    }
}
