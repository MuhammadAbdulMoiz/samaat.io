using Avalonia;
using Avalonia.Controls;

namespace Samaat.UI.Controls;

/// <summary>
/// Two things on one line, the second at the far end; when they don't fit next to each other, as with large text on a
/// phone, the second goes under the first instead of squeezing it.
/// </summary>
public sealed class SideBySide : Panel
{
    public static readonly StyledProperty<double> GapProperty = AvaloniaProperty.Register<SideBySide, double>(nameof(Gap), 12);

    static SideBySide() => AffectsMeasure<SideBySide>(GapProperty);

    /// <summary>The least room between the two, beside or under each other.</summary>
    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    private double Wide => Shown.Sum(c => c.DesiredSize.Width) + (Gap * Math.Max(0, Shown.Count() - 1));

    private IEnumerable<Control> Shown => Children.Where(c => c.IsVisible);

    private bool _stacked;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(Size.Infinity);
        }

        _stacked = Wide > availableSize.Width;
        if (!_stacked)
        {
            return new Size(Wide, Shown.Select(c => c.DesiredSize.Height).DefaultIfEmpty().Max());
        }

        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        // Under each other they belong together, so they sit closer than two things side by side.
        return new Size(
            Shown.Max(c => c.DesiredSize.Width),
            Shown.Sum(c => c.DesiredSize.Height) + (Gap / 2 * (Shown.Count() - 1)));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var y = 0d;
        var shown = Shown.ToArray();
        for (var i = 0; i < shown.Length; i++)
        {
            var size = shown[i].DesiredSize;
            if (_stacked)
            {
                shown[i].Arrange(new Rect(0, y, Math.Min(size.Width, finalSize.Width), size.Height));
                y += size.Height + (Gap / 2);
            }
            else
            {
                var x = i == 0 ? 0 : finalSize.Width - size.Width;
                shown[i].Arrange(new Rect(x, 0, size.Width, finalSize.Height));
            }
        }

        return finalSize;
    }
}
