using System.Globalization;
using System.Numerics;

namespace Samaat.UI.Solids;

/// <summary>What the surface of a part is made of, as tools/pictures/shapes.py says it.</summary>
public enum Skin { Plastic, Metal, Rubber, Leather, Fabric, Mesh, Spun }

/// <summary>One way to make a shape. The names are those of tools/pictures/sdf.py, which explains each.</summary>
public enum ShapeKind
{
    Ellipsoid, Sphere, Box, Superbox, Slab2, Plate, Capsule, Cylinder, Torus, Path, Half, Dome, Strap, Earcup, Ink,
    Union, Blend, Both, Cut, Soft_cut, Soft_both, Grow, Shell, Outside, Ribs,
    Move, Turn, Flip, Squash,
}

/// <summary>A step of a recipe: numbers, and the earlier steps it works on.</summary>
public sealed record ShapeStep(ShapeKind Kind, float[] Numbers, int[] Of);

/// <summary>Paint and finish of a part; the colour is linear light.</summary>
public sealed record ShapeMaterial(Vector3 Color, Skin Skin, float Rough, float Metal, float Coat, float Soft, float Clear, float Grain, float Glow, Vector3 HoleAxis);

/// <summary>
/// A shape and what it's made of. <paramref name="Painted"/> are the places on its surface that are something else, such as
/// a face plate or a slot. A later one covers an earlier one.
/// </summary>
public sealed record ShapePart(int Step, int Material, IReadOnlyList<PaintedPlace> Painted)
{
    /// <summary>More than this no part has.</summary>
    public const int MostPainted = 4;
}

/// <summary>A shape that holds a place on a part, the material there, and whether it's a piece of its own that is let in, with a fine gap around it.</summary>
public readonly record struct PaintedPlace(int Step, int Material, bool LetIn);

/// <summary>From where a piece is seen when it faces the front, and how much of the picture it fills.</summary>
public readonly record struct ShapeView(float Yaw, float Pitch, float Fill);

/// <summary>One colour of a model: its pieces, and how light the buds and the case are (0 to 1), which sets the lamps.</summary>
public sealed record ShapeLook(float Light, float CaseLight, IReadOnlyDictionary<string, ShapePart[]> Pieces);

/// <summary>
/// How a model is made, read from its `.shape` file (written by tools/pictures/recipes.py): steps that make shapes,
/// materials, and the pieces of every colour. A few kilobytes that hold the model from every side.
/// </summary>
public sealed class ShapeRecipe
{
    public const string Whole = "whole", Left = "left", Right = "right", Case = "case";

    private const int MostLines = 4000, MostNumbers = 1200; // a file can be broken; it must not take the memory

    private ShapeRecipe(ShapeStep[] steps, ShapeMaterial[] materials, Dictionary<string, ShapeLook> looks, Dictionary<string, ShapeView> views, float[]? stand, float? seat)
        => (Steps, Materials, Looks, Views, Stand, Seat) = (steps, materials, looks, views, stand, seat);

    public IReadOnlyList<ShapeStep> Steps { get; }

    public IReadOnlyList<ShapeMaterial> Materials { get; }

    /// <summary>By the colour's key; the model's first colour is "".</summary>
    public IReadOnlyDictionary<string, ShapeLook> Looks { get; }

    /// <summary>"bud", "case" and "whole".</summary>
    public IReadOnlyDictionary<string, ShapeView> Views { get; }

    /// <summary>Where a bud stands out of its open case: aside, back, up, and how far it leans and turns; null without a case.</summary>
    public IReadOnlyList<float>? Stand { get; }

    /// <summary>Which studio it's drawn in (<see cref="StudioLight"/>), and how finely it's cut: its longest side in this many cells.</summary>
    public int Studio { get; private init; } = 1;

    public int Cells { get; private init; } = 72;

    /// <summary>How high a bud sits in the open case, or null for a case that hides what is in it.</summary>
    public float? Seat { get; }

    /// <summary>Reads a recipe; throws <see cref="FormatException"/> when it isn't one.</summary>
    public static ShapeRecipe Read(TextReader file)
    {
        var steps = new List<ShapeStep>();
        var materials = new List<ShapeMaterial>();
        var looks = new Dictionary<string, ShapeLook>();
        var views = new Dictionary<string, ShapeView>();
        float[]? stand = null;
        float? seat = null;
        var (studio, cells) = (1, 72);
        Dictionary<string, ShapePart[]>? pieces = null;
        if (file.ReadLine() != "samaat-shape 1")
        {
            throw new FormatException("Not a shape file of a version this app reads");
        }

        var part = 0;
        for (var count = 0; file.ReadLine() is { } line; count++)
        {
            var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (count > MostLines || words.Length > MostNumbers)
            {
                throw new FormatException("The shape file is too long");
            }

            switch (words)
            {
                case []:
                    break;
                case ["materials"]:
                    part = 1;
                    break;
                case ["pieces"]:
                    part = 2;
                    break;
                case ["view", var name, ..] when part == 0:
                    var v = Numbers(words, 2, 3);
                    views[name] = new ShapeView(v[0], v[1], v[2]);
                    break;
                case ["stand", ..] when part == 0:
                    stand = Numbers(words, 1, 5);
                    break;
                case ["seat", ..] when part == 0:
                    seat = Numbers(words, 1, 1)[0];
                    break;
                case ["studio", ..] when part == 0:
                    studio = (int)Math.Clamp(Numbers(words, 1, 1)[0], 1, 3);
                    break;
                case ["cells", ..] when part == 0:
                    cells = (int)Math.Clamp(Numbers(words, 1, 1)[0], 24, 128);
                    break;
                case ["look", var name, ..]:
                    var light = Numbers(words, 2, 2);
                    looks[name == "-" ? "" : name] = new ShapeLook(light[0], light[1], pieces = []);
                    break;
                default:
                    if (part == 0)
                    {
                        steps.Add(Step(words, steps.Count));
                    }
                    else if (part == 1)
                    {
                        materials.Add(Material(words));
                    }
                    else
                    {
                        (pieces ?? throw new FormatException("A piece without its colour")).Add(words[0], [.. words.Skip(1).Select(w => Part(w, steps.Count, materials.Count))]);
                    }

                    break;
            }
        }

        return looks.ContainsKey("") && views.Count > 0
            ? new ShapeRecipe([.. steps], [.. materials], looks, views, stand, seat) { Studio = studio, Cells = cells }
            : throw new FormatException("The shape file has no pieces");
    }

