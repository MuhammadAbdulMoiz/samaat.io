using System.Numerics;

namespace Samaat.UI.Solids;

/// <summary>
/// One piece of a model in one colour: which `.shape` file, the colour's key ("" for the first) and the piece's name
/// (<see cref="ShapeRecipe.Left"/>, Right, Case or Whole).
/// </summary>
public sealed record SolidPiece(string File, string Look, string Piece)
{
    /// <summary>How finely a piece is cut: its longest side in this many cells.</summary>
    private const int Cells = 72;

    /// <summary>The pieces of this device and the one before it, so going back and forth builds nothing twice.</summary>
    private const int Kept = 6;

    private static readonly Lock Gate = new();
    private static readonly LinkedList<(SolidPiece Piece, Task<ModelPainter?> Painter)> Ready = new();

    /// <summary>What draws this piece. It's built behind the page, in about a second; null when the file can't be used.</summary>
    public Task<ModelPainter?> PainterAsync()
    {
        lock (Gate)
        {
            for (var node = Ready.First; node is not null; node = node.Next)
            {
                if (node.Value.Piece == this)
                {
                    Ready.Remove(node);
                    Ready.AddFirst(node);
                    return node.Value.Painter;
                }
            }

            var painter = Task.Run(Build);
            Ready.AddFirst((this, painter));
            while (Ready.Count > Kept)
            {
                Ready.RemoveLast();
            }

            return painter;
        }
    }

    /// <summary>Builds the piece now, on the caller's thread.</summary>
    public ModelPainter? Build()
    {
        try
        {
            using var file = System.IO.File.OpenRead(File);
            if (file.Length > 1_000_000)
            {
                return null; // the largest of ours has a few kilobytes
            }

            using var text = new StreamReader(file);
            return Build(ShapeRecipe.Read(text));
        }
        catch (Exception) // a file someone changed can fail in any way: it's only ever a nicer view of the picture that's there
        {
            return null;
        }
    }

    private ModelPainter? Build(ShapeRecipe recipe)
    {
        if (!recipe.Looks.TryGetValue(Look, out var look))
        {
            return null;
        }

        ShapeMesh? Made(string piece) => look.Pieces.TryGetValue(piece, out var parts) ? ShapeMesh.Build(recipe, parts, Cells) : null;
        // A right bud has a line of its own only when something on it differs
        ShapeMesh? RightBud(ShapeMesh? left) => (Made(ShapeRecipe.Right) ?? left)?.Mirrored();
        var alone = look.Pieces.ContainsKey(ShapeRecipe.Whole);
        var (mesh, view, light) = Piece switch
        {
            ShapeRecipe.Left => (Made(ShapeRecipe.Left), "bud", look.Light),
            ShapeRecipe.Right => (RightBud(look.Pieces.ContainsKey(ShapeRecipe.Right) ? null : Made(ShapeRecipe.Left)), "bud", look.Light),
            ShapeRecipe.Case => (Made(ShapeRecipe.Case), "case", look.CaseLight),
            ShapeRecipe.Whole when alone => (Made(ShapeRecipe.Whole), "whole", look.Light),
            ShapeRecipe.Whole => (OutOfTheCase(), "whole", (look.Light + look.CaseLight) / 2),
            _ => (null, "", 0f),
        };
        if (mesh is null || !recipe.Views.TryGetValue(view, out var seen))
        {
            return null;
        }

        // The right bud is seen from the other side
        return new ModelPainter(mesh, recipe.Materials, light, Piece == ShapeRecipe.Right ? seen with { Yaw = -seen.Yaw } : seen);

        ShapeMesh? OutOfTheCase()
        {
            if (Made(ShapeRecipe.Case) is not { } box || Made(ShapeRecipe.Left) is not { } left || recipe.Stand is not [var aside, var back, var up, var lean, var turn, ..])
            {
                return null;
            }

            Matrix4x4 Stands(int side) => Matrix4x4.CreateRotationZ(side * turn * MathF.PI / 180) * Matrix4x4.CreateRotationY(side * lean * MathF.PI / 180)
                * Matrix4x4.CreateTranslation(side * aside, back, up);
            return ShapeMesh.Together((box, Matrix4x4.Identity), (left, Stands(-1)), (RightBud(left)!, Stands(1)));
        }
    }
}
