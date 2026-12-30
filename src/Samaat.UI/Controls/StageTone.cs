using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Samaat.UI.Controls;

/// <summary>
/// The colour of the light on the stage (<see cref="LitStage"/>): taken from the device's own picture, so every pair
/// stands in its own light. Only the hue and a little of its strength come from the picture. How bright each part of
/// the stage is stays fixed, so text on it keeps its contrast whatever the earbuds look like (StageToneTests).
/// </summary>
public static class StageTone
{
    /// <summary>The light for black, white and grey earbuds, and for a device without a picture.</summary>
    public static readonly Color Neutral = Color.FromRgb(0x7C, 0x82, 0x8C);

    /// <summary>How many of the picture's pixels must share a colour before it counts as the earbuds' own.</summary>
    private const double Enough = 0.03;

    private const int Sample = 40;

    /// <summary>
    /// The parts of the stage: the back wall's top and middle, the light on the wall behind the device, the floor, the pool
    /// of light the device stands in and the bright spot in the middle of it, and the floor's front edge.
    /// </summary>
    public readonly record struct Shades(Color Top, Color Wall, Color Halo, Color Floor, Color Pool, Color Core, Color Front);

    /// <summary>
    /// The stage's colours in the dark or the light theme; <paramref name="light"/> goes from the lights turned down (0,
    /// the device isn't connected) to full (1). The numbers are relative luminance (WCAG).
    /// </summary>
    public static Shades For(Color tone, bool dark, double light = 1)
    {
        var hsl = tone.ToHsl();
        var strength = Math.Min(hsl.S, 1);
        var hue = Drift(hsl.H, dark);
        light = Math.Clamp(light, 0, 1);

        // Real light changes colour as it falls off: shadows turn away from yellow, the bright spot turns towards it. One
        // hue at every brightness is what makes a warm light look like mud.
        var warm = hue is < 60 or > 300;
        Color At(double low, double full, double saturation, double turn) =>
            WithLuminance((hue + (warm ? turn : -turn) + 360) % 360, Math.Min(1, saturation * strength * (0.35 + (0.65 * light))), low + ((full - low) * light));
        return dark
            ? new(At(0.010, 0.012, 0.75, -14), At(0.020, 0.042, 0.85, -9), At(0.030, 0.115, 0.95, -3), At(0.024, 0.066, 0.9, -6),
                At(0.044, 0.155, 1, 0), At(0.060, 0.300, 1, 6), At(0.013, 0.016, 0.7, -14))
            : new(At(0.76, 0.80, 0.8, -4), At(0.66, 0.70, 0.95, -2), At(0.72, 0.83, 1, 2), At(0.67, 0.71, 0.95, 0),
                At(0.74, 0.86, 1, 2), At(0.78, 0.95, 1, 6), At(0.76, 0.82, 0.7, 0));
    }

    // Yellow light that is only dimmed turns olive, and orange light that is only paled turns pink. The eye expects amber and
    // apricot, so those hues move a few degrees with the brightness.
    private static double Drift(double hue, bool dark) => dark
        ? hue - (10 * Bump(hue, 48, 22))
        : hue + (9 * Bump(hue, 24, 18));

    private static double Bump(double hue, double at, double width) => Math.Max(0, 1 - (Math.Abs(hue - at) / width));

    /// <summary>The colour that stands out most in a picture, or <see cref="Neutral"/> when it has none.</summary>
    public static Color Of(Bitmap? picture)
    {
        if (picture is null || picture.PixelSize.Width < 1 || picture.PixelSize.Height < 1)
        {
            return Neutral;
        }

        try
        {
            var size = new PixelSize(Sample, Math.Clamp(Sample * picture.PixelSize.Height / picture.PixelSize.Width, 1, Sample * 4));
            using var small = picture.CreateScaledBitmap(size, BitmapInterpolationMode.MediumQuality);
            var stride = size.Width * 4;
            var pixels = new byte[stride * size.Height];
            var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                small.CopyPixels(new PixelRect(size), pinned.AddrOfPinnedObject(), pixels.Length, stride);
            }
            finally
            {
                pinned.Free();
            }

            return Of(pixels, redFirst: small.Format == PixelFormats.Rgba8888);
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return Neutral; // a picture in a format that can't be read back still shows, in neutral light
        }
    }

    /// <summary>The same, from raw pixels with premultiplied alpha.</summary>
    public static Color Of(ReadOnlySpan<byte> pixels, bool redFirst)
    {
        // A dozen hue buckets, each pixel weighing as much as it is colourful.
        const int buckets = 12;
        Span<double> weight = stackalloc double[buckets];
        Span<double> red = stackalloc double[buckets];
        Span<double> green = stackalloc double[buckets];
        Span<double> blue = stackalloc double[buckets];
        var seen = 0;
        for (var i = 0; i + 3 < pixels.Length; i += 4)
        {
            if (pixels[i + 3] < 200)
            {
                continue;
            }

            seen++;
            var (r, g, b) = redFirst ? (pixels[i], pixels[i + 1], pixels[i + 2]) : (pixels[i + 2], pixels[i + 1], pixels[i]);
            var chroma = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
            if (chroma < 30)
            {
                continue;
            }

            var bucket = (int)(Color.FromRgb(r, g, b).ToHsl().H / 360 * buckets) % buckets;
            var share = chroma / 255.0;
            weight[bucket] += share;
            red[bucket] += r * share;
            green[bucket] += g * share;
            blue[bucket] += b * share;
        }

        var best = 0;
        for (var i = 1; i < buckets; i++)
        {
            best = weight[i] > weight[best] ? i : best;
        }

        return seen == 0 || weight[best] / seen < Enough
            ? Neutral
            : Color.FromRgb((byte)(red[best] / weight[best]), (byte)(green[best] / weight[best]), (byte)(blue[best] / weight[best]));
    }

    /// <summary>WCAG relative luminance.</summary>
    public static double Luminance(Color color)
    {
        static double Linear(byte value) => value / 255.0 is var c && c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));
    }

    private static Color WithLuminance(double hue, double saturation, double luminance)
    {
        var (low, high) = (0.0, 1.0);
        for (var i = 0; i < 12; i++)
        {
            var middle = (low + high) / 2;
            if (Luminance(HslColor.FromHsl(hue, saturation, middle).ToRgb()) < luminance)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return HslColor.FromHsl(hue, saturation, low).ToRgb();
    }
}