    private static float[] Numbers(string[] words, int from, int atLeast)
    {
        var numbers = words.Skip(from).TakeWhile(w => w[0] != '#').Select(Number).ToArray();
        return numbers.Length >= atLeast ? numbers : throw new FormatException($"\"{words[0]}\" needs {atLeast} numbers");
    }

    private static float Number(string word) =>
        float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && float.IsFinite(n) && Math.Abs(n) < 10_000
            ? n
            : throw new FormatException($"\"{word}\" is not a number");

    private static ShapeStep Step(string[] words, int before)
    {
        if (!Enum.TryParse<ShapeKind>(words[0], ignoreCase: true, out var kind) || char.IsDigit(words[0][0]))
        {
            throw new FormatException($"Unknown shape \"{words[0]}\"");
        }

        var numbers = Numbers(words, 1, 0);
        if (kind == ShapeKind.Path && numbers is [>= 2 and var points, ..] && numbers.Length == 2 + (3 * (int)points))
        {
            numbers = [.. numbers[..^1], .. Enumerable.Repeat(numbers[^1], (int)points)]; // the same radius all along
        }

        var of = words.Skip(1 + Array.FindIndex([.. words, "#"], w => w[0] == '#') - 1).Select(w => w[0] == '#' && int.TryParse(w.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var i) && i < before
            ? i
            : throw new FormatException($"\"{w}\" is not an earlier step")).ToArray();
        var (needs, shapes) = kind switch
        {
            ShapeKind.Ellipsoid or ShapeKind.Plate or ShapeKind.Torus => (kind is ShapeKind.Ellipsoid ? 6 : kind is ShapeKind.Plate ? 9 : 8, 0),
            ShapeKind.Sphere or ShapeKind.Half => (4, 0),
            ShapeKind.Box or ShapeKind.Superbox => (7, 0),
            ShapeKind.Slab2 => (9, 0),
            ShapeKind.Capsule or ShapeKind.Cylinder or ShapeKind.Dome or ShapeKind.Earcup => (8, 0),
            ShapeKind.Path => (numbers is [>= 2 and var n, ..] ? 1 + (4 * (int)n) : int.MaxValue, 0),
            ShapeKind.Strap => (numbers is [>= 2 and var n, ..] ? 3 + (3 * (int)n) : int.MaxValue, 0),
            ShapeKind.Ink => (InkIsWhole(numbers) ? 5 : int.MaxValue, 0),
            ShapeKind.Union or ShapeKind.Both or ShapeKind.Cut => (0, 1),
            ShapeKind.Blend or ShapeKind.Grow or ShapeKind.Shell or ShapeKind.Outside or ShapeKind.Squash => (1, 1),
            ShapeKind.Soft_cut or ShapeKind.Soft_both => (1, 2),
            ShapeKind.Ribs => (9, 1),
            ShapeKind.Move => (3, 1),
            ShapeKind.Turn => (7, 1),
            _ => (0, 1), // Flip
        };
        return numbers.Length >= needs && of.Length >= shapes ? new ShapeStep(kind, numbers, of) : throw new FormatException($"\"{words[0]}\" says too little");
    }

    /// <summary>Half a line's width, the box around all lines (4), then every line: how many points, and x and z of each.</summary>
    private static bool InkIsWhole(float[] numbers)
    {
        var at = 5;
        while (at < numbers.Length && numbers[at] >= 2 && at + 1 + (2 * (int)numbers[at]) is var next && next <= numbers.Length)
        {
            at = next;
        }

        return at > 5 && at == numbers.Length;
    }

    private static ShapePart Part(string word, int steps, int materials)
    {
        var letIn = word.Where(c => c is '+' or '~').Select(c => c == '+').ToList();
        var all = Array.ConvertAll(word.Split('+', '~'), w =>
            w.Split('/') is [var a, var b] && int.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out var step) && step < steps
            && int.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out var material) && material < materials
                ? (step, material)
                : throw new FormatException($"\"{word}\" is not a part"));
        return all.Length <= 1 + ShapePart.MostPainted ? new ShapePart(all[0].step, all[0].material, [.. all.Skip(1).Select((p, i) => new PaintedPlace(p.step, p.material, letIn[i]))]) : throw new FormatException("Too much is painted on one part");
    }

    private static ShapeMaterial Material(string[] words)
    {
        if (words.Length < 9 || words[0].Length != 7 || !Enum.TryParse<Skin>(words[1], ignoreCase: true, out var skin)
            || !int.TryParse(words[0].AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            throw new FormatException($"\"{words[0]}\" is not a material");
        }

        static float Linear(int c) => c / 255f is var v && v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
        var n = Numbers(words, 2, 7);
        return new ShapeMaterial(new(Linear(rgb >> 16), Linear((rgb >> 8) & 255), Linear(rgb & 255)), skin, n[0], n[1], n[2], n[3], n[4], n[5], n[6],
            n.Length >= 10 ? new Vector3(n[7], n[8], n[9]) : Vector3.UnitZ);
    }
}
