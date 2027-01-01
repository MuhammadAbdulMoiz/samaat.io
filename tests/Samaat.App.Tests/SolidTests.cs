using System.Numerics;
using System.Runtime.InteropServices;
using Samaat.Core.Profiles;
using Samaat.UI.Solids;
using SkiaSharp;

namespace Samaat.App.Tests;

/// <summary>The models in 3D: every one of them is there, and what the app builds and draws is what tools/pictures drew.</summary>
public class SolidTests
{
    private const int Size = 128;

    private static readonly string Devices = Path.Combine(AppContext.BaseDirectory, "devices");
    private static readonly DeviceProfileDb Db = DeviceProfileDb.Load(Devices);

    private static ShapeRecipe Read(string path)
    {
        using var text = new StreamReader(path);
        return ShapeRecipe.Read(text);
    }

    private static SolidPiece Piece(string id, string look, string piece) => new(Db.Profiles.Single(p => p.Id == id).Shape!, look, piece);

    private static (uint[] Pixels, int Width, int Height, int Left, int Top) Draw(ModelPainter painter, float degrees, int fine = 2)
    {
        var (width, height, left, top) = painter.Canvas(Size);
        var pixels = new uint[width * height];
        painter.Paint(pixels, Size, degrees, fine);
        return (pixels, width, height, left, top);
    }

