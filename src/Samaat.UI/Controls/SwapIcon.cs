using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// An icon with two states, such as Copy and Copied. The old one shrinks away softly while the new one comes up in its
/// place, so the eye sees one thing change and not two icons being exchanged.
/// </summary>
public sealed class SwapIcon : Panel
{
    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<SwapIcon, Geometry?>(nameof(Icon));

    /// <summary>What it shows while <see cref="IsOther"/> is true.</summary>
    public static readonly StyledProperty<Geometry?> OtherProperty = AvaloniaProperty.Register<SwapIcon, Geometry?>(nameof(Other));

    public static readonly StyledProperty<bool> IsOtherProperty = AvaloniaProperty.Register<SwapIcon, bool>(nameof(IsOther));

    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(260);

    private readonly PathIcon _icon = new() { Width = double.NaN, Height = double.NaN };
    private readonly PathIcon _other = new() { Width = double.NaN, Height = double.NaN, Opacity = 0 };
    private Glide? _swap;

    public SwapIcon() => Children.AddRange([_icon, _other]);

    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Geometry? Other
    {
        get => GetValue(OtherProperty);
        set => SetValue(OtherProperty, value);
    }

    public bool IsOther
    {
        get => GetValue(IsOtherProperty);
        set => SetValue(IsOtherProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconProperty)
        {
            _icon.Data = Icon!;
        }
        else if (change.Property == OtherProperty)
        {
            _other.Data = Other!;
        }
        else if (change.Property == IsOtherProperty)
        {
            _swap?.Stop();
            var (comes, goes) = IsOther ? (_other, _icon) : (_icon, _other);
            _swap = Glide.Run(this, Duration, progress =>
            {
                Show(goes, 1 - progress);
                Show(comes, progress);
            });
        }
    }

    private static void Show(PathIcon icon, double amount)
    {
        icon.Opacity = amount;
        icon.RenderTransform = amount is 0 or 1 ? null : new ScaleTransform(0.6 + (0.4 * amount), 0.6 + (0.4 * amount));
        icon.Effect = amount is 0 or 1 ? null : new BlurEffect { Radius = 4 * (1 - amount) };
    }
}
