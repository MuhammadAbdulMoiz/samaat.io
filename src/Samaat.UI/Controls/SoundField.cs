using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// The noise mode as sound: the room on the left, the earbud as a line, and what is left of the room on the right, at
/// your ear. A picture of the mode, not a measurement. It stands still, and only moves from one mode to the next.
/// </summary>
public sealed class SoundField : Control
{
    /// <summary>How much of the room gets past the earbud, 0 to 1 (NoiseControlPresentation.OutsideSound).</summary>
    public static readonly StyledProperty<double> ReachProperty = AvaloniaProperty.Register<SoundField, double>(nameof(Reach), 1);

    /// <summary>0 to 1: how much what gets in comes and goes, for a mode that follows the noise.</summary>
    public static readonly StyledProperty<double> SwellProperty = AvaloniaProperty.Register<SoundField, double>(nameof(Swell));

    public static readonly StyledProperty<IBrush?> RoomProperty = AvaloniaProperty.Register<SoundField, IBrush?>(nameof(Room));

    public static readonly StyledProperty<IBrush?> HeardProperty = AvaloniaProperty.Register<SoundField, IBrush?>(nameof(Heard));

    private const double Pitch = 6;
    private const double Bar = 2.5;
    private const double Wall = 3;

    /// <summary>The room, and the ear's side of the line, start this far from it.</summary>
    private const double Gap = 8;

    static SoundField() => AffectsRender<SoundField>(ReachProperty, SwellProperty, RoomProperty, HeardProperty);

    public double Reach
    {
        get => GetValue(ReachProperty);
        set => SetValue(ReachProperty, value);
    }

    public double Swell
    {
        get => GetValue(SwellProperty);
        set => SetValue(SwellProperty, value);
    }

    public IBrush? Room
    {
        get => GetValue(RoomProperty);
        set => SetValue(RoomProperty, value);
    }

    public IBrush? Heard
    {
        get => GetValue(HeardProperty);
        set => SetValue(HeardProperty, value);
    }

    /// <summary>How loud a bar at your ear is, 0 to 1 of the same bar in the room. <paramref name="along"/> is 0 at the earbud and 1 at the far end.</summary>
    public static double Heights(double reach, double swell, double along)
    {
        // Steeper than the number itself, or Cancelling would look like a quarter of the noise is left.
        var level = Math.Pow(Math.Clamp(reach, 0, 1), 1.8);
        var follows = 0.08 + (0.62 * Math.Pow(Math.Sin(Math.PI * 1.5 * along), 2));
        return level + ((follows - level) * Math.Clamp(swell, 0, 1));
    }

    /// <summary>The line stands on a whole pixel, a little past the middle: the room is the bigger side.</summary>
    private static double WallAt(double width) => Math.Round(width * 0.54);

    // The same noise every time: three waves that never line up.
    private static double Noise(double x) =>
        0.22 + (0.78 * Math.Abs((0.55 * Math.Sin(x * 0.135)) + (0.3 * Math.Sin((x * 0.241) + 1.3)) + (0.15 * Math.Sin((x * 0.462) + 0.4))));

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        if (width < 40 || height <= 0 || Room is not { } room || Heard is not { } heard)
        {
            return;
        }

        var wall = WallAt(width);
        for (var x = wall - Gap; x >= Bar / 2; x -= Pitch)
        {
            // The room has no edge, so it fades in from the side
            using (context.PushOpacity(Math.Clamp(x / 96, 0.1, 1)))
            {
                Draw(room, x, Noise(x));
            }
        }

        for (var x = wall + Gap; x <= width - (Bar / 2); x += Pitch)
        {
            Draw(heard, x, Noise(x) * Heights(Reach, Swell, (x - wall) / (width - wall)));
        }

        context.DrawRectangle(heard, null, new RoundedRect(new Rect(wall - (Wall / 2), 0, Wall, height), Wall / 2));

        void Draw(IBrush brush, double x, double loud)
        {
            var tall = Math.Max(Bar, loud * height * 0.92);
            context.DrawRectangle(brush, null, new RoundedRect(new Rect(x - (Bar / 2), (height - tall) / 2, Bar, tall), Bar / 2));
        }
    }
}
