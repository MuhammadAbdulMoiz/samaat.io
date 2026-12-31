using System.Globalization;
using Avalonia;
using Avalonia.Controls;

namespace Samaat.UI.Controls;

/// <summary>
/// The big number on the stage. It counts up when a device comes on, in step with the rings
/// (<see cref="BatteryRing.Filled"/>), and rolls the digits that changed when that device's level changes. Without the
/// transition from Motion.axaml it just shows the number.
/// </summary>
public sealed class LevelFigure : RollingDigits
{
    /// <summary>What to show: a whole number to count to, or anything else ("–") as it is.</summary>
    public static readonly StyledProperty<string?> FigureProperty = AvaloniaProperty.Register<LevelFigure, string?>(nameof(Figure));

    public static readonly StyledProperty<double> CountProperty = AvaloniaProperty.Register<LevelFigure, double>(nameof(Count));

    private bool _switching;

    private bool _following;

    // Counting writes a number a frame; only a level that changes by itself rolls.
    protected override bool CanRoll => base.CanRoll && _following;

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
            FollowTheLevel(change.GetOldValue<string?>());
        }
        else if (change.Property == CountProperty && Level is not null && !_switching && !_following)
        {
            Write();
        }
    }

    // Still counting up, or no number before this one: count to the new level. Otherwise be there, and let the digits roll.
    private void FollowTheLevel(string? before)
    {
        if (Text != before || Level is not { } level)
        {
            Follow();
            return;
        }

        _following = true;
        SetValue(TransitionsProperty, null);
        Count = level;
        ClearValue(TransitionsProperty);
        Write();
        _following = false;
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
