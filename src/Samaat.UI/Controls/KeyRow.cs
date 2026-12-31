using Avalonia;
using Avalonia.Controls;

namespace Samaat.UI.Controls;

/// <summary>
/// A row of keys across the whole width, where a longer word gets the wider key: every key has the same room around its
/// word, so "Transparency" and "Off" keep one text size on a narrow phone. When even that is too little, all of them get
/// narrower together.
/// </summary>
public sealed class KeyRow : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var (width, height) = (0d, 0d);
        foreach (var key in Children)
        {
            key.Measure(new Size(double.PositiveInfinity, availableSize.Height));
            width += key.DesiredSize.Width;
            height = Math.Max(height, key.DesiredSize.Height);
        }

        if (width > availableSize.Width)
        {
            var shrink = availableSize.Width / width;
            foreach (var key in Children)
            {
                key.Measure(new Size(key.DesiredSize.Width * shrink, availableSize.Height));
            }
        }

        return new Size(Math.Min(width, availableSize.Width), height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var shown = Children.Where(c => c.IsVisible).ToArray();
        var wanted = shown.Sum(c => c.DesiredSize.Width);
        var x = 0d;
        foreach (var key in shown)
        {
            var width = wanted <= finalSize.Width
                ? key.DesiredSize.Width + ((finalSize.Width - wanted) / shown.Length)
                : key.DesiredSize.Width * finalSize.Width / wanted;
            key.Arrange(new Rect(x, 0, width, finalSize.Height));
            x += width;
        }

        return finalSize;
    }
}
