using System.Buffers.Binary;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;

namespace Samaat.App.Tray;

/// <summary>The states Windows' own battery icon has.</summary>
public enum TrayBatteryState
{
    Normal,
    Charging,
    Low,
    Critical,
}

/// <summary>What the live tray icon says: one level and its state.</summary>
public readonly record struct TrayBadge(int Percent, TrayBatteryState State = TrayBatteryState.Normal);

/// <summary>
/// Draws the live tray icon: a battery after Windows 11's own (2025 design), as large as a tray icon can be, with the percentage
/// inside and two earbuds at its top left corner. Lines and digits take the taskbar's text colour; only the charge is ever
/// coloured, the way Windows does it: green while charging, amber when low, red when critical.
/// </summary>
/// <remarks>
/// Samaat's own drawing. Windows' picture isn't copied, and its icon fonts only have the design before this one. The charge is
/// softer than Windows draws it, because the digits stand on it: they stay one colour wherever the charge ends.
/// </remarks>
public static class TrayBadgeArt
{
    /// <summary>16 px at 100 % display scaling up to 64 px at 400 %. Avalonia hands Windows the size nearest the taskbar's.</summary>
    public static readonly IReadOnlyList<int> Sizes = [16, 20, 24, 28, 32, 36, 40, 48, 64];

    // Below this, slanted and curved lines are only blur: digits and bolt are placed pixel by pixel.
    private const int SmallestSmooth = 24;

    private static readonly IBrush White = Brush("#FFFFFF"), Black = Brush("#191919");

    private static ImmutableSolidColorBrush Brush(string colour) => new(Color.Parse(colour));

    private static IBrush Charge(TrayBatteryState state, bool lightTaskbar) => Brush((state, lightTaskbar) switch
    {
        (TrayBatteryState.Charging, false) => "#2E8B3A",
        (TrayBatteryState.Charging, true) => "#8FD08A",
        (TrayBatteryState.Low, false) => "#B46F00",
        (TrayBatteryState.Low, true) => "#F2B84B",
        (TrayBatteryState.Critical, false) => "#C4291C",
        (TrayBatteryState.Critical, true) => "#F07F72",
        (_, false) => "#4DFFFFFF",
        _ => "#44191919",
    });

    /// <summary>The icon in every size. UI thread only.</summary>
    public static WindowIcon Icon(TrayBadge badge, bool lightTaskbar)
    {
        using var stream = new MemoryStream(Ico(badge, lightTaskbar));
        return new WindowIcon(stream);
    }

    /// <summary>One .ico file with a picture for every size. UI thread only.</summary>
    public static byte[] Ico(TrayBadge badge, bool lightTaskbar) => Ico(Sizes.Select(size => (size, Png(badge, size, lightTaskbar))).ToList());