    /// <summary>How far two pictures differ, 0 to 255, where either shows something. Both lie on mid grey.</summary>
    private static double Difference(Func<int, int, uint> a, Func<int, int, uint> b)
    {
        var (sum, count) = (0.0, 0);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var (p, q) = (a(x, y), b(x, y));
                if (p >> 24 == 0 && q >> 24 == 0)
                {
                    continue;
                }

                static double On(uint pixel, int shift) => ((pixel >> shift) & 255) + (128 * (1 - ((pixel >> 24) / 255.0)));
                sum += (Math.Abs(On(p, 0) - On(q, 0)) + Math.Abs(On(p, 8) - On(q, 8)) + Math.Abs(On(p, 16) - On(q, 16))) / 3;
                count++;
            }
        }

        return sum / count;
    }

    private static Func<int, int, uint> Frame((uint[] Pixels, int Width, int Height, int Left, int Top) drawn) =>
        (x, y) => drawn.Pixels[((y + drawn.Top) * drawn.Width) + x + drawn.Left];

    /// <summary>A name on a model: on its lines, beside them and far off, and a broken one is refused instead of read past its end.</summary>
    [Fact]
    public void Lettering_IsWhereItsLinesAre()
    {
        static ShapeRecipe Read(string ink) => ShapeRecipe.Read(new StringReader($"samaat-shape 1\nview bud 0 0 1\nstudio 2\ncells 100\n{ink}\nmaterials\n#ffffff plastic .4 0 0 0 0 0 0\npieces\nlook - 1 1\nleft 0/0\n"));
        // An L of lines 0.4 wide: down from (0, 4) to the corner at (0, 0), and on to (3, 0)
        var recipe = Read("ink .2 0 0 3 4 3 0 4 0 0 3 0");
        Assert.Equal((2, 100), (recipe.Studio, recipe.Cells));
        var field = new ShapeField(recipe.Steps, 0);
        var scratch = field.NewScratch();
        float At(float x, float z) => field.At(new Vector3(x, -7, z), scratch);
        Assert.Equal(-0.2f, At(0, 2), 0.03f);
        Assert.Equal(0.8f, At(1, 2), 0.03f);
        Assert.Equal(0, At(2, 0.2f), 0.03f);
        Assert.InRange(At(30, 2), 20, 30);

        Assert.Throws<FormatException>(() => Read("ink .2 0 0 3 4 9 0 4 0 0 3 0"));
        Assert.Throws<FormatException>(() => Read("ink .2 0 0 3 4"));
    }

    [Fact]
    public void EveryModel_HasAShape_WithEveryColourAndPieceOfItsPictures()
    {
        Assert.Equal([], Db.Profiles.Where(p => p.Shape is null).Select(p => p.Id));
        foreach (var p in Db.Profiles)
        {
            var recipe = Read(p.Shape!);
            Assert.Equal((p.Colours?.Skip(1).Select(c => c.Key) ?? []).Prepend("").Order(), recipe.Looks.Keys.Order());
            string[] pieces = p.PartImages is null ? [ShapeRecipe.Whole] : [ShapeRecipe.Left, ShapeRecipe.Case];
            Assert.All(recipe.Looks.Values, l => Assert.Equal(pieces.Order(), l.Pieces.Keys.Except([ShapeRecipe.Right]).Order()));
            Assert.True(p.PartImages is null || recipe.Stand is not null, p.Id);
            Assert.True(new FileInfo(p.Shape!).Length < 12_000, p.Id);
        }

        Assert.Equal(Db.Profiles.Count, Directory.GetFiles(Devices, "*.shape", SearchOption.AllDirectories).Length);
    }

    /// <summary>The distances come from tools/pictures/reference.py: one example of every kind of step.</summary>
    [Fact]
    public void Distances_AreThoseOfTheDrawingTool()
    {
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Data", "shapes.txt")).ToList();
        var (points, distances) = (lines.IndexOf("points"), lines.IndexOf("distances"));
        var recipe = ShapeRecipe.Read(new StringReader(string.Join('\n',
            ["samaat-shape 1", "view whole 0 0 1", .. lines[..points], "materials", "#808080 plastic .4 0 0 0 0 0 0", "pieces", "look - 1 1", "whole 0/0"])));
        static float[] Numbers(IEnumerable<string> words) => [.. words.Select(w => float.Parse(w, System.Globalization.CultureInfo.InvariantCulture))];
        var at = lines[(points + 1)..distances].Select(l => Numbers(l.Split(' '))).ToList();

        foreach (var line in lines[(distances + 1)..])
        {
            var words = line.Split(' ');
            var step = int.Parse(words[0][1..], System.Globalization.CultureInfo.InvariantCulture);
            var field = new ShapeField(recipe.Steps, step);
            var found = new float[at.Count];
            field.Evaluate([.. at.Select(p => p[0])], [.. at.Select(p => p[1])], [.. at.Select(p => p[2])], found, field.NewScratch());
            Assert.All(found.Zip(Numbers(words.Skip(1))), d => Assert.True(Math.Abs(d.First - d.Second) < 0.02, $"{lines[step]}: {d.First}, not {d.Second}"));
        }

        var kinds = recipe.Steps.Select(s => s.Kind).ToHashSet();
        Assert.Equal([], Enum.GetValues<ShapeKind>().Where(k => !kinds.Contains(k)));
    }

    /// <summary>From the front the model looks like its picture, so nothing jumps when one takes the other's place.</summary>
    [Theory]
    [InlineData("audionic.paradox-e", "", ShapeRecipe.Left)]
    [InlineData("audionic.paradox-e", "", ShapeRecipe.Right)]
    [InlineData("audionic.paradox-e", "", ShapeRecipe.Case)]
    [InlineData("audionic.paradox-e", "", ShapeRecipe.Whole)]
    [InlineData("bose.qc-headphones", "white-smoke", ShapeRecipe.Whole)]
    [InlineData("nothing.ear-3", "", ShapeRecipe.Left)] // see-through: the app's glass doesn't bend what is behind it
    public void FromTheFront_ItIsItsPicture_AndTurnedItIsNot(string id, string look, string piece)
    {
        var profile = Db.Profiles.Single(p => p.Id == id);
        var (image, parts) = look.Length == 0 ? (profile.Image!, profile.PartImages) : profile.Colours!.Where(c => c.Key == look).Select(c => (c.Image, c.PartImages)).Single();
        var file = piece switch { ShapeRecipe.Left => parts!.Left, ShapeRecipe.Right => parts!.Right, ShapeRecipe.Case => parts!.Case, _ => image };
        using var picture = SKBitmap.Decode(file).Resize(new SKImageInfo(Size, Size, SKColorType.Bgra8888, SKAlphaType.Premul), SKFilterQuality.High);
        var still = MemoryMarshal.Cast<byte, uint>(picture.GetPixelSpan()).ToArray();

        var painter = Piece(id, look, piece).Build()!;
        var front = Frame(Draw(painter, 0));
        var same = Difference(front, (x, y) => still[(y * Size) + x]);
        Assert.True(same < (id == "nothing.ear-3" ? 22 : 16), $"{same:0.0} off its picture");
        Assert.True(Difference(front, Frame(Draw(painter, 90))) > 1.5 * same);
        Assert.True(Difference(front, Frame(Draw(painter, 360))) < 1); // all the way round is the front again
    }

    /// <summary>While it moves it's drawn from fewer triangles. Nobody should see that when it stops. (Of the 5, up to 2 are fewer samples, most of it in a grille.)</summary>
    [Theory]
    [InlineData("audionic.paradox-e", "", ShapeRecipe.Left)]
    [InlineData("audionic.paradox-e", "", ShapeRecipe.Case)]
    [InlineData("zero-lifestyle.quantum-zbuds", "", ShapeRecipe.Left)]
    [InlineData("zero-lifestyle.quantum-zbuds", "", ShapeRecipe.Case)]
    [InlineData("bose.qc-headphones", "white-smoke", ShapeRecipe.Whole)]
    [InlineData("nothing.ear-3", "", ShapeRecipe.Left)] // see-through
    public void Moving_ItLooksLikeTheStillOne(string id, string look, string piece)
    {
        var painter = Piece(id, look, piece).Build()!;
        foreach (var angle in new[] { 0, 40, 130, 250 })
        {
            var off = Difference(Frame(Draw(painter, angle)), Frame(Draw(painter, angle, 3)));
            Assert.True(off < 5, $"{off:0.0} off at {angle} degrees");
        }
    }

    /// <summary>What a slow phone has to work out for every drawing: a third of the corners or less, and nothing of the shape gone.
    /// A model with small works behind clear plastic keeps more of them, or they would be gone: less than half.</summary>
    [Theory]
    [InlineData("nothing.ear-stick", 3)]
    [InlineData("nothing.ear-3", 2)]
    public void Simpler_ItHasFarFewerCorners_InTheSamePlace(string model, int fewer)
    {
        var recipe = Read(Db.Profiles.Single(p => p.Id == model).Shape!);
        var mesh = ShapeMesh.Build(recipe, recipe.Looks[""].Pieces[ShapeRecipe.Left], 72)!;
        var cell = mesh.Size / 72;

        var simpler = mesh.Simpler(cell);

        Assert.True(simpler.Points.Length * fewer < mesh.Points.Length, $"{simpler.Points.Length} of {mesh.Points.Length}");
        Assert.InRange(simpler.Size, mesh.Size - cell, mesh.Size);
        Assert.Equal(mesh.PartOf.Distinct(), simpler.PartOf.Distinct());
        Assert.Equal(mesh.PartOf[mesh.ClearFrom..].Distinct(), simpler.PartOf[simpler.ClearFrom..].Distinct()); // clear parts still come last
        Assert.All(simpler.Normals, n => Assert.InRange(n.Length(), 0.999f, 1.001f));
    }

    /// <summary>However it's turned, nothing of it is cut off at the edge of its canvas.</summary>
    [Fact]
    public void AllTheWayRound_ItStaysOnItsCanvas()
    {
        var painter = Piece("audionic.paradox-e", "", ShapeRecipe.Left).Build()!;
        for (var angle = 0; angle < 360; angle += 30)
        {
            var (pixels, width, height, _, _) = Draw(painter, angle);
            Assert.Contains(pixels, p => p >> 24 == 255);
            Assert.All(Enumerable.Range(0, width), x => Assert.Equal((0u, 0u), (pixels[x], pixels[((height - 1) * width) + x])));
            Assert.All(Enumerable.Range(0, height), y => Assert.Equal((0u, 0u), (pixels[y * width], pixels[(y * width) + width - 1])));
        }
    }

    [Fact]
    public void ItsSurface_FacesOutwards()
    {
        var recipe = Read(Db.Profiles.Single(p => p.Id == "audionic.paradox-e").Shape!);
        var mesh = ShapeMesh.Build(recipe, recipe.Looks[""].Pieces[ShapeRecipe.Case], 48)!;
        foreach (var m in new[] { mesh, mesh.Mirrored() })
        {
            var inwards = Enumerable.Range(0, m.PartOf.Length).Count(t =>
            {
                var (a, b, c) = (m.Corners[3 * t], m.Corners[(3 * t) + 1], m.Corners[(3 * t) + 2]);
                return Vector3.Dot(Vector3.Cross(m.Points[b] - m.Points[a], m.Points[c] - m.Points[a]), m.Normals[a] + m.Normals[b] + m.Normals[c]) < 0;
            });
            Assert.True(inwards < m.PartOf.Length * 0.005, $"{inwards} of {m.PartOf.Length}");
        }
    }

    /// <summary>A file that someone changed, or that is gone, leaves the picture where it is.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("samaat-shape 2\n")]
    [InlineData("samaat-shape 1\nview whole 0 0 1\nsphere 0 0 0\n")]
    [InlineData("samaat-shape 1\nview whole 0 0 1\nunion #0\n")]
    [InlineData("samaat-shape 1\nview whole 0 0 1\nsphere 0 0 0 NaN\n")]
    [InlineData("samaat-shape 1\nview whole 0 0 1\nsphere 0 0 0 5\nmaterials\n#808080 plastic .4 0 0 0 0 0 0\npieces\nlook - 1 1\nwhole 1/0\n")]
    [InlineData("samaat-shape 1\nview whole 0 0 1\nsphere 0 0 0 5\nmaterials\n#808080 plastic .4 0 0 0 0 0 0\npieces\nlook - 1 1\nwhole 0/0\nwhole 0/0\n")]
    [InlineData("samaat-shape 1\nview whole 0 0 1\nsphere 0 0 0 5\nmaterials\n#808080 plastic .4 0 0 0 0 0 0\npieces\nlook - 1 1\nwhole 0/0\n", true)]
    public void ABrokenFile_BuildsNothing(string? text, bool good = false)
    {
        var path = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N") + ".shape");
        try
        {
            if (text is not null)
            {
                File.WriteAllText(path, text);
            }

            Assert.Equal(good, new SolidPiece(path, "", ShapeRecipe.Whole).Build() is not null);
            Assert.Null(new SolidPiece(path, "no-such-colour", ShapeRecipe.Whole).Build());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task APiece_IsBuiltOnce()
    {
        var first = await Piece("audionic.paradox-e", "", ShapeRecipe.Left).PainterAsync();
        Assert.NotNull(first);
        Assert.Same(first, await Piece("audionic.paradox-e", "", ShapeRecipe.Left).PainterAsync());
    }
}
