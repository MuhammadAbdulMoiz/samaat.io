using System.Numerics;

namespace Samaat.UI.Solids;

/// <summary>The buds that sit in a case.</summary>
[Flags]
public enum HeldBuds { None = 0, Left = 1, Right = 2, Both = Left | Right }

/// <summary>
/// One piece of a model in one colour: which `.shape` file, the colour's key ("" for the first) and the piece's name
/// (<see cref="ShapeRecipe.Left"/>, Right, Case or Whole). A case can hold buds.
/// </summary>
public sealed record SolidPiece(string File, string Look, string Piece, HeldBuds Holds = HeldBuds.None)
{
    /// <summary>How finely a piece is cut: its longest side in this many cells.</summary>
    private const int Cells = 72;

    /// <summary>The pieces of this device and the one before it, so going back and forth builds nothing twice.</summary>
    private const int Kept = 8;

    private static readonly Recent<SolidPiece, ModelPainter> Painters = new(Kept);
    private static readonly Recent<(string File, string Look, string Piece), Part> Parts = new(Kept);

    private sealed record Part(ShapeRecipe Recipe, ShapeLook Look, ShapeMesh Mesh);

    /// <summary>
    /// What draws this piece. It's built behind the page, in about a second; null when the file can't be used. Once nobody
    /// waits for it any more (every <paramref name="wanted"/> is cancelled) the work stops, and the answer is null too:
    /// otherwise someone who looks through ten models waits for all ten of them before the last one shows.
    /// </summary>
    public Task<ModelPainter?> PainterAsync(CancellationToken wanted = default) => Painters.Get(this, Build, wanted, behind: true);

    /// <summary>It's built already, so it can be on show at once.</summary>
    public bool IsReady => Painters.Has(this);

    /// <summary>Builds the piece now, on the caller's thread; its parts are kept for the next one that needs them.</summary>
    public ModelPainter? Build(CancellationToken cancel = default)
    {
        if (Piece == ShapeRecipe.Whole)
        {
            return Load(ShapeRecipe.Whole, cancel) is { } whole
                ? Painter(whole, whole.Mesh, "whole", whole.Look.Light)
                : Load(ShapeRecipe.Case, cancel) is { Recipe.Stand: [_, _, var up, ..] } box && WithBuds(box, HeldBuds.Both, up, cancel) is { } open
                    ? Painter(box, open, "whole", (box.Look.Light + box.Look.CaseLight) / 2)
                    : null;
        }

        if (Load(Piece, cancel) is not { } part)
        {
            return null;
        }

        return Piece != ShapeRecipe.Case ? Painter(part, part.Mesh, "bud", part.Look.Light)
            : Holds != HeldBuds.None && part.Recipe.Seat is { } seat && WithBuds(part, Holds, seat, cancel) is { } full ? Painter(part, full, "case", part.Look.CaseLight, part.Mesh)
            : Painter(part, part.Mesh, "case", part.Look.CaseLight);
    }

    private ModelPainter? Painter(Part part, ShapeMesh mesh, string view, float light, ShapeMesh? framed = null) =>
        !part.Recipe.Views.TryGetValue(view, out var seen) ? null
            // The right bud is seen from the other side
            : new ModelPainter(mesh, part.Recipe.Materials, light, Piece == ShapeRecipe.Right ? seen with { Yaw = -seen.Yaw } : seen, framed);

    /// <summary>The case with buds in it, each at the same place, <paramref name="up"/> high.</summary>
    private ShapeMesh? WithBuds(Part box, HeldBuds buds, float up, CancellationToken cancel)
    {
        if (box.Recipe.Stand is not [var aside, var back, _, var lean, var turn, ..])
        {
            return null;
        }

        Matrix4x4 Stands(int side) => Matrix4x4.CreateRotationZ(side * turn * MathF.PI / 180) * Matrix4x4.CreateRotationY(side * lean * MathF.PI / 180)
            * Matrix4x4.CreateTranslation(side * aside, back, up);
        List<(ShapeMesh, Matrix4x4)> pieces = [(box.Mesh, Matrix4x4.Identity)];
        foreach (var (bud, name, side) in new[] { (HeldBuds.Left, ShapeRecipe.Left, -1), (HeldBuds.Right, ShapeRecipe.Right, 1) })
        {
            if (buds.HasFlag(bud))
            {
                if (Load(name, cancel) is not { } part)
                {
                    return null;
                }

                pieces.Add((part.Mesh, Stands(side)));
            }
        }

        return ShapeMesh.Together([.. pieces]);
    }

