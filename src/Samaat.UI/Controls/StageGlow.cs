using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Samaat.UI.Controls;

/// <summary>The stage's light falling on the page below it (<see cref="LitStage"/>): the device's colour, fading into the page.</summary>
public sealed class StageGlow : Control
{
    public static readonly StyledProperty<Color> ToneProperty = LitStage.ToneProperty.AddOwner<StageGlow>();

    public static readonly StyledProperty<double> LightProperty = LitStage.LightProperty.AddOwner<StageGlow>();

    static StageGlow() => AffectsRender<StageGlow>(ToneProperty, LightProperty);

    public StageGlow()
    {
        IsHitTestVisible = false;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public Color Tone
    {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public double Light
    {
        get => GetValue(LightProperty);
        set => SetValue(LightProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var dark = ActualThemeVariant != ThemeVariant.Light;
        // Starts as the stage's own front edge, so the two meet without a line.
        var color = StageTone.For(Tone, dark, Light).Front;
        Color At(double share) => Color.FromArgb((byte)(255 * share), color.R, color.G, color.B);
        context.FillRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = [new GradientStop(At(1), 0), new GradientStop(At(0.55), 0.4), new GradientStop(At(0), 1)],
        }, new Rect(Bounds.Size));
    }
}