    /// <summary>One size as PNG bytes. UI thread only.</summary>
    public static byte[] Png(TrayBadge badge, int size, bool lightTaskbar)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(size, size));
        using (var context = bitmap.CreateDrawingContext())
        {
            Draw(context, badge, size, lightTaskbar);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream);
        return stream.ToArray();
    }

    // All measures are in sixteenths of the icon, the size at 100 % scaling. Straight edges land on whole pixels.
    private static void Draw(DrawingContext context, TrayBadge badge, int size, bool lightTaskbar)
    {
        var u = size / 16.0;
        var ink = lightTaskbar ? Black : White;
        var percent = Math.Clamp(badge.Percent, 0, 100);
        var line = Whole(1.05 * u);
        var clear = Whole(0.8 * u); // around whatever stands on the outline, like Windows' own overlays
        var gap = size < 20 ? 0 : Whole(0.7 * u); // at 16 px the digits need that row

        var top = Whole(5 * u);
        var body = new Rect(0, top, size - Whole(u), size - top);
        var radius = 3 * u;
        var shell = Without(Rounded(body, radius), Rounded(body.Deflate(line), Math.Max(0.5, radius - line)));
        var nubTop = Whole(3.5 * u);
        shell = With(shell, Rounded(new Rect(body.Right - (0.5 * u), body.Y + nubTop, size - body.Right + (0.5 * u), body.Height - (2 * nubTop)), 0.8 * u));

        var inside = body.Deflate(line + gap);
        var width = percent == 0 ? 0 : Math.Max(Whole(u), Math.Round(inside.Width * percent / 100));
        var charge = new CombinedGeometry(GeometryCombineMode.Intersect, Rounded(inside, Math.Max(0, radius - line - gap)),
            new RectangleGeometry(new Rect(inside.X, inside.Y, width, inside.Height)));

        var (buds, stems) = Buds(size, top + (size < SmallestSmooth ? 0 : line - clear));
        shell = Without(shell, Widened(buds, clear, ink));
        shell = Without(shell, new RectangleGeometry(stems.Inflate(clear)));
        if (badge.State == TrayBatteryState.Charging)
        {
            var bolt = Bolt(size, top + line + (0.6 * u));
            shell = Without(shell, Widened(bolt, clear, ink));
            // The bit of outline left between the earbuds and the bolt is too short to read as a line.
            shell = Without(shell, new RectangleGeometry(new Rect(stems.Right, top, bolt.Bounds.Center.X - stems.Right, line)));
            context.DrawGeometry(ink, null, bolt);
        }

        context.DrawGeometry(Charge(badge.State, lightTaskbar), null, charge);
        context.DrawGeometry(ink, null, shell);
        context.DrawGeometry(ink, null, buds);
        context.DrawGeometry(ink, null, Digits(percent, size, body.Deflate(line)));
    }

    private static double Whole(double pixels) => Math.Max(1, Math.Round(pixels, MidpointRounding.AwayFromZero));

    private static Geometry Rounded(Rect rect, double radius) => new RectangleGeometry(rect, radius, radius);

    private static Geometry With(Geometry a, Geometry b) => new CombinedGeometry(GeometryCombineMode.Union, a, b);

    private static Geometry Without(Geometry a, Geometry b) => new CombinedGeometry(GeometryCombineMode.Exclude, a, b);

    private static Geometry Widened(Geometry shape, double by, IBrush any) => With(shape, shape.GetWidenedGeometry(new Pen(any, 2 * by, lineJoin: PenLineJoin.Round)));

    // Two earbuds from the front: the heads outside and tilted out, the stems inside. Any closer together and they read as one plant.
    private static (Geometry Shape, Rect Stems) Buds(int size, double height)
    {
        var u = size / 16.0;
        var smooth = size >= SmallestSmooth;
        var (head, tall, stem, apart) = (Whole(4 * u), Whole(3.2 * u), Whole((smooth ? 1.8 : 2) * u), Math.Max(2, Whole(1.4 * u)));
        Geometry Bud(double x, bool left)
        {
            var stemX = left ? x + head - stem : x;
            if (!smooth)
            {
                return With(new RectangleGeometry(new Rect(x, 0, head, tall), head * 0.45, tall * 0.5),
                    Rounded(new Rect(stemX, tall / 2, stem, height - (tall / 2)), stem * 0.45));
            }

            var middle = new Point(x + (head / 2), tall * 0.52);
            var ball = new EllipseGeometry(new Rect(middle.X - (head * 0.54), middle.Y - (tall * 0.46), head * 1.08, tall * 0.92))
            {
                Transform = new RotateTransform(left ? -28 : 28, middle.X, middle.Y),
            };
            return With(ball, Rounded(new Rect(stemX, 0, stem, height), stem * 0.45));
        }

        return (With(Bud(0, true), Bud(head + apart, false)), new Rect(head - stem, tall, (2 * stem) + apart, height - tall));
    }

    private static readonly string[] SmallBolt = ["..XX", ".XX.", "XXXX", ".XX.", "XX.."];

    private static Geometry Bolt(int size, double bottom)
    {
        var u = size / 16.0;
        if (size < SmallestSmooth)
        {
            return FromPixels(SmallBolt, size - SmallBolt[0].Length - (size < 20 ? 0 : 2), 0);
        }

        Point At(double x, double y) => new((10.6 + (4 * x)) * u, bottom * y);
        var bolt = new StreamGeometry();
        using var path = bolt.Open();
        path.BeginFigure(At(0.68, 0), true);
        path.LineTo(At(0, 0.58));
        path.LineTo(At(0.44, 0.58));
        path.LineTo(At(0.32, 1));
        path.LineTo(At(1, 0.4));
        path.LineTo(At(0.58, 0.4));
        path.EndFigure(true);
        return bolt;
    }

    private static readonly string[][] SmallDigits =
    [
        [".XXX.", "X...X", "X...X", "X...X", "X...X", "X...X", ".XXX."],
        [".X", "XX", ".X", ".X", ".X", ".X", ".X"],
        [".XXX.", "X...X", "....X", "..XX.", ".X...", "X....", "XXXXX"],
        [".XXX.", "X...X", "....X", "..XX.", "....X", "X...X", ".XXX."],
        ["...X.", "..XX.", ".X.X.", "X..X.", "XXXXX", "...X.", "...X."],
        ["XXXXX", "X....", "XXXX.", "....X", "....X", "X...X", ".XXX."],
        [".XXX.", "X....", "X....", "XXXX.", "X...X", "X...X", ".XXX."],
        ["XXXXX", "....X", "...X.", "...X.", "..X..", "..X..", "..X.."],
        [".XXX.", "X...X", "X...X", ".XXX.", "X...X", "X...X", ".XXX."],
        [".XXX.", "X...X", "X...X", ".XXXX", "....X", "....X", ".XXX."],
    ];

    // Three digits only fit with a narrower 0.
    private static readonly string[] NarrowZero = [".XX.", "X..X", "X..X", "X..X", "X..X", "X..X", ".XX."];

    private static Geometry Digits(int percent, int size, Rect inside)
    {
        var said = percent.ToString(CultureInfo.InvariantCulture);
        if (size < SmallestSmooth)
        {
            var glyphs = said.Select(c => said.Length == 3 && c == '0' ? NarrowZero : SmallDigits[c - '0']).ToList();
            var x = inside.X + Math.Floor((inside.Width - glyphs.Sum(g => g[0].Length) - glyphs.Count + 1) / 2);
            var all = new GeometryGroup { FillRule = FillRule.NonZero };
            foreach (var glyph in glyphs)
            {
                all.Children.Add(FromPixels(glyph, x, inside.Y + Math.Floor((inside.Height - glyph.Length) / 2)));
                x += glyph[0].Length + 1;
            }

            return all;
        }

        FormattedText Text(double em) => new(said, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI Variable Text, Segoe UI, Inter", weight: FontWeight.SemiBold), em, White);
        var em = inside.Height * 1.06;
        var room = inside.Width - (0.6 * size / 16);
        var text = Text(em);
        if (text.Width > room)
        {
            text = Text(em * room / text.Width);
        }

        // As outlines: Windows' coloured text smoothing would leave fringes on a see-through picture.
        var shape = text.BuildGeometry(default) ?? new GeometryGroup();
        var bounds = shape.Bounds;
        shape.Transform = new TranslateTransform(Math.Round(inside.Center.X - (bounds.Width / 2)) - bounds.X, Math.Round(inside.Center.Y + (bounds.Height / 2)) - bounds.Bottom);
        return shape;
    }

    private static Geometry FromPixels(string[] rows, double left, double top)
    {
        var shape = new GeometryGroup { FillRule = FillRule.NonZero };
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] == 'X')
                {
                    var length = rows[y][x..].TakeWhile(c => c == 'X').Count();
                    shape.Children.Add(new RectangleGeometry(new Rect(left + x, top + y, length, 1)));
                    x += length;
                }
            }
        }

        return shape;
    }

    // An .ico is a small directory followed by the pictures; Windows reads PNG pictures in it since Vista.
    private static byte[] Ico(IReadOnlyList<(int Size, byte[] Png)> pictures)
    {
        const int header = 6, entry = 16;
        var offset = header + (entry * pictures.Count);
        var ico = new byte[offset + pictures.Sum(p => p.Png.Length)];
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(4), (ushort)pictures.Count);
        for (var i = 0; i < pictures.Count; i++)
        {
            var (size, png) = pictures[i];
            var at = ico.AsSpan(header + (entry * i), entry);
            at[0] = at[1] = (byte)size;
            BinaryPrimitives.WriteUInt16LittleEndian(at[4..], 1);
            BinaryPrimitives.WriteUInt16LittleEndian(at[6..], 32);
            BinaryPrimitives.WriteInt32LittleEndian(at[8..], png.Length);
            BinaryPrimitives.WriteInt32LittleEndian(at[12..], offset);
            png.CopyTo(ico.AsSpan(offset));
            offset += png.Length;
        }

        return ico;
    }
}
