using System.Globalization;
using Avalonia;
using Avalonia.Controls;

namespace Samaat.UI.Controls;

/// <summary>
/// The big number on the stage. It counts up when a device comes on and glides when its level changes, in step with the
/// rings (<see cref="BatteryRing.Filled"/>). Without the transition from Motion.axaml it just shows the number.
/// </summary>
public sealed class LevelFigure : TextBlock
{
    /// <summary>What to show: a whole number to count to, or anything else ("–") as it is.</summary>
    public static readonly StyledProperty<string?> FigureProperty = AvaloniaProperty.Register<LevelFigure, string?>(nameof(Figure));

    public static readonly StyledProperty<double> CountProperty = AvaloniaProperty.Register<LevelFigure, double>(nameof(Count));

    private bool _switching;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    public string? Figure
    {
        get => GetValue(FigureProperty);
        set => SetValue(FigureProperty, value);
    }

    public double Count
    {
        get => GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }

    protected override void OnDataContextBeginUpdate()
    {
        base.OnDataContextBeginUpdate();
        _switching = true;
        SetValue(TransitionsProperty, null);
        Count = 0;
    }

    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        ClearValue(TransitionsProperty);
        _switching = false;
        Follow();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FigureProperty && !_switching)
        {
            Follow();
        }
        else if (change.Property == CountProperty && Level is not null && !_switching)
        {
            Write();
        }
    }

    private int? Level => int.TryParse(Figure, NumberStyles.None, CultureInfo.InvariantCulture, out var level) ? level : null;

    private void Follow()
    {
        if (Level is { } level)
        {
            Count = level;
        }

        Write();
    }

    private void Write() => Text = Level is null ? Figure : Math.Round(Count).ToString(CultureInfo.InvariantCulture);
}
