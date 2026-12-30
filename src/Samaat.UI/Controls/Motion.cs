using Avalonia;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// The two movements the shared animations use (Styles/Motion.axaml). They exist because a keyframe on
/// <c>TranslateTransform.Y</c> makes Avalonia put a transform on every control the selector could ever match, moving or
/// not, and that overrides the transforms other styles set: press feedback, the switch knob, a section's arrow. These
/// touch a control only while it is moving, and leave nothing behind.
/// </summary>
public static class Motion
{
    /// <summary>Pixels below its place; 0 is in place.</summary>
    public static readonly AttachedProperty<double> RiseProperty =
        AvaloniaProperty.RegisterAttached<Visual, double>("Rise", typeof(Motion));

    /// <summary>Pixels to the right of its place (left when negative); 0 is in place.</summary>
    public static readonly AttachedProperty<double> SlideProperty =
        AvaloniaProperty.RegisterAttached<Visual, double>("Slide", typeof(Motion));

    /// <summary>Degrees turned; 0 is upright.</summary>
    public static readonly AttachedProperty<double> TurnProperty =
        AvaloniaProperty.RegisterAttached<Visual, double>("Turn", typeof(Motion));

    static Motion()
    {
        RiseProperty.Changed.AddClassHandler<Visual>((v, _) => Apply(v));
        SlideProperty.Changed.AddClassHandler<Visual>((v, _) => Apply(v));
        TurnProperty.Changed.AddClassHandler<Visual>((v, _) => Apply(v));
    }

    public static double GetRise(Visual visual) => visual.GetValue(RiseProperty);

    public static void SetRise(Visual visual, double value) => visual.SetValue(RiseProperty, value);

    public static double GetSlide(Visual visual) => visual.GetValue(SlideProperty);

    public static void SetSlide(Visual visual, double value) => visual.SetValue(SlideProperty, value);

    public static double GetTurn(Visual visual) => visual.GetValue(TurnProperty);

    public static void SetTurn(Visual visual, double value) => visual.SetValue(TurnProperty, value);

    private static void Apply(Visual visual)
    {
        var (x, y, turn) = (GetSlide(visual), GetRise(visual), GetTurn(visual));
        if (x == 0 && y == 0 && turn == 0)
        {
            visual.ClearValue(Visual.RenderTransformProperty);
            return;
        }

        visual.RenderTransform = new MatrixTransform(Matrix.CreateRotation(Matrix.ToRadians(turn)) * Matrix.CreateTranslation(x, y));
    }
}
