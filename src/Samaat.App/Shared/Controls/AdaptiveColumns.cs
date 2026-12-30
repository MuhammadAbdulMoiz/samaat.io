using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Samaat.App.Shared.Controls;

/// <summary>
/// Lays children out in equal-width columns: as many as fit at <see cref="MinColumnWidth"/>, up to
/// <see cref="MaxColumns"/>. Four stat tiles become two rows of two in a narrow window. Hidden children take no place,
/// and a row that would hold one tile alone is evened out: four tiles go 4, 2 or 1 across, never 3 and 1.
/// </summary>
public sealed class AdaptiveColumns : Panel
{
    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<AdaptiveColumns, double>(nameof(MinColumnWidth), 200);

    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<AdaptiveColumns, int>(nameof(MaxColumns), 4);

    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<AdaptiveColumns, double>(nameof(Spacing), 16);

    static AdaptiveColumns()
    {
        AffectsMeasure<AdaptiveColumns>(MinColumnWidthProperty, MaxColumnsProperty, SpacingProperty);
    }

    public double MinColumnWidth
    {
        get => GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    public int MaxColumns
    {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <summary>Shares out height left over at the bottom among the rows.</summary>
    public static readonly StyledProperty<bool> FillHeightProperty = AvaloniaProperty.Register<AdaptiveColumns, bool>(nameof(FillHeight));

    public bool FillHeight
    {
        get => GetValue(FillHeightProperty);
        set => SetValue(FillHeightProperty, value);
    }

    /// <summary>The column count used by the last layout pass.</summary>
    public int Columns { get; private set; } = 1;

    private List<Control> Shown => [.. Children.Where(c => c.IsVisible)];

    private int ColumnsFor(double width, int count)
    {
        var limit = Math.Max(1, Math.Min(MaxColumns, count));
        if (double.IsInfinity(width))
        {
            return limit;
        }

        var fit = (int)Math.Floor((width + Spacing) / (MinColumnWidth + Spacing));
        var columns = Math.Clamp(fit, 1, limit);
        return columns > 2 && count % columns == 1 ? columns - 1 : columns;
    }

    // Down to a whole screen pixel: rounded up instead, the last column's edge would fall outside the panel and be cut.
    private double ColumnWidth(double width, int columns)
    {
        if (double.IsInfinity(width))
        {
            return MinColumnWidth;
        }

        var scale = LayoutHelper.GetLayoutScale(this);
        return Math.Floor((width - Spacing * (columns - 1)) / columns * scale) / scale;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var shown = Shown;
        Columns = ColumnsFor(availableSize.Width, shown.Count);
        var columnWidth = ColumnWidth(availableSize.Width, Columns);
        var height = 0.0;
        for (var row = 0; row * Columns < shown.Count; row++)
        {
            var rowHeight = 0.0;
            for (var i = row * Columns; i < Math.Min(shown.Count, (row + 1) * Columns); i++)
            {
                shown[i].Measure(new Size(columnWidth, double.PositiveInfinity));
                rowHeight = Math.Max(rowHeight, shown[i].DesiredSize.Height);
            }

            height += rowHeight + (row > 0 ? Spacing : 0);
        }

        return new Size(double.IsInfinity(availableSize.Width) ? Columns * columnWidth + Spacing * (Columns - 1) : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var shown = Shown;
        Columns = ColumnsFor(finalSize.Width, shown.Count);
        var columnWidth = ColumnWidth(finalSize.Width, Columns);
        var scale = LayoutHelper.GetLayoutScale(this);
        var y = 0.0;
        var rows = (shown.Count + Columns - 1) / Columns;
        var extra = FillHeight && rows > 0 ? Math.Max(0, finalSize.Height - DesiredSize.Height) / rows : 0;
        for (var row = 0; row * Columns < shown.Count; row++)
        {
            var items = shown.Skip(row * Columns).Take(Columns).ToList();
            var rowHeight = items.Max(c => c.DesiredSize.Height) + extra;
            for (var col = 0; col < items.Count; col++)
            {
                items[col].Arrange(new Rect(Math.Floor(col * (columnWidth + Spacing) * scale) / scale, y, columnWidth, rowHeight));
            }

            y += rowHeight + Spacing;
        }

        return finalSize;
    }
}
