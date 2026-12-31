using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Samaat.UI.Controls;

/// <summary>
/// The light behind a row of keys. It sits under the chosen one (class "selected") and slides to the next, so a choice
/// reads as one thing moving, not as one key going out and another coming on.
/// </summary>
public sealed class SlidingKeys : Decorator
{
    public static readonly StyledProperty<IBrush?> LightProperty = AvaloniaProperty.Register<SlidingKeys, IBrush?>(nameof(Light));

    public static readonly StyledProperty<double> RoundProperty = AvaloniaProperty.Register<SlidingKeys, double>(nameof(Round), 10);

    /// <summary>What is chosen; it only tells this control when to look for the chosen key again.</summary>
    public static readonly StyledProperty<object?> ChosenProperty = AvaloniaProperty.Register<SlidingKeys, object?>(nameof(Chosen));

    public static readonly StyledProperty<double> FromProperty = AvaloniaProperty.Register<SlidingKeys, double>(nameof(From));

    public static readonly StyledProperty<double> ToProperty = AvaloniaProperty.Register<SlidingKeys, double>(nameof(To));

    /// <summary>1 is a solid light. At 0 only its outline is there: chosen, but not known to be on.</summary>
    public static readonly StyledProperty<double> LitProperty = AvaloniaProperty.Register<SlidingKeys, double>(nameof(Lit), 1);

    private Rect _key;
    private Size _size;

    static SlidingKeys() => AffectsRender<SlidingKeys>(LightProperty, RoundProperty, FromProperty, ToProperty, LitProperty);

    public SlidingKeys() => LayoutUpdated += (_, _) => Look();

    public IBrush? Light
    {
        get => GetValue(LightProperty);
        set => SetValue(LightProperty, value);
    }

    public double Round
    {
        get => GetValue(RoundProperty);
        set => SetValue(RoundProperty, value);
    }

    public object? Chosen
    {
        get => GetValue(ChosenProperty);
        set => SetValue(ChosenProperty, value);
    }

    /// <summary>The light's left and right edge.</summary>
    public double From
    {
        get => GetValue(FromProperty);
        set => SetValue(FromProperty, value);
    }

    public double To
    {
        get => GetValue(ToProperty);
        set => SetValue(ToProperty, value);
    }

    public double Lit
    {
        get => GetValue(LitProperty);
        set => SetValue(LitProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChosenProperty)
        {
            Dispatcher.UIThread.Post(Look, DispatcherPriority.Loaded); // after the keys know which of them it is
        }
        else if (change.Property == DataContextProperty)
        {
            _key = default; // another device's keys: be there, don't travel there
        }
    }

    private void Look()
    {
        var chosen = this.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("selected") && b.IsEffectivelyVisible);
        var key = chosen?.TransformToVisual(this) is { } place ? new Rect(chosen.Bounds.Size).TransformToAABB(place) : default;
        if (key == _key && Bounds.Size == _size)
        {
            return;
        }

        var jump = _key.Width <= 0 || key.Width <= 0 || key.Y != _key.Y || Bounds.Size != _size;
        (_key, _size) = (key, Bounds.Size);
        if (jump)
        {
            SetValue(TransitionsProperty, null);
        }

        (From, To) = (key.X, key.Right);
        if (jump)
        {
            ClearValue(TransitionsProperty);
        }

        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_key.Width > 0 && Light is not null && To > From)
        {
            var place = new Rect(From, _key.Y, To - From, _key.Height);
            var lit = Math.Clamp(Lit, 0, 1);
            if (lit < 1)
            {
                context.DrawRectangle(null, new Pen(Light, 1.5), new RoundedRect(place.Deflate(0.75), Round - 0.75));
            }

            using (context.PushOpacity(lit))
            {
                context.DrawRectangle(Light, null, new RoundedRect(place, Round));
            }
        }
    }
}
