using Avalonia.Headless.XUnit;
using Samaat.UI;
using SkiaSharp;

namespace Samaat.App.Tests;

/// <summary>What happens to a picture somebody chooses: any file can come in, only a small clean picture is kept.</summary>
public class OwnPictureTests
{
    private static byte[] Encode(int width, int height, SKEncodedImageFormat format, SKColor corner, SKColor rest)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(rest);
        using (var canvas = new SKCanvas(bitmap))
        {
            using var paint = new SKPaint { Color = corner, BlendMode = SKBlendMode.Src };
            canvas.DrawRect(0, 0, width / 2, height / 2, paint);
        }

        using var data = bitmap.Encode(format, 95);
        return data.ToArray();
    }

    private static SKBitmap Kept(byte[] file)
    {
        var picture = OwnPicture.Read(new MemoryStream(file), out var problem);
        Assert.Null(problem);
        return SKBitmap.Decode(picture);
    }

    private static string? Problem(byte[] file)
    {
        Assert.Null(OwnPicture.Read(new MemoryStream(file), out var problem));
        return problem;
    }

    [AvaloniaTheory]
    [InlineData(4000, 3000, 1024, 768)]
    [InlineData(300, 200, 300, 200)] // never made larger
    [InlineData(5000, 3, 1024, 1)]
    public void LargePictures_AreMadeSmaller(int width, int height, int keptWidth, int keptHeight)
    {
        using var kept = Kept(Encode(width, height, SKEncodedImageFormat.Jpeg, SKColors.Red, SKColors.Blue));
        Assert.Equal((keptWidth, keptHeight), (kept.Width, kept.Height));
    }

    /// <summary>A JPEG with an Exif block that only says which way up the camera was held.</summary>
    private static byte[] Turned(byte orientation)
    {
        var jpeg = Encode(400, 200, SKEncodedImageFormat.Jpeg, SKColors.Red, SKColors.Blue);
        byte[] exif = [0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0, (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
            0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0, 0, 0, 0, 0];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    [AvaloniaTheory]
    [InlineData(1, 400, 200, 0, 0)]
    [InlineData(2, 400, 200, 1, 0)]
    [InlineData(3, 400, 200, 1, 1)]
    [InlineData(4, 400, 200, 0, 1)]
    [InlineData(5, 200, 400, 0, 0)]
    [InlineData(6, 200, 400, 1, 0)]
    [InlineData(7, 200, 400, 1, 1)]
    [InlineData(8, 200, 400, 0, 1)]
    public void PhonePhotos_ArePutUpright(byte orientation, int width, int height, int redRight, int redBottom)
    {
        using var kept = Kept(Turned(orientation));
        Assert.Equal((width, height), (kept.Width, kept.Height));
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var colour = kept.GetPixel((int)(width * (0.25 + (x * 0.5))), (int)(height * (0.25 + (y * 0.5))));
            Assert.Equal((x, y) == (redRight, redBottom), colour.Red > colour.Blue);
        }
    }

    [AvaloniaFact]
    public void OnlyThePictureIsKept_NotWhatTheCameraWroteAboutIt()
    {
        var kept = OwnPicture.Read(new MemoryStream(Turned(6)), out _)!;
        Assert.Equal(-1, kept.AsSpan().IndexOf("Exif"u8));
        Assert.Equal(-1, kept.AsSpan().IndexOf("EXIF"u8));
    }

    [AvaloniaFact]
    public void ACutOutStaysACutOut_AndAPhotoGetsRoundCorners()
    {
        using var cutOut = Kept(Encode(400, 400, SKEncodedImageFormat.Png, SKColors.Transparent, SKColors.Blue));
        Assert.Equal(0, cutOut.GetPixel(100, 100).Alpha);
        Assert.Equal(255, cutOut.GetPixel(399, 399).Alpha);

        using var photo = Kept(Encode(400, 400, SKEncodedImageFormat.Png, SKColors.Red, SKColors.Blue));
        Assert.Equal(0, photo.GetPixel(0, 0).Alpha);
        Assert.Equal(255, photo.GetPixel(200, 200).Alpha);
    }

    [AvaloniaFact]
    public void FilesThatArentPictures_AreTurnedAwayWithAReason()
    {
        const string unreadable = "Samaat can't read that file. Choose a JPG, PNG or WebP picture.";
        Assert.Equal(unreadable, Problem([]));
        Assert.Equal(unreadable, Problem([0x4D, 0x5A, 0x90]));
        Assert.Equal(unreadable, Problem("<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray()));
        Assert.Contains("HEIC", Problem([0, 0, 0, 24, .. "ftypheic"u8, 0, 0, 0, 0])!, StringComparison.Ordinal);
        Assert.Contains("30 MB", Problem(new byte[OwnPicture.LargestFile + 1])!, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void ASmallFileThatUnpacksToGigabytes_IsTurnedAwayUnread()
    {
        // A PNG's size stands in its header: claim 60,000 by 60,000
        var png = Encode(8, 8, SKEncodedImageFormat.Png, SKColors.Red, SKColors.Blue);
        byte[] header = [.. "IHDR"u8, 0, 0, 0xEA, 0x60, 0, 0, 0xEA, 0x60, .. png[24..29]];
        var crc = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(Crc32(header));
        byte[] bomb = [.. png[..12], .. header, .. BitConverter.GetBytes(crc), .. png[33..]];

        Assert.Equal("That picture has too many pixels. Choose a smaller one.", Problem(bomb));
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = uint.MaxValue;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }
}
