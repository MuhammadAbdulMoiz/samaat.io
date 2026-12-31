using Avalonia;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// The movements the shared animations use (Styles/Motion.axaml). They exist because a keyframe on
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

    /// <summary>Its size as a share of the real one; 1 is as large as it is.</summary>
    public static readonly AttachedProperty<double> SizeProperty =
        AvaloniaProperty.RegisterAttached<Visual, double>("Size", typeof(Motion), 1);

    /// <summary>
    /// 1 while animations are on, 0 with "Reduce motion": set once on each app's root (Motion.axaml) and inherited, so a
    /// control that moves something itself asks <see cref="IsOn"/> and needs no style of its own.
    /// </summary>
    public static readonly AttachedProperty<double> PaceProperty =
        AvaloniaProperty.RegisterAttached<Visual, double>("Pace", typeof(Motion), inherits: true);

    static Motion()
    {
        RiseProperty.Changed.AddClassHandler<Visual>((v, _) => Apply(v));
        SlideProperty.Changed.AddClassHandler<Visual>((v, _) => Apply(v));
        TurnProperty.Changed.AddClassHandler<Visual>((v, _) => Apply(v));
        SizeProperty.Changed.AddClassHandler<Visual>((v, _) => Apply(v));
    }

    public static double GetRise(Visual visual) => visual.GetValue(RiseProperty);

    public static void SetRise(Visual visual, double value) => visual.SetValue(RiseProperty, value);

    public static double GetSlide(Visual visual) => visual.GetValue(SlideProperty);

    public static void SetSlide(Visual visual, double value) => visual.SetValue(SlideProperty, value);

    public static double GetTurn(Visual visual) => visual.GetValue(TurnProperty);

    public static void SetTurn(Visual visual, double value) => visual.SetValue(TurnProperty, value);

    public static double GetSize(Visual visual) => visual.GetValue(SizeProperty);

    public static void SetSize(Visual visual, double value) => visual.SetValue(SizeProperty, value);

    public static double GetPace(Visual visual) => visual.GetValue(PaceProperty);

    public static void SetPace(Visual visual, double value) => visual.SetValue(PaceProperty, value);

    public static bool IsOn(Visual visual) => GetPace(visual) > 0;

    private static void Apply(Visual visual)
    {
        var (x, y, turn, size) = (GetSlide(visual), GetRise(visual), GetTurn(visual), GetSize(visual));
        if (x == 0 && y == 0 && turn == 0 && size == 1)
        {
            visual.ClearValue(Visual.RenderTransformProperty);
            return;
        }

        visual.RenderTransform = new MatrixTransform(Matrix.CreateScale(size, size) * Matrix.CreateRotation(Matrix.ToRadians(turn)) * Matrix.CreateTranslation(x, y));
    }
}
