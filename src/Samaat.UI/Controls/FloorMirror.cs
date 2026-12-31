using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// What the stage's polished floor shows of the piece standing on it: a faint mirror image that fades out, and the dark
/// spot right where it touches. It fills the piece's place and draws around <see cref="Of"/>, a neighbour in the same panel.
/// </summary>
public sealed class FloorMirror : Control
{
    public static readonly StyledProperty<Visual?> OfProperty = AvaloniaProperty.Register<FloorMirror, Visual?>(nameof(Of));

    /// <summary>How strong the mirror image is where it starts.</summary>
    public static readonly StyledProperty<double> ShineProperty = AvaloniaProperty.Register<FloorMirror, double>(nameof(Shine), 0.42);

    /// <summary>How much of the piece's height the mirror image runs before it's gone.</summary>
    private const double Run = 0.34;

    private static readonly RadialGradientBrush Contact = new()
    {
        GradientStops =
        [
            new GradientStop(Color.FromArgb(0xC8, 0, 0, 0), 0),
            new GradientStop(Color.FromArgb(0x70, 0, 0, 0), 0.5),
            new GradientStop(Color.FromArgb(0, 0, 0, 0), 1),
        ],
    };

    private Rect _drawn;

    static FloorMirror() => AffectsRender<FloorMirror>(OfProperty, ShineProperty);

    public FloorMirror()
    {
        IsHitTestVisible = false;
        LayoutUpdated += (_, _) =>
        {
            if ((Of?.Bounds ?? default) != _drawn)
            {
                InvalidateVisual();
            }
        };
    }

    public Visual? Of
    {
        get => GetValue(OfProperty);
        set => SetValue(OfProperty, value);
    }

    public double Shine
    {
        get => GetValue(ShineProperty);
        set => SetValue(ShineProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        _drawn = Of?.Bounds ?? default;
        if (Of is not { IsVisible: true } piece || piece.Bounds is not { Width: > 1, Height: > 1 } box)
        {
            return;
        }

        var place = box.Translate(new Vector(-Bounds.X, -Bounds.Y));
        var ground = (piece as StandingImage)?.Ground ?? (0.36, 0.64);
        var middle = place.X + (place.Width * (ground.Item1 + ground.Item2) / 2);
        var reach = Math.Max(place.Width * (ground.Item2 - ground.Item1) * 0.72, 12);

        // The picture ends a little below where the piece looks to touch, so the mirror starts a little higher.
        var floor = place.Bottom - (place.Height * 0.02);
        var mirror = new Rect(place.X, floor, place.Width, place.Height * Run);
        using (context.PushOpacity(Shine))
        using (context.PushOpacityMask(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = [new GradientStop(Colors.White, 0), new GradientStop(Color.FromArgb(0x50, 255, 255, 255), 0.45), new GradientStop(Colors.Transparent, 1)],
        }, mirror))
        using (context.PushTransform(Matrix.CreateScale(1, -1) * Matrix.CreateTranslation(0, 2 * floor)))
        {
            context.FillRectangle(new VisualBrush(piece) { Stretch = Stretch.Fill }, place);
        }

        context.DrawEllipse(Contact, null, new Point(middle, floor - 1), reach, Math.Max(reach * LitStage.FloorTilt, 4));
    }
}
