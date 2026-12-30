using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Samaat.UI.Controls;

/// <summary>
/// A picture of something that stands on the floor. An earbud's stem leans, so the picture's middle isn't where it touches
/// the ground; this moves the picture until that spot is over the ring's middle, or as near as its place allows.
/// </summary>
public sealed class StandingImage : Image
{
    /// <summary>The share of the way the foot moves to the middle: all of it would look pushed aside.</summary>
    public const double Settle = 0.5;

    private const int Sample = 32;

    private double _foot;

    protected override Type StyleKeyOverride => typeof(Image);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty)
        {
            _foot = Foot(Source as Bitmap);
        }
    }

    protected override void ArrangeCore(Rect finalRect)
    {
        // Never out of its own place: the next piece stands right beside it.
        var width = DesiredSize.Width - Margin.Left - Margin.Right;
        var room = Math.Max(0, (finalRect.Width - DesiredSize.Width) / 2);
        base.ArrangeCore(finalRect.Translate(new Vector(Math.Clamp(-_foot * Settle * width, -room, room), 0)));
    }

    /// <summary>Where the picture touches the ground: from -0.5 (its left edge) through 0 (its middle) to 0.5.</summary>
    public static double Foot(Bitmap? picture)
    {
        if (picture is null || picture.PixelSize.Width < 1 || picture.PixelSize.Height < 1)
        {
            return 0;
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

            // The lowest eighth that has anything in it.
            bool Solid(int x, int y) => pixels[(((y * Sample) + x) * 4) + 3] > 128;
            var lowest = Enumerable.Range(0, Sample).LastOrDefault(y => Enumerable.Range(0, Sample).Any(x => Solid(x, y)), -1);
            var touching = (from y in Enumerable.Range(lowest - (Sample / 8), (Sample / 8) + 1)
                            where y >= 0
                            from x in Enumerable.Range(0, Sample)
                            where Solid(x, y)
                            select x + 0.5).ToList();
            return touching.Count == 0 ? 0 : (touching.Average() / Sample) - 0.5;
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return 0; // a picture that can't be read just stands as it is
        }
    }
}
