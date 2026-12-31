using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>Which piece <see cref="BudArt"/> draws.</summary>
public enum BudPiece
{
    LeftBud,
    RightBud,
    Case,
}

/// <summary>
/// Samaat's own drawing of an earbud or its case, for earbuds whose photo it doesn't have: a silicone tip, a body with a
/// lit edge, and a stem with its microphone slot. One drawing for every size and both apps; the colours are theme tokens
/// (Styles/Artwork.axaml), so it follows light and dark.
/// </summary>
public sealed class BudArt : Control
{
    public static readonly StyledProperty<BudPiece> PieceProperty = AvaloniaProperty.Register<BudArt, BudPiece>(nameof(Piece));

    /// <summary>The shell.</summary>
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<BudArt, IBrush?>(nameof(Fill));

    /// <summary>The part that catches the light: the stem's face, the lid.</summary>
    public static readonly StyledProperty<IBrush?> FaceProperty = AvaloniaProperty.Register<BudArt, IBrush?>(nameof(Face));

    /// <summary>The silicone tip.</summary>
    public static readonly StyledProperty<IBrush?> TipProperty = AvaloniaProperty.Register<BudArt, IBrush?>(nameof(Tip));

    /// <summary>Openings and seams.</summary>
    public static readonly StyledProperty<IBrush?> DetailProperty = AvaloniaProperty.Register<BudArt, IBrush?>(nameof(Detail));

    /// <summary>The lit edge.</summary>
    public static readonly StyledProperty<IBrush?> EdgeProperty = AvaloniaProperty.Register<BudArt, IBrush?>(nameof(Edge));

    // Drawn on a 48 × 72 grid (a bud) and an 84 × 60 grid (the case), then scaled to the control.
    private static readonly Size BudGrid = new(48, 72);
    private static readonly Size CaseGrid = new(84, 60);

    private static readonly Geometry Shell = Geometry.Parse(
        "M23,5.5 C33.5,3.6 42.2,10 43,19.6 C43.6,27 40.4,32.6 37.4,36.4 L36.6,61.4 C36.5,65.7 33.8,68.6 30.3,68.6 C26.8,68.6 24.1,65.7 24,61.4 L23.6,38.6 C15.6,37 11,30.4 11.4,21.9 C11.8,13.4 16.4,6.7 23,5.5 Z");

    private static readonly Geometry StemFace = Geometry.Parse(
        "M31.6,11.4 C35.9,11.4 38.3,14.6 38.1,19 L36.6,61.4 C36.5,65.7 33.8,68.6 30.3,68.6 C26.8,68.6 24.4,65.7 24.4,61.4 L25.1,19 C25.2,14.6 27.4,11.4 31.6,11.4 Z");

    private static readonly Geometry TipShape = Geometry.Parse(
        "M12.6,12.2 C15.6,14.6 16.6,26.6 14.2,31.2 C12.6,34.2 8.4,33.6 5.4,30.4 C1.8,26.6 0.8,19.6 3.4,15.2 C5.6,11.4 9.8,10 12.6,12.2 Z");

    private static readonly Geometry TipOpening = Geometry.Parse(
        "M5.6,17.6 C7.4,17.2 8.8,19.8 8.8,22.8 C8.8,25.8 7.6,28 5.9,27.7 C4.1,27.4 3,24.9 3,22.3 C3,19.8 4,17.9 5.6,17.6 Z");

    private static readonly Geometry ShellLight = Geometry.Parse("M15.4,17.4 C16.8,11.6 20.4,8.2 25.6,7.6");

    private static readonly Geometry CaseShape = Geometry.Parse(
        "M26,3 L58,3 C72,3 81.5,13.4 81.5,28 C81.5,44.6 71.4,57 56,57 L28,57 C12.6,57 2.5,44.6 2.5,28 C2.5,13.4 12,3 26,3 Z");

    private static readonly Geometry CaseLid = Geometry.Parse(
        "M26,3 L58,3 C70.6,3 79.6,11.4 81.2,23.6 C70,26.4 57,27.6 42,27.6 C27,27.6 14,26.4 2.8,23.6 C4.4,11.4 13.4,3 26,3 Z");

