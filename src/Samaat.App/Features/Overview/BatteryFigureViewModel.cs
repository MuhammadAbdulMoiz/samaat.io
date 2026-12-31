using CommunityToolkit.Mvvm.ComponentModel;

namespace Samaat.App.Features.Overview;

/// <summary>One number in the battery panel: label, value, unit, meta. Unreported values read "–".</summary>
public sealed partial class BatteryFigureViewModel(string label) : ObservableObject, Samaat.UI.Solids.IStagedBud
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption))]
    public partial string Label { get; set; } = label;

    /// <summary>Which picture the tile shows next to its label: a bud (mirrored for the right one), the case, or none for Lowest bud.</summary>
    public bool IsBud => Label is "Left bud" or "Right bud";

    public bool IsRightBud => Label == "Right bud";

    public bool IsCase => Label == "Case";

    /// <summary>The case stands behind the buds, which come out of it.</summary>
    public int Depth => IsCase ? -1 : 0;

    /// <summary>The drawing of this piece.</summary>
    public Samaat.UI.Controls.BudPiece Piece => IsCase ? Samaat.UI.Controls.BudPiece.Case
        : IsRightBud ? Samaat.UI.Controls.BudPiece.RightBud : Samaat.UI.Controls.BudPiece.LeftBud;

    /// <summary>The model's own photo of this part, shown instead of the drawn bud or case; null draws the generic glyph.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBudGlyph), nameof(ShowsCaseGlyph), nameof(IsDrawn), nameof(IsDrawnPiece), nameof(IsDrawnWhole))]
    public partial Avalonia.Media.Imaging.Bitmap? Photo { get; set; }

    /// <summary>How the model makes this part, for turning it; null while the picture is all there is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAway))]
    public partial Samaat.UI.Solids.SolidPiece? Solid { get; set; }

    /// <summary>The earbuds say that this bud isn't in use: it's in the case, or not connected.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAway), nameof(Caption), nameof(AccessibleText))]
    public partial bool IsPutAway { get; set; }

    /// <summary>It stands in the case, not on its ring. Only a model in 3D can show that; a drawing stays on its ring.</summary>
    public bool IsAway => IsBud && IsPutAway && Solid is not null;

    /// <summary>It's on its way out of the case, or back into it.</summary>
    [ObservableProperty]
    public partial bool IsLeaving { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(AccessibleText))]
    public partial bool IsEntering { get; set; }

    /// <summary>Where the earbuds say a bud is when it isn't in use, in a few words; empty while it is, or when nobody knows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(AccessibleText))]
    public partial string Place { get; set; } = "";

    /// <summary>The words change with the picture, not before it.</summary>
    private bool SaysPlace => Place.Length > 0 && (IsPutAway || IsEntering);

    /// <summary>What stands under its level.</summary>
    public string Caption => SaysPlace ? $"{Label} · {Place}" : Label;

    public bool ShowsBudGlyph => IsBud && Photo is null;

    public bool ShowsCaseGlyph => IsCase && Photo is null;

    public bool IsDrawn => Photo is null;

    /// <summary>The level of the whole device (a headset), not of one piece.</summary>
    public bool IsWhole => !IsBud && !IsCase;

    public bool IsDrawnPiece => IsDrawn && !IsWhole;

    public bool IsDrawnWhole => IsDrawn && IsWhole;

    [ObservableProperty]
    public partial string Value { get; set; } = "–";

    [ObservableProperty]
    public partial string Unit { get; set; } = "";

    [ObservableProperty]
    public partial string Meta { get; set; } = "";

    [ObservableProperty]
    public partial double Percent { get; set; }

    [ObservableProperty]
    public partial bool HasLevel { get; set; }

    [ObservableProperty]
    public partial bool IsReported { get; set; }

    [ObservableProperty]
    public partial bool IsLow { get; set; }

    [ObservableProperty]
    public partial bool IsCritical { get; set; }

    [ObservableProperty]
    public partial bool IsCharging { get; set; }

    /// <summary>Its level in words, e.g. "Left bud, 80 percent, charging".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleText))]
    public partial string Reading { get; set; } = "";

    /// <summary>What a screen reader says: the level, and where the bud is.</summary>
    public string AccessibleText => SaysPlace ? $"{Reading}, {Place}" : Reading;
}
