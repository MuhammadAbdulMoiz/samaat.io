using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Samaat.UI.Controls;

namespace Samaat.App.Tests;

/// <summary>The lit stage: whatever colour the earbuds bring, what is written on it stays readable.</summary>
public class StageTests
{
    private static double Contrast(Color over, Color under)
    {
        static double Mix(byte o, byte u, byte a) => ((o * a) + (u * (255 - a))) / 255.0;
        var shown = Color.FromRgb((byte)Mix(over.R, under.R, over.A), (byte)Mix(over.G, under.G, over.A), (byte)Mix(over.B, under.B, over.A));
        var (l1, l2) = (StageTone.Luminance(shown), StageTone.Luminance(under));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static Color Token(string key, bool dark) =>
        Application.Current!.TryGetResource("Samaat.Stage." + key, dark ? ThemeVariant.Dark : ThemeVariant.Light, out var found) && found is ISolidColorBrush brush
            ? brush.Color
            : throw new KeyNotFoundException(key);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatIsWrittenOnTheStage_StaysReadable_InEveryColour(bool dark)
    {
        for (var hue = 0; hue < 360; hue += 15)
        {
            foreach (var light in new[] { 0, 0.5, 1 })
            {
                var stage = StageTone.For(new HslColor(1, hue, 0.9, 0.5).ToRgb(), dark, light);
                foreach (var ground in new[] { stage.Top, stage.Wall, stage.Halo, stage.Floor, stage.Pool, stage.Front })
                {
                    Assert.True(Contrast(Token("Ink", dark), ground) >= 4.5, $"ink, hue {hue}, light {light}: {Contrast(Token("Ink", dark), ground):0.00}");
                    Assert.True(Contrast(Token("Soft", dark), ground) >= 4.5, $"soft, hue {hue}, light {light}: {Contrast(Token("Soft", dark), ground):0.00}");
                    // Low and critical levels are big numbers (24 px bold and up), which need 3:1.
                    Assert.True(Contrast(Token("Warn", dark), ground) >= 3, $"warn, hue {hue}, light {light}: {Contrast(Token("Warn", dark), ground):0.00}");
                    Assert.True(Contrast(Token("Critical", dark), ground) >= 3, $"critical, hue {hue}, light {light}: {Contrast(Token("Critical", dark), ground):0.00}");
                }

                // Warnings in small type stand on the wall, beside the light.
                Assert.True(Contrast(Token("Warn", dark), stage.Wall) >= 4.5);
                Assert.True(Contrast(Token("Critical", dark), stage.Wall) >= 4.5);
            }
        }
    }

    private static Bitmap Picture(Func<int, int, Color> paint, int size = 40)
    {
        using var picture = new WriteableBitmap(new PixelSize(size, size), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using (var pixels = picture.Lock())
        {
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    Marshal.WriteInt32(pixels.Address, (y * pixels.RowBytes) + (x * 4), unchecked((int)paint(x, y).ToUInt32()));
                }
            }

        }

        // Read back from a file, as the real pictures are.
        using var file = new MemoryStream();
        picture.Save(file);
        file.Position = 0;
        return new Bitmap(file);
    }

    [AvaloniaFact]
    public void TheLight_TakesTheEarbudsColour_AndStaysGreyForGreyOnes()
    {
        // Mostly black, with an orange inside: the orange is what people know them by.
        var orange = StageTone.Of(Picture((x, _) => x < 10 ? Color.FromRgb(240, 130, 20) : Color.FromRgb(20, 20, 22)));
        Assert.InRange(orange.ToHsl().H, 15, 45);

        Assert.Equal(StageTone.Neutral, StageTone.Of(Picture((_, _) => Color.FromRgb(230, 230, 230))));
        Assert.Equal(StageTone.Neutral, StageTone.Of(Picture((_, _) => Colors.Transparent)));
        Assert.Equal(StageTone.Neutral, StageTone.Of(null));
    }

    [AvaloniaFact]
    public void ALeaningEarbud_StandsWithItsFootInTheMiddle()
    {
        var foot = Picture((x, y) => x >= y && x < y + 8 ? Colors.Black : Colors.Transparent); // leans from top left to bottom right
        var (from, to) = StandingImage.GroundOf(foot);
        Assert.InRange((from + to) / 2, 0.8, 1);

        var piece = new StandingImage { Source = foot, Width = 100, Height = 100, Overhang = 200 };
        var place = new Panel { Width = 200, Height = 100, Children = { piece } };
        place.Measure(new Size(200, 100));
        place.Arrange(new Rect(0, 0, 200, 100));
        Assert.Equal(100, piece.Bounds.X + (100 * (from + to) / 2), 0.5);
    }

    [Fact]
    public void TheRingCloses_OnlyWhenSoundIsHeldBack()
    {
        double Closed(Core.NoiseControl.NoiseMode? mode) => LitStage.Shield(Core.NoiseControl.NoiseControlPresentation.OutsideSound(mode));
        Assert.Equal(1, Closed(Core.NoiseControl.NoiseMode.NoiseCancelling));
        Assert.InRange(Closed(Core.NoiseControl.NoiseMode.Adaptive), 0.2, 0.8);
        Assert.Equal(0, Closed(Core.NoiseControl.NoiseMode.Off));
        Assert.Equal(0, Closed(Core.NoiseControl.NoiseMode.Transparency));
        Assert.Equal(0, Closed(null));
    }

    private static Viewbox Key(double width) => new() { StretchDirection = StretchDirection.DownOnly, Child = new Border { Width = width, Height = 20 } };

    [AvaloniaTheory]
    [InlineData(400)]
    [InlineData(150)]
    public void KeysInARow_FillIt_AndKeepTheirOrder(double width)
    {
        var row = new KeyRow { Children = { Key(90), Key(60), Key(30) } };
        row.Measure(new Size(width, 50));
        row.Arrange(new Rect(0, 0, width, 50));

        Assert.True(row.DesiredSize.Width <= width);
        Assert.Equal(row.Children.OrderBy(k => k.Bounds.X), row.Children);
        Assert.True(row.Children[^1].Bounds.Right <= width + 0.5);
    }

    [AvaloniaFact]
    public void TwoThings_ShareALine_UntilTheSecondNoLongerFits()
    {
        var (first, second) = (new Border { Width = 120, Height = 20 }, new Border { Width = 80, Height = 40 });
        var row = new SideBySide { Children = { first, second } };
        void Lay(double width)
        {
            row.Measure(new Size(width, double.PositiveInfinity));
            row.Arrange(new Rect(0, 0, width, row.DesiredSize.Height));
        }

        Lay(300);
        Assert.Equal(220, second.Bounds.X);
        Assert.Equal(40, row.DesiredSize.Height);

        Lay(200);
        Assert.Equal(0, second.Bounds.X);
        Assert.True(second.Bounds.Y >= first.Bounds.Bottom);

        second.IsVisible = false;
        Lay(200);
        Assert.Equal(20, row.DesiredSize.Height);
    }

    [AvaloniaFact]
    public void TheBigNumber_ShowsNumbersAndDashes()
    {
        var figure = new LevelFigure { Figure = "81" };
        Assert.Equal("81", figure.Text);
        figure.Figure = "–";
        Assert.Equal("–", figure.Text);
        figure.Figure = "7";
        Assert.Equal("7", figure.Text);
    }
}
