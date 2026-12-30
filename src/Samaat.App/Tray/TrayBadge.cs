using System.Buffers.Binary;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;

namespace Samaat.App.Tray;

/// <summary>What the live tray icon says: one level, and whether it is charging or low.</summary>
public readonly record struct TrayBadge(int Percent, bool Charging, bool Low);

/// <summary>
/// Draws <see cref="TrayBadge"/> at the sizes Windows uses next to the clock. The icon brings its own tile, so it reads the
/// same on a light and a dark taskbar. The states differ in shape as well as colour: charging has a bolt, low has a "!".
/// </summary>
public static class TrayBadgeArt
{
    /// <summary>16 px at 100 % display scaling up to 64 px at 400 %. Avalonia hands Windows the size nearest the taskbar's.</summary>
    public static readonly IReadOnlyList<int> Sizes = [16, 20, 24, 28, 32, 36, 40, 48, 64];

    // The logo's own colours (Samaat.UI.Logo): fixed, because the taskbar follows neither the app's theme nor its accent.
    private static readonly IBrush Dark = Brush("#0F1216"), Light = Brush("#FFFFFF"), Lime = Brush("#C8F169"), Red = Brush("#C42B1C"), Track = Brush("#48515C");

    // Digits are built from the seven bars of a calculator digit: top, upper left, upper right, middle, lower left, lower right,
    // bottom. A font's curves blur at 16 px; whole-pixel bars don't, at any size.
    private static readonly string[] Bars = ["1110111", "0010010", "1011101", "1011011", "0111010", "1101011", "1101111", "1010010", "1111111", "1111011"];

    private static ImmutableSolidColorBrush Brush(string colour) => new(Color.Parse(colour));

    /// <summary>All sizes in one .ico. UI thread only.</summary>
    public static WindowIcon Icon(TrayBadge badge)
    {
        using var stream = new MemoryStream(Ico(badge));
        return new WindowIcon(stream);
    }

    /// <summary>The .ico file's bytes. UI thread only.</summary>
    public static byte[] Ico(TrayBadge badge) => Ico(Sizes.Select(size => (size, Png(badge, size))).ToList());