    private Part? Load(string piece, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var part = Parts.Get((File, Look, piece), stop => Make(piece, stop), cancel, behind: false).GetAwaiter().GetResult();
        cancel.ThrowIfCancellationRequested(); // what comes next, the painter, takes a while as well
        return part;
    }

    private Part? Make(string piece, CancellationToken cancel)
    {
        try
        {
            using var file = System.IO.File.OpenRead(File);
            if (file.Length > 1_000_000)
            {
                return null; // the largest of ours has a few kilobytes
            }

            using var text = new StreamReader(file);
            var recipe = ShapeRecipe.Read(text);
            if (!recipe.Looks.TryGetValue(Look, out var look))
            {
                return null;
            }

            // A right bud has a line of its own only when something on it differs
            var (from, mirrored) = piece == ShapeRecipe.Right ? (look.Pieces.ContainsKey(piece) ? piece : ShapeRecipe.Left, true) : (piece, false);
            return look.Pieces.TryGetValue(from, out var parts) && ShapeMesh.Build(recipe, parts, Cells, cancel) is { } mesh
                ? new Part(recipe, look, mirrored ? mesh.Mirrored() : mesh)
                : null;
        }
        catch (Exception e) when (e is not OperationCanceledException) // a file someone changed can fail in any way: it's only ever a nicer view of the picture that's there
        {
            return null;
        }
    }

    /// <summary>The last few things made, each once however many ask for it, and only while someone still wants it.</summary>
    private sealed class Recent<TKey, TValue>(int most)
        where TKey : notnull
        where TValue : class
    {
        private readonly Lock _gate = new();
        private readonly LinkedList<Entry> _made = new();

        private sealed class Entry(TKey key)
        {
            public readonly TKey Key = key;
            public readonly TaskCompletionSource<TValue?> Made = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public readonly CancellationTokenSource Stop = new();
            public int Waiting;
        }

        /// <param name="behind">Made on another thread; otherwise the first who asks makes it, and the others wait for that one.</param>
        public Task<TValue?> Get(TKey key, Func<CancellationToken, TValue?> make, CancellationToken wanted, bool behind)
        {
            Entry? entry = null;
            var isNew = false;
            lock (_gate)
            {
                for (var node = _made.First; node is not null; node = node.Next)
                {
                    if (node.Value.Key.Equals(key))
                    {
                        entry = node.Value;
                        _made.Remove(node);
                        break;
                    }
                }

                if (entry is null)
                {
                    (entry, isNew) = (new Entry(key), true);
                }

                entry.Waiting++;
                _made.AddFirst(entry);
                while (_made.Count > most)
                {
                    _made.RemoveLast();
                }
            }

            if (wanted.CanBeCanceled)
            {
                var mine = wanted.Register(() => LetGo(entry));
                _ = entry.Made.Task.ContinueWith(_ => mine.Dispose(), TaskScheduler.Default);
            }

            if (isNew && behind)
            {
                _ = Task.Run(() => Fill(entry, make));
            }
            else if (isNew)
            {
                Fill(entry, make);
            }

            return entry.Made.Task;
        }

        public bool Has(TKey key)
        {
            lock (_gate)
            {
                return _made.Any(e => e.Key.Equals(key) && e.Made.Task is { IsCompletedSuccessfully: true, Result: not null });
            }
        }

        private static void Fill(Entry entry, Func<CancellationToken, TValue?> make)
        {
            TValue? value = null;
            try
            {
                entry.Stop.Token.ThrowIfCancellationRequested();
                value = make(entry.Stop.Token);
            }
            catch (Exception) // stopped, or a shape that can't be built: the picture stays
            {
            }

            entry.Made.SetResult(value);
        }

        private void LetGo(Entry entry)
        {
            lock (_gate)
            {
                if (entry.Made.Task.IsCompleted || --entry.Waiting > 0)
                {
                    return;
                }

                _made.Remove(entry); // whoever asks from now on starts anew
            }

            entry.Stop.Cancel();
        }
    }
}
