using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>One hour of the day: the level it ended on (0 to 1), or null when the earbuds weren't connected.</summary>
public readonly record struct DayBar(double? Level, bool Charging = false, bool Low = false);

/// <summary>A time under the bar with that index.</summary>
public readonly record struct DayMark(int Bar, string Text);

/// <summary>
/// The battery over a day as phones show it: a bar an hour, as tall as the level, in the charging colour while it charged.
/// An hour without the earbuds is a dot on the ground. The bar for the hour it is now is bright, with "Now" under it.
/// </summary>
public sealed class DayBars : Control
{
    public static readonly StyledProperty<IReadOnlyList<DayBar>?> BarsProperty = AvaloniaProperty.Register<DayBars, IReadOnlyList<DayBar>?>(nameof(Bars));

    public static readonly StyledProperty<IReadOnlyList<DayMark>?> MarksProperty = AvaloniaProperty.Register<DayBars, IReadOnlyList<DayMark>?>(nameof(Marks));

    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<DayBars, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<IBrush?> ChargeBrushProperty = AvaloniaProperty.Register<DayBars, IBrush?>(nameof(ChargeBrush));

    public static readonly StyledProperty<IBrush?> LowBrushProperty = AvaloniaProperty.Register<DayBars, IBrush?>(nameof(LowBrush));

    /// <summary>The dots of the hours without the earbuds.</summary>
    public static readonly StyledProperty<IBrush?> AwayBrushProperty = AvaloniaProperty.Register<DayBars, IBrush?>(nameof(AwayBrush));

    public static readonly StyledProperty<IBrush?> GridBrushProperty = AvaloniaProperty.Register<DayBars, IBrush?>(nameof(GridBrush));

    public static readonly StyledProperty<IBrush?> LabelBrushProperty = AvaloniaProperty.Register<DayBars, IBrush?>(nameof(LabelBrush));

    /// <summary>How strong the bars before the newest one are.</summary>
    public const double Earlier = 0.5;

    private const double LabelRoom = 38;
    private const double LabelDrop = 20;

    static DayBars() => AffectsRender<DayBars>(BarsProperty, MarksProperty, FillProperty, ChargeBrushProperty, LowBrushProperty, AwayBrushProperty, GridBrushProperty, LabelBrushProperty);

    public IReadOnlyList<DayBar>? Bars
    {
        get => GetValue(BarsProperty);
        set => SetValue(BarsProperty, value);
    }

    public IReadOnlyList<DayMark>? Marks
    {
        get => GetValue(MarksProperty);
        set => SetValue(MarksProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public IBrush? ChargeBrush
    {
        get => GetValue(ChargeBrushProperty);
        set => SetValue(ChargeBrushProperty, value);
    }

    public IBrush? LowBrush
    {
        get => GetValue(LowBrushProperty);
        set => SetValue(LowBrushProperty, value);
    }

    public IBrush? AwayBrush
    {
        get => GetValue(AwayBrushProperty);
        set => SetValue(AwayBrushProperty, value);
    }

    public IBrush? GridBrush
    {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public IBrush? LabelBrush
    {
        get => GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var area = new Rect(0, 6, Bounds.Width - LabelRoom, Bounds.Height - 6 - LabelDrop);
        if (Bars is not { Count: > 0 } bars || area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        foreach (var level in new[] { 100, 50 })
        {
            var y = Math.Round(area.Bottom - (area.Height * level / 100)) + 0.5;
            context.DrawLine(new Pen(GridBrush, 1), new Point(0, y), new Point(area.Right, y));
            var label = Label($"{level}%", LabelBrush);
            context.DrawText(label, new Point(Bounds.Width - label.Width, y - (label.Height / 2)));
        }

        var step = area.Width / bars.Count;
        var width = Math.Clamp(step * 0.42, 3, 10);
        for (var i = 0; i < bars.Count; i++)
        {
            var (x, bar) = ((step * i) + ((step - width) / 2), bars[i]);
            if (bar.Level is not { } level)
            {
                context.DrawEllipse(AwayBrush, null, new Point(x + (width / 2), area.Bottom - 1.5), 1.5, 1.5);
                continue;
            }

            var height = Math.Max(width, area.Height * Math.Clamp(level, 0, 1));
            using (context.PushOpacity(i == bars.Count - 1 || bar.Charging ? 1 : Earlier))
            {
                context.DrawRectangle(
                    bar.Charging ? ChargeBrush : bar.Low ? LowBrush : Fill, null,
                    new RoundedRect(new Rect(x, area.Bottom - height, width, height), width / 2));
            }
        }

        var now = Label("Now", Fill, FontWeight.SemiBold);
        var nowAt = Math.Min((step * (bars.Count - 0.5)) - (now.Width / 2), Bounds.Width - now.Width);
        context.DrawText(now, new Point(nowAt, Bounds.Height - now.Height));
        foreach (var mark in Marks ?? [])
        {
            var label = Label(mark.Text, LabelBrush);
            var x = Math.Max(0, (step * (mark.Bar + 0.5)) - (label.Width / 2));
            if (x + label.Width + 8 <= nowAt)
            {
                context.DrawText(label, new Point(x, Bounds.Height - label.Height));
            }
        }
    }

    private FormattedText Label(string text, IBrush? brush, FontWeight weight = FontWeight.Normal) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this), FontStyle.Normal, weight), 11, brush);
}