    private static readonly Geometry CaseSeam = Geometry.Parse("M2.8,23.6 C14,26.4 27,27.6 42,27.6 C57,27.6 70,26.4 81.2,23.6");

    private static readonly Geometry CaseLight = Geometry.Parse("M13,14.6 C16.4,9.4 21.4,6.6 27.4,6.4 L45,6.4");

    static BudArt() => AffectsRender<BudArt>(PieceProperty, FillProperty, FaceProperty, TipProperty, DetailProperty, EdgeProperty);

    public BudPiece Piece
    {
        get => GetValue(PieceProperty);
        set => SetValue(PieceProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public IBrush? Face
    {
        get => GetValue(FaceProperty);
        set => SetValue(FaceProperty, value);
    }

    public IBrush? Tip
    {
        get => GetValue(TipProperty);
        set => SetValue(TipProperty, value);
    }

    public IBrush? Detail
    {
        get => GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }

    public IBrush? Edge
    {
        get => GetValue(EdgeProperty);
        set => SetValue(EdgeProperty, value);
    }

    private Size Grid => Piece == BudPiece.Case ? CaseGrid : BudGrid;

    // The width follows the height, so a layout only has to say how tall a piece is.
    protected override Size MeasureOverride(Size availableSize)
    {
        var grid = Grid;
        var height = double.IsInfinity(availableSize.Height) ? grid.Height : availableSize.Height;
        var width = height * grid.Width / grid.Height;
        return width <= availableSize.Width ? new Size(width, height) : new Size(availableSize.Width, availableSize.Width * grid.Height / grid.Width);
    }

    public override void Render(DrawingContext context)
    {
        var grid = Grid;
        var scale = Math.Min(Bounds.Width / grid.Width, Bounds.Height / grid.Height);
        if (scale <= 0)
        {
            return;
        }

        var transform = Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation((Bounds.Width - grid.Width * scale) / 2, (Bounds.Height - grid.Height * scale) / 2);
        if (Piece == BudPiece.RightBud)
        {
            transform = Matrix.CreateScale(-1, 1) * Matrix.CreateTranslation(grid.Width, 0) * transform;
        }

        // Hairlines stay about a pixel wide whatever the size; the finest details go when there's no room for them.
        var line = Math.Max(0.6, 1 / scale);
        var detailed = scale > 0.5;
        using (context.PushTransform(transform))
        {
            if (Piece == BudPiece.Case)
            {
                DrawCase(context, line, detailed);
            }
            else
            {
                DrawBud(context, line, detailed);
            }
        }
    }

    private void DrawBud(DrawingContext context, double line, bool detailed)
    {
        context.DrawGeometry(Tip, Pen(Edge, line), TipShape);
        if (detailed)
        {
            context.DrawGeometry(Detail, null, TipOpening);
        }

        context.DrawGeometry(Fill, Pen(Edge, line), Shell);
        context.DrawGeometry(Face, null, StemFace);
        context.DrawRectangle(Detail, null, new RoundedRect(new Rect(30.3, 16, 3, 8), 1.5));
        if (detailed)
        {
            context.DrawRectangle(Detail, null, new RoundedRect(new Rect(27.8, 63.6, 5, 1.6), 0.8));
            context.DrawGeometry(null, Pen(Edge, line * 1.4), ShellLight);
        }
    }

    private void DrawCase(DrawingContext context, double line, bool detailed)
    {
        context.DrawGeometry(Fill, Pen(Edge, line), CaseShape);
        context.DrawGeometry(Face, null, CaseLid);
        context.DrawGeometry(null, Pen(Detail, Math.Max(1.2, line)), CaseSeam);
        if (detailed)
        {
            context.DrawRectangle(Detail, null, new RoundedRect(new Rect(39.5, 34, 5, 1.8), 0.9));
            context.DrawGeometry(null, Pen(Edge, line * 1.4), CaseLight);
        }
    }

    private static Pen? Pen(IBrush? brush, double width) => brush is null ? null : new Pen(brush, width, lineCap: PenLineCap.Round);
}
