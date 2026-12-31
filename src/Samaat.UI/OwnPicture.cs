using SkiaSharp;

namespace Samaat.UI;

/// <summary>
/// A picture somebody chose for their own earbuds. It is read once and kept as a small copy in the app's data folder: turned
/// upright, without the place, time and camera a photo carries. It never leaves the device.
/// The chosen file can be anything, so its size is checked before it is read and its dimensions before they are unpacked.
/// </summary>
public static class OwnPicture
{
    public const long LargestFile = 30 * 1024 * 1024;

    /// <summary>A small file can unpack to gigabytes; phones take 50 to 200 megapixels, and JPEGs shrink while they are read.</summary>
    private const long LargestUnpacked = 64_000_000;

    private const int Kept = 1024;

    /// <summary>Reads a picture and returns the copy to keep, or null with a sentence for the person.</summary>
    public static byte[]? Read(Stream file, out string? problem)
    {
        problem = null;
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = file.Read(buffer, 0, buffer.Length)) > 0)
        {
            copy.Write(buffer, 0, read);
            if (copy.Length > LargestFile)
            {
                problem = "That picture is larger than 30 MB. Choose a smaller one.";
                return null;
            }
        }

        if (IsHeif(copy.GetBuffer().AsSpan(0, (int)copy.Length)))
        {
            problem = "Samaat can't read HEIC pictures. Save it as a JPG or PNG first, then choose that.";
            return null;
        }

        try
        {
            using var data = SKData.CreateCopy(copy.GetBuffer().AsSpan(0, (int)copy.Length));
            using var codec = SKCodec.Create(data);
            if (codec is null || codec.Info.Width < 1 || codec.Info.Height < 1)
            {
                problem = "Samaat can't read that file. Choose a JPG, PNG or WebP picture.";
                return null;
            }

            // The smallest size the format can give that is still large enough
            var wanted = Math.Min(1f, 2f * Kept / Math.Max(codec.Info.Width, codec.Info.Height));
            var size = codec.GetScaledDimensions(wanted);
            if ((long)size.Width * size.Height > LargestUnpacked)
            {
                problem = "That picture has too many pixels. Choose a smaller one.";
                return null;
            }

            using var bitmap = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            {
                problem = "Samaat can't read that picture. It may be damaged.";
                return null;
            }

            return Upright(bitmap, codec.EncodedOrigin);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or OutOfMemoryException or NotSupportedException)
        {
            problem = "Samaat can't read that picture. It may be damaged.";
            return null;
        }
    }

    private static byte[] Upright(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        var turned = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (width, height) = turned ? (bitmap.Height, bitmap.Width) : (bitmap.Width, bitmap.Height);
        var scale = Math.Min(1f, (float)Kept / Math.Max(width, height));
        var (w, h) = (Math.Max(1, (int)MathF.Round(width * scale)), Math.Max(1, (int)MathF.Round(height * scale)));
        using var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        if (!HasCutOut(bitmap))
        {
            // A photo with its background gets round corners, so it stands on the stage like a print and not like a hole in it
            using var corners = new SKRoundRect(new SKRect(0, 0, w, h), Math.Min(w, h) * 0.08f);
            canvas.ClipRoundRect(corners, antialias: true);
        }

        canvas.Scale(scale);
        var (x, y) = ((float)width, (float)height);
        var upright = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, x, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, x, 0, -1, y, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, y, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, x, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, x, -1, 0, y, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, y, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
        canvas.Concat(ref upright);
        using var image = SKImage.FromBitmap(bitmap);
        using var smooth = new SKPaint { FilterQuality = SKFilterQuality.Medium }; // the one that shrinks in steps
        canvas.DrawImage(image, 0, 0, smooth);
        using var result = surface.Snapshot();
        using var encoded = result.Encode(SKEncodedImageFormat.Webp, 90);
        return encoded.ToArray();
    }

    /// <summary>Whether the picture's background was already taken away: any of its corners is see-through.</summary>
    private static bool HasCutOut(SKBitmap b) =>
        new[] { b.GetPixel(0, 0), b.GetPixel(b.Width - 1, 0), b.GetPixel(0, b.Height - 1), b.GetPixel(b.Width - 1, b.Height - 1) }.Any(c => c.Alpha < 128);

    // iPhones save these; Skia has no reader for them
    private static bool IsHeif(ReadOnlySpan<byte> bytes) =>
        bytes.Length > 12 && bytes[4..8].SequenceEqual("ftyp"u8)
        && (bytes[8..12].SequenceEqual("heic"u8) || bytes[8..12].SequenceEqual("heix"u8) || bytes[8..12].SequenceEqual("mif1"u8) || bytes[8..12].SequenceEqual("msf1"u8));
}

/// <summary>The kept copies, one per device, in a folder of the app's own data. The names say nothing about the device.</summary>
public sealed class OwnPictures(string folder)
{
    /// <summary>The device's own picture, or null when it has none.</summary>
    public string? Find(string deviceId) => PathOf(deviceId) is var path && File.Exists(path) ? path : null;

    /// <summary>Keeps a picture that <see cref="OwnPicture.Read"/> made, in place of an earlier one.</summary>
    public void Save(string deviceId, byte[] picture)
    {
        Directory.CreateDirectory(folder);
        var path = PathOf(deviceId);
        File.WriteAllBytes(path + ".new", picture);
        File.Move(path + ".new", path, overwrite: true); // a crash halfway leaves the earlier picture whole
    }

    public void Remove(string deviceId)
    {
        if (Find(deviceId) is { } path)
        {
            File.Delete(path);
        }
    }

    private string PathOf(string deviceId) =>
        Path.Combine(folder, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(deviceId)))[..24] + ".webp");
}