    /// <summary>One size as PNG bytes. UI thread only.</summary>
    public static byte[] Png(TrayBadge badge, int size)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(size, size));
        using (var context = bitmap.CreateDrawingContext())
        {
            Draw(context, badge, size);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream);
        return stream.ToArray();
    }

    private static void Draw(DrawingContext context, TrayBadge badge, int size)
    {
        int Px(double sixteenths) => Math.Max(1, (int)Math.Round(sixteenths * size / 16, MidpointRounding.AwayFromZero));

        var tile = badge.Charging ? Lime : badge.Low ? Red : Dark;
        var ink = badge.Charging ? Dark : Light;
        context.DrawRectangle(tile, null, new Rect(0, 0, size, size), Px(3), Px(3));

        var text = Math.Clamp(badge.Percent, 0, 100).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var mark = badge.Low && !badge.Charging;
        var gap = Px(1);
        var stem = Px(2);
        var top = Px(badge.Charging ? 1 : 2);
        var height = Px(badge.Charging ? 7 : 8);
        var room = size - (2 * Px(1)) - (mark ? stem + gap : 0);
        // "1" is one stem wide, so 100 fits without shrinking.
        var wide = text.Count(c => c != '1');
        var ones = text.Length - wide;
        var width = wide == 0 ? stem : Math.Min(Px(6), (room - (ones * stem) - (gap * (text.Length - 1))) / wide);
        var total = (wide * width) + (ones * stem) + (gap * (text.Length - 1)) + (mark ? gap + stem : 0);
        // The bars get thinner before the holes between them close: a 6 mustn't look like an 8.
        var beam = Math.Clamp((height - 4) / 3, 1, Px(1.5));
        var x = (size - total + (mark ? 0 : 1)) / 2;
        foreach (var c in text)
        {
            var w = c == '1' ? stem : width;
            Digit(context, ink, c - '0', new PixelRect(x, top, w, height), Math.Min(stem, Math.Max(1, (w - 1) / 2)), beam);
            x += w + gap;
        }

        if (mark)
        {
            context.FillRectangle(ink, new Rect(x, top, stem, height - stem - gap));
            context.FillRectangle(ink, new Rect(x, top + height - stem, stem, stem));
        }

        if (badge.Charging)
        {
            var boltTop = top + height + Px(0.5);
            Bolt(context, ink, new PixelRect(0, boltTop, size, size - boltTop - Px(0.5)));
            return;
        }

        var barWidth = size - (2 * Px(2));
        var barTop = size - Px(4);
        context.FillRectangle(badge.Low ? Dark : Track, new Rect(Px(2), barTop, barWidth, Px(2)));
        if (badge.Percent > 0)
        {
            context.FillRectangle(badge.Low ? Light : Lime, new Rect(Px(2), barTop, Math.Clamp((int)Math.Round(barWidth * badge.Percent / 100.0), 1, barWidth), Px(2)));
        }
    }

    private static void Digit(DrawingContext context, IBrush ink, int digit, PixelRect box, int stem, int beam)
    {
        if (digit == 1)
        {
            context.FillRectangle(ink, new Rect(box.X, box.Y, box.Width, box.Height));
            return;
        }

        var bars = Bars[digit];
        var middle = box.Y + ((box.Height - beam) / 2);
        void Fill(int bar, int x, int y, int right, int bottom)
        {
            if (bars[bar] == '1')
            {
                context.FillRectangle(ink, new Rect(x, y, right - x, bottom - y));
            }
        }

        Fill(0, box.X, box.Y, box.Right, box.Y + beam);
        Fill(1, box.X, box.Y, box.X + stem, middle + beam);
        Fill(2, box.Right - stem, box.Y, box.Right, middle + beam);
        Fill(3, box.X, middle, box.Right, middle + beam);
        Fill(4, box.X, middle, box.X + stem, box.Bottom);
        Fill(5, box.Right - stem, middle, box.Right, box.Bottom);
        Fill(6, box.X, box.Bottom - beam, box.Right, box.Bottom);
    }

    // Below 28 px a slanted line is only blur, so the bolt is placed pixel by pixel there.
    private static readonly string[] SmallBolt = ["..XX.", ".XX..", "XXXXX", "..XX.", ".XX..", ".X..."];
    private static readonly string[] MediumBolt = ["...XX.", "..XX..", ".XX...", "XXXXXX", "...XX.", "..XX..", ".XX...", ".X...."];

    private static void Bolt(DrawingContext context, IBrush ink, PixelRect room)
    {
        if (room.Width < 28)
        {
            var rows = room.Height < MediumBolt.Length ? SmallBolt : MediumBolt;
            var left = (room.Width - rows[0].Length + 1) / 2;
            var top = room.Y + ((room.Height - rows.Length) / 2);
            for (var y = 0; y < rows.Length; y++)
            {
                context.FillRectangle(ink, new Rect(left + rows[y].IndexOf('X'), top + y, rows[y].Count(c => c == 'X'), 1));
            }

            return;
        }

        var height = room.Height - 1.0;
        var width = height * 0.8;
        Point At(double x, double y) => new(((room.Width - width) / 2) + (width * x), room.Y + 0.5 + (height * y));
        var bolt = new StreamGeometry();
        using (var path = bolt.Open())
        {
            path.BeginFigure(At(0.62, 0), true);
            path.LineTo(At(0.08, 0.6));
            path.LineTo(At(0.44, 0.6));
            path.LineTo(At(0.38, 1));
            path.LineTo(At(0.92, 0.4));
            path.LineTo(At(0.56, 0.4));
            path.EndFigure(true);
        }

        context.DrawGeometry(ink, null, bolt);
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
