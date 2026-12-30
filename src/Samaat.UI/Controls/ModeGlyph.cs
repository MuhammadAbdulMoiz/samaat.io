using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Samaat.UI.Controls;

public enum ModeGlyphKind
{
    Off,
    Cancelling,
    Adaptive,
    Transparency,
}

/// <summary>
/// The noise modes as one set of pictures: you are the dot in the middle, and the sound around you is the same rings that
/// lie on the stage's floor. Cancelling closes a ring around you, Transparency lets the sound come in from both sides,
/// Adaptive is half of each, and Off is off. <see cref="Shown"/> draws the picture on when a mode is chosen.
/// </summary>
public sealed class ModeGlyph : Control
{
    public static readonly StyledProperty<ModeGlyphKind> KindProperty = AvaloniaProperty.Register<ModeGlyph, ModeGlyphKind>(nameof(Kind));

    public static readonly StyledProperty<IBrush?> ForegroundProperty = TemplatedControl.ForegroundProperty.AddOwner<ModeGlyph>();

    /// <summary>0 to 1: how far the picture has been drawn on.</summary>
    public static readonly StyledProperty<double> ShownProperty = AvaloniaProperty.Register<ModeGlyph, double>(nameof(Shown), 1);

    /// <summary>The pictures are laid out on this many units a side.</summary>
    private const double Grid = 28;

    static ModeGlyph() => AffectsRender<ModeGlyph>(KindProperty, ForegroundProperty, ShownProperty);

    public ModeGlyphKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public double Shown
    {
        get => GetValue(ShownProperty);
        set => SetValue(ShownProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Foreground is not { } brush || Math.Min(Bounds.Width, Bounds.Height) is not (> 0 and var side))
        {
            return;
        }

        var scale = side / Grid;
        using var place = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(Bounds.Width / 2, Bounds.Height / 2));
        var thin = new Pen(brush, 1.75, lineCap: PenLineCap.Round);
        var bold = new Pen(brush, 3, lineCap: PenLineCap.Round);

        // Centred on 0,0; angles in degrees, clockwise from the right.
        void Arc(Pen pen, double radius, double from, double sweep)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(At(radius, from), false);
                ctx.ArcTo(At(radius, from + sweep), new Size(radius, radius), 0, Math.Abs(sweep) > 180, sweep > 0 ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
                ctx.EndFigure(false);
            }

            context.DrawGeometry(null, pen, geometry);
        }

        void Sides(Pen pen, double radius, double half, bool left = true)
        {
            Arc(pen, radius, -half, half * 2);
            if (left)
            {
                Arc(pen, radius, 180 - half, half * 2);
            }
        }

        var shown = Math.Clamp(Shown, 0, 1);
        switch (Kind)
        {
            case ModeGlyphKind.Cancelling:
                // The ring closes in around you; what is left of the sound stays outside.
                context.DrawEllipse(brush, null, default, 3, 3);
                context.DrawEllipse(null, bold, default, 7.75 + (4 * (1 - shown)), 7.75 + (4 * (1 - shown)));
                using (context.PushOpacity(0.5))
                {
                    Sides(thin, 12.75, 24);
                }

                break;
            case ModeGlyphKind.Transparency:
                // The sound comes in from both sides.
                context.DrawEllipse(brush, null, default, 3, 3);
                Sides(thin, 7.25, 48);
                using (context.PushOpacity(shown))
                {
                    Sides(thin, 12 + (2 * (1 - shown)), 44);
                }

                break;
            case ModeGlyphKind.Adaptive:
                // Held back on one side, let in on the other.
                context.DrawEllipse(brush, null, default, 3, 3);
                Arc(bold, 7.75, 90, Math.Max(1, 180 * shown));
                Sides(thin, 7.25, 48, left: false);
                Sides(thin, 12, 44, left: false);
                break;
            default:
                context.DrawEllipse(null, thin, default, 9.5, 9.5);
                var end = 6.7 * ((2 * shown) - 1);
                context.DrawLine(thin, new Point(-6.7, -6.7), new Point(end, end));
                break;
        }

        static Point At(double radius, double degrees) =>
            new(radius * Math.Cos(degrees * Math.PI / 180), radius * Math.Sin(degrees * Math.PI / 180));
    }
}
