using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Samaat.UI.Controls;

/// <summary>
/// A picture of something that stands on the floor. An earbud's stem leans, so the picture's middle isn't where it touches
/// the ground; this moves the picture until that spot is over its ring's middle, or as near as its place allows.
/// </summary>
public sealed class StandingImage : Image
{
    /// <summary>How far the picture may lean out of its own place on either side.</summary>
    public static readonly StyledProperty<double> OverhangProperty = AvaloniaProperty.Register<StandingImage, double>(nameof(Overhang), 28);

    private const int Sample = 32;

    static StandingImage() => AffectsArrange<StandingImage>(OverhangProperty);

    protected override Type StyleKeyOverride => typeof(Image);

    public double Overhang
    {
        get => GetValue(OverhangProperty);
        set => SetValue(OverhangProperty, value);
    }

    /// <summary>What touches the ground, from 0 (the picture's left edge) to 1.</summary>
    public (double From, double To) Ground { get; private set; } = (0.3, 0.7);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty)
        {
            Ground = GroundOf(Source as Bitmap);
        }
    }

    protected override void ArrangeCore(Rect finalRect)
    {
        var width = DesiredSize.Width - Margin.Left - Margin.Right;
        var room = Math.Max(0, (finalRect.Width - DesiredSize.Width) / 2) + Overhang;
        var shift = (0.5 - ((Ground.From + Ground.To) / 2)) * width;
        base.ArrangeCore(finalRect.Translate(new Vector(Math.Clamp(shift, -room, room), 0)));
    }

    /// <summary>The part of the picture's width its lowest eighth takes up.</summary>
    public static (double From, double To) GroundOf(Bitmap? picture)
    {
        if (picture is null || picture.PixelSize.Width < 1 || picture.PixelSize.Height < 1)
        {
            return (0.3, 0.7);
        }

        try
        {
            using var small = picture.CreateScaledBitmap(new PixelSize(Sample, Sample), BitmapInterpolationMode.MediumQuality);
            var pixels = new byte[Sample * Sample * 4];
            var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                small.CopyPixels(new PixelRect(0, 0, Sample, Sample), pinned.AddrOfPinnedObject(), pixels.Length, Sample * 4);
            }
            finally
            {
                pinned.Free();
            }

            bool Solid(int x, int y) => pixels[(((y * Sample) + x) * 4) + 3] > 128;
            var lowest = Enumerable.Range(0, Sample).LastOrDefault(y => Enumerable.Range(0, Sample).Any(x => Solid(x, y)), -1);
            var touching = Enumerable.Range(0, Sample)
                .Where(x => Enumerable.Range(Math.Max(0, lowest - (Sample / 8)), Math.Min(lowest, Sample / 8) + 1).Any(y => Solid(x, y)))
                .ToList();
            return touching.Count == 0 ? (0.3, 0.7) : ((double)touching[0] / Sample, (touching[^1] + 1.0) / Sample);
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return (0.3, 0.7); // a picture that can't be read just stands as it is
        }
    }
}
