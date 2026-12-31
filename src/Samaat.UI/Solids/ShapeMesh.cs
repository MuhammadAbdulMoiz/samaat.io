using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Samaat.UI.Solids;

/// <summary>
/// The surface of a piece as triangles, built from its recipe on this device. Every corner lies on the exact surface and
/// has the exact direction the surface faces there, so a round body stays round however close one looks.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Counting every line makes this many times slower. SolidTests checks what comes out.")]
public sealed class ShapeMesh
{
    /// <summary>The directions in which each corner knows whether the way out is free (<see cref="Openness"/>).</summary>
    public static readonly Vector3[] Ways = MakeWays(32);

    private const int Step = 6; // the coarse grid that finds where the surface runs

    public required Vector3[] Points { get; init; }

    public required Vector3[] Normals { get; init; }

    /// <summary>Three corners per triangle, those of see-through parts last (from <see cref="ClearFrom"/>).</summary>
    public required int[] Corners { get; init; }

    /// <summary>The part each triangle belongs to, by its place in <see cref="Parts"/>.</summary>
    public required byte[] PartOf { get; init; }

    public required IReadOnlyList<ShapePart> Parts { get; init; }

    /// <summary>For every corner, how far it is from the edge of each painted place of its part: negative inside it.</summary>
    public required Vector4[] Marks { get; init; }

    /// <summary>The first triangle one can look through.</summary>
    public required int ClearFrom { get; init; }

    /// <summary>For every corner and each of <see cref="Ways"/>: 255 when light gets in from there, 0 when the piece itself is in the way.</summary>
    public required byte[] Openness { get; init; }

    /// <summary>The painted places of every part, to ask how far a point is from their edge.</summary>
    public required IReadOnlyList<ShapeField[]> Places { get; init; }

    /// <summary>For every part, the way back from where it stands now to where its recipe made it.</summary>
    public IReadOnlyList<Matrix4x4> Back { get; init; } = [];

    /// <summary>Builds the parts into one mesh, or null when nothing of them is left. <paramref name="cells"/> is how finely the longest side is cut.</summary>
    public static ShapeMesh? Build(ShapeRecipe recipe, IReadOnlyList<ShapePart> parts, int cells, CancellationToken cancel = default)
    {
        var surfaces = new Patch?[parts.Count];
        // One at a time while something else may be going on: this runs behind the page, not in front of it.
        var few = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2), CancellationToken = cancel };
        Parallel.For(0, parts.Count, few, i => surfaces[i] = Surface(recipe, parts[i], cells, cancel));

        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var corners = new List<int>();
        var marks = new List<Vector4>();
        var partOf = new List<byte>();
        var clearFrom = 0;
        foreach (var clear in new[] { false, true })
        {
            clearFrom = clear ? partOf.Count : 0;
            for (var i = 0; i < parts.Count; i++)
            {
                if (surfaces[i] is not { } surface || recipe.Materials[parts[i].Material].Clear > 0 != clear)
                {
                    continue;
                }

                var first = points.Count;
                points.AddRange(surface.Points);
                normals.AddRange(surface.Normals);
                marks.AddRange(surface.Marks);
                corners.AddRange(surface.Corners.Select(c => c + first));
                partOf.AddRange(Enumerable.Repeat((byte)i, surface.Corners.Count / 3));
            }
        }

        if (points.Count == 0)
        {
            return null;
        }

        Vector3[] allPoints = [.. points], allNormals = [.. normals];
        int[] solid = [.. parts.Where(p => recipe.Materials[p.Material].Clear <= 0).Select(p => p.Step)];
        return new ShapeMesh
        {
            Points = allPoints,
            Normals = allNormals,
            Marks = [.. marks],
            Corners = [.. corners],
            PartOf = [.. partOf],
            Parts = parts,
            Places = [.. parts.Select(p => p.Painted.Select(o => new ShapeField(recipe.Steps, o.Step)).ToArray())],
            Back = [.. parts.Select(_ => Matrix4x4.Identity)],
            ClearFrom = clearFrom,
            Openness = OpennessOf(solid.Length == 0 ? null : new ShapeField(recipe.Steps, solid), allPoints, allNormals, few),
        }.WithoutBuried();
    }

    /// <summary>Leaves out what lies inside other parts, where no way leads out: nobody ever sees it.</summary>
    private ShapeMesh WithoutBuried()
    {
        var seen = new bool[Points.Length];
        for (var i = 0; i < seen.Length; i++)
        {
            seen[i] = Openness.AsSpan(i * Ways.Length, Ways.Length).ContainsAnyInRange((byte)20, (byte)255);
        }

        var (corners, partOf, clearFrom) = (new List<int>(Corners.Length), new List<byte>(PartOf.Length), 0);
        for (var t = 0; t < PartOf.Length; t++)
        {
            clearFrom = t == ClearFrom ? partOf.Count : clearFrom;
            if (t >= ClearFrom || seen[Corners[3 * t]] || seen[Corners[(3 * t) + 1]] || seen[Corners[(3 * t) + 2]])
            {
                corners.AddRange(Corners.AsSpan(3 * t, 3));
                partOf.Add(PartOf[t]);
            }
        }

        // Only the corners that are still in use, in the order they're used: what is near is near in memory too
        var place = new int[Points.Length];
        var kept = new List<int>(Points.Length);
        for (var i = 0; i < corners.Count; i++)
        {
            ref var at = ref place[corners[i]];
            if (at == 0)
            {
                kept.Add(corners[i]);
                at = kept.Count;
            }

            corners[i] = at - 1;
        }

        var openness = new byte[kept.Count * Ways.Length];
        for (var i = 0; i < kept.Count; i++)
        {
            Openness.AsSpan(kept[i] * Ways.Length, Ways.Length).CopyTo(openness.AsSpan(i * Ways.Length));
        }

        return new ShapeMesh
        {
            Points = [.. kept.Select(i => Points[i])], Normals = [.. kept.Select(i => Normals[i])], Marks = [.. kept.Select(i => Marks[i])],
            Corners = [.. corners], PartOf = [.. partOf], Parts = Parts, Places = Places, Back = Back, ClearFrom = ClearFrom == PartOf.Length ? partOf.Count : clearFrom, Openness = openness,
        };
    }

    /// <summary>How long its longest side is.</summary>
    public float Size => MaxOf(Bounds().High - Bounds().Low);

    private (Vector3 Low, Vector3 High) Bounds()
    {
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        foreach (var p in Points)
        {
            (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
        }

        return (low, high);
    }

    /// <summary>
    /// The same piece from fewer triangles: corners of one part that are close together and face about the same way become
    /// one, halfway between them. <paramref name="cell"/> is how close, in millimetres.
    /// </summary>
    public ShapeMesh Simpler(float cell)
    {
        var low = Bounds().Low;
        var partOf = new byte[Points.Length];
        for (var t = 0; t < PartOf.Length; t++)
        {
            (partOf[Corners[3 * t]], partOf[Corners[(3 * t) + 1]], partOf[Corners[(3 * t) + 2]]) = (PartOf[t], PartOf[t], PartOf[t]);
        }

        // Which corner each one becomes. A thin wall has corners on both sides: which way they face keeps those apart.
        var place = new int[Points.Length];
        var cells = new Dictionary<(int, int), int>(Points.Length / 3);
        for (var i = 0; i < place.Length; i++)
        {
            var (at, n) = ((Points[i] - low) / cell, Normals[i]);
            var (x, y, z) = (Math.Abs(n.X), Math.Abs(n.Y), Math.Abs(n.Z));
            var side = x >= y && x >= z ? (n.X < 0 ? 0 : 1) : y >= z ? (n.Y < 0 ? 2 : 3) : n.Z < 0 ? 4 : 5;
            var box = ((int)at.X << 20) | ((int)at.Y << 10) | (int)at.Z;
            if (!cells.TryGetValue((box, (partOf[i] * 6) + side), out place[i]))
            {
                place[i] = cells.Count;
                cells.Add((box, (partOf[i] * 6) + side), place[i]);
            }
        }

        var many = cells.Count;
        var (points, normals, marks, open, count) = (new Vector3[many], new Vector3[many], new Vector4[many], new int[many * Ways.Length], new int[many]);
        for (var i = 0; i < place.Length; i++)
        {
            var to = place[i];
            points[to] += Points[i];
            normals[to] += Normals[i];
            marks[to] += Marks[i];
            count[to]++;
            for (var w = 0; w < Ways.Length; w++)
            {
                open[(to * Ways.Length) + w] += Openness[(i * Ways.Length) + w];
            }
        }

        for (var i = 0; i < many; i++)
        {
            points[i] /= count[i];
            normals[i] = Vector3.Normalize(normals[i]);
            marks[i] /= count[i];
        }

        var (corners, parts, clearFrom) = (new List<int>(Corners.Length / 3), new List<byte>(PartOf.Length / 3), 0);
        for (var t = 0; t < PartOf.Length; t++)
        {
            clearFrom = t == ClearFrom ? parts.Count : clearFrom;
            var (a, b, c) = (place[Corners[3 * t]], place[Corners[(3 * t) + 1]], place[Corners[(3 * t) + 2]]);
            if (a != b && b != c && a != c)
            {
                corners.AddRange([a, b, c]);
                parts.Add(PartOf[t]);
            }
        }

        return new ShapeMesh
        {
            Points = points, Normals = normals, Marks = marks, Corners = [.. corners], PartOf = [.. parts], Parts = Parts, Places = Places, Back = Back,
            ClearFrom = ClearFrom == PartOf.Length ? parts.Count : clearFrom, Openness = [.. open.Select((o, i) => (byte)(o / count[i / Ways.Length]))],
        };
    }

    /// <summary>The same piece for the other ear.</summary>
    public ShapeMesh Mirrored()
    {
        var flip = new Vector3(-1, 1, 1);
        var corners = (int[])Corners.Clone();
        for (var i = 0; i < corners.Length; i += 3)
        {
            (corners[i + 1], corners[i + 2]) = (corners[i + 2], corners[i + 1]);
        }

        // Which of the ways is the mirror image of each: the set is made of pairs, so there is one
        var twin = Array.ConvertAll(Ways, w => Array.FindIndex(Ways, o => Vector3.DistanceSquared(o, w * flip) < 1e-6f));
        var openness = new byte[Openness.Length];
        for (var i = 0; i < openness.Length; i++)
        {
            openness[i] = Openness[i - (i % Ways.Length) + twin[i % Ways.Length]];
        }

        return new ShapeMesh
        {
            Points = Array.ConvertAll(Points, p => p * flip), Normals = Array.ConvertAll(Normals, n => n * flip),
            Corners = corners, PartOf = PartOf, Parts = Parts, Marks = Marks, ClearFrom = ClearFrom, Openness = openness,
            Places = Places, Back = [.. Back.Select(b => b * Matrix4x4.CreateScale(flip))],
        };
    }

    /// <summary>Several pieces standing together, each moved to its place.</summary>
    public static ShapeMesh Together(params ReadOnlySpan<(ShapeMesh Mesh, Matrix4x4 Place)> pieces)
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var marks = new List<Vector4>();
        var openness = new List<byte>();
        var parts = new List<ShapePart>();
        var places = new List<ShapeField[]>();
        var ways = new List<Matrix4x4>();
        var solid = (Corners: new List<int>(), PartOf: new List<byte>());
        var clear = (Corners: new List<int>(), PartOf: new List<byte>());
        foreach (var (mesh, place) in pieces)
        {
            var (first, firstPart) = (points.Count, parts.Count);
            parts.AddRange(mesh.Parts);
            places.AddRange(mesh.Places);
            Matrix4x4.Invert(place, out var back);
            ways.AddRange(mesh.Back.Select(b => back * b));
            marks.AddRange(mesh.Marks);
            points.AddRange(mesh.Points.Select(p => Vector3.Transform(p, place)));
            normals.AddRange(mesh.Normals.Select(n => Vector3.TransformNormal(n, place)));
            // The ways are a piece's own; one that leans a few degrees keeps them, which nobody can see
            openness.AddRange(mesh.Openness);
            solid.Corners.AddRange(mesh.Corners.Take(mesh.ClearFrom * 3).Select(c => c + first));
            solid.PartOf.AddRange(mesh.PartOf.Take(mesh.ClearFrom).Select(p => (byte)(p + firstPart)));
            clear.Corners.AddRange(mesh.Corners.Skip(mesh.ClearFrom * 3).Select(c => c + first));
            clear.PartOf.AddRange(mesh.PartOf.Skip(mesh.ClearFrom).Select(p => (byte)(p + firstPart)));
        }

        return new ShapeMesh
        {
            Points = [.. points], Normals = [.. normals], Marks = [.. marks], Openness = [.. openness], Parts = parts, Places = places, Back = ways,
            Corners = [.. solid.Corners, .. clear.Corners], PartOf = [.. solid.PartOf, .. clear.PartOf], ClearFrom = solid.PartOf.Count,
        };
    }

    private static Vector3[] MakeWays(int count)
    {
        // Half of them spread evenly over the right side, the other half their mirror images
        var ways = new Vector3[count];
        for (var i = 0; i < count / 2; i++)
        {
            var z = 1 - (((2 * i) + 1f) / (count / 2));
            var turn = i * 0.618034f % 1 * MathF.PI;
            var flat = MathF.Sqrt(1 - (z * z));
            ways[i] = new Vector3(flat * MathF.Sin(turn), -flat * MathF.Cos(turn), z);
            ways[i + (count / 2)] = ways[i] * new Vector3(-1, 1, 1);
        }

        return ways;
    }

    /// <summary>Distances for a list of points, batch by batch.</summary>
    private static void Distances(ShapeField field, ReadOnlySpan<Vector3> points, Span<float> distances, float[] scratch)
    {
        Span<float> x = stackalloc float[ShapeField.Batch], y = stackalloc float[ShapeField.Batch], z = stackalloc float[ShapeField.Batch];
        for (var at = 0; at < points.Length; at += ShapeField.Batch)
        {
            var n = Math.Min(ShapeField.Batch, points.Length - at);
            for (var i = 0; i < n; i++)
            {
                (x[i], y[i], z[i]) = (points[at + i].X, points[at + i].Y, points[at + i].Z);
            }

            field.Evaluate(x[..n], y[..n], z[..n], distances.Slice(at, n), scratch);
        }
    }

    /// <summary>The smallest box around the shape, found by looking twice.</summary>
    private static (Vector3 Low, Vector3 High) Bounds(ShapeField field, float[] scratch)
    {
        var (low, high) = (new Vector3(-130), new Vector3(130));
        foreach (var n in new[] { 44, 48 })
        {
            var size = (high - low) / (n - 1);
            var points = new Vector3[n * n * n];
            for (int x = 0, i = 0; x < n; x++)
            {
                for (var y = 0; y < n; y++)
                {
                    for (var z = 0; z < n; z++, i++)
                    {
                        points[i] = low + (size * new Vector3(x, y, z));
                    }
                }
            }

            var distances = new float[points.Length];
            Distances(field, points, distances, scratch);
            // The smallest of parts can lie between all points of the first look: then the nearest ones tell where it is
            var reach = Math.Max(size.Length() * 0.9f, distances.Min() + 1e-3f);
            var (newLow, newHigh) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
            for (var i = 0; i < points.Length; i++)
            {
                if (distances[i] < reach)
                {
                    (newLow, newHigh) = (Vector3.Min(newLow, points[i]), Vector3.Max(newHigh, points[i]));
                }
            }

            (low, high) = (newLow - (size * 0.6f), newHigh + (size * 0.6f));
        }

        return (low, high);
    }

    private sealed record Patch(List<Vector3> Points, List<Vector3> Normals, List<int> Corners)
    {
        public Vector4[] Marks { get; set; } = [];
    }

    private static Patch? Surface(ShapeRecipe recipe, ShapePart part, int cells, CancellationToken cancel)
    {
        var field = new ShapeField(recipe.Steps, part.Step);
        var scratch = field.NewScratch();
        var (low, high) = Bounds(field, scratch);
        // Walls of a millimetre need a corner inside them; a headset is seen from further away
        var size = MaxOf(high - low);
        var h = Math.Clamp(size / cells, 0.05f, size < 75 ? 0.5f : 1);
        int Blocks(float length) => Math.Max(1, (int)MathF.Ceiling(length / h / Step));
        var (bx, by, bz) = (Blocks(high.X - low.X), Blocks(high.Y - low.Y), Blocks(high.Z - low.Z));
        var (nx, ny, nz) = ((bx * Step) + 1, (by * Step) + 1, (bz * Step) + 1);

        // Coarse distances first; only the blocks near the surface are worked out in full
        var coarse = new float[(bx + 1) * (by + 1) * (bz + 1)];
        var points = new Vector3[coarse.Length];
        int Coarse(int x, int y, int z) => (((x * (by + 1)) + y) * (bz + 1)) + z;
        for (var x = 0; x <= bx; x++)
        {
            for (var y = 0; y <= by; y++)
            {
                for (var z = 0; z <= bz; z++)
                {
                    points[Coarse(x, y, z)] = low + (new Vector3(x, y, z) * Step * h);
                }
            }
        }

        Distances(field, points, coarse, scratch);
        var result = new Patch([], [], []);
        var grid = ArrayPool<float>.Shared.Rent(nx * ny * nz);
        try
        {
            int At(int x, int y, int z) => (((x * ny) + y) * nz) + z;
            var near = new List<(int X, int Y, int Z)>();
            grid.AsSpan(0, nx * ny * nz).Fill(1);
            var block = new Vector3[(Step + 1) * (Step + 1) * (Step + 1)];
            var values = new float[block.Length];
            for (var x = 0; x < bx; x++)
            {
                cancel.ThrowIfCancellationRequested();
                for (var y = 0; y < by; y++)
                {
                    for (var z = 0; z < bz; z++)
                    {
                        var (least, most, closest) = (float.MaxValue, float.MinValue, float.MaxValue);
                        for (var c = 0; c < 8; c++)
                        {
                            var d = coarse[Coarse(x + (c & 1), y + ((c >> 1) & 1), z + (c >> 2))];
                            (least, most, closest) = (Math.Min(least, d), Math.Max(most, d), Math.Min(closest, Math.Abs(d)));
                        }

                        if (closest >= Step * h * 1.5f && (least >= 0 || most <= 0))
                        {
                            continue;
                        }

                        near.Add((x * Step, y * Step, z * Step));
                        for (int i = 0, n = 0; i <= Step; i++)
                        {
                            for (var j = 0; j <= Step; j++)
                            {
                                for (var k = 0; k <= Step; k++, n++)
                                {
                                    block[n] = low + (new Vector3((x * Step) + i, (y * Step) + j, (z * Step) + k) * h);
                                }
                            }
                        }

                        Distances(field, block, values, scratch);
                        for (int i = 0, n = 0; i <= Step; i++)
                        {
                            for (var j = 0; j <= Step; j++, n += Step + 1)
                            {
                                values.AsSpan(n, Step + 1).CopyTo(grid.AsSpan(At((x * Step) + i, (y * Step) + j, z * Step)));
                            }
                        }
                    }
                }
            }

            // One corner in every cell the surface runs through, one square across every grid line it crosses
            var corner = new Dictionary<int, int>();
            Span<float> eight = stackalloc float[8];
            foreach (var (ox, oy, oz) in near)
            {
                for (var x = ox; x < ox + Step; x++)
                {
                    for (var y = oy; y < oy + Step; y++)
                    {
                        for (var z = oz; z < oz + Step; z++)
                        {
                            var inside = 0;
                            for (var c = 0; c < 8; c++)
                            {
                                eight[c] = grid[At(x + (c & 1), y + ((c >> 1) & 1), z + (c >> 2))];
                                inside += eight[c] < 0 ? 1 : 0;
                            }

                            if (inside is 0 or 8)
                            {
                                continue;
                            }

                            var (sum, crossings) = (Vector3.Zero, 0);
                            for (var a = 0; a < 8; a++)
                            {
                                for (var axis = 1; axis < 8; axis <<= 1)
                                {
                                    var b = a | axis;
                                    if (b != a && eight[a] < 0 != eight[b] < 0)
                                    {
                                        var t = eight[a] / (eight[a] - eight[b]);
                                        sum += new Vector3(a & 1, (a >> 1) & 1, a >> 2) + (t * new Vector3(axis & 1, (axis >> 1) & 1, axis >> 2));
                                        crossings++;
                                    }
                                }
                            }

                            corner[At(x, y, z)] = result.Points.Count;
                            result.Points.Add(low + ((new Vector3(x, y, z) + (sum / crossings)) * h));
                        }
                    }
                }
            }

            var toX = At(1, 0, 0);
            var toY = At(0, 1, 0);
            foreach (var (at, _) in corner)
            {
                var from = grid[at] < 0;
                Square(at, from, from != grid[at + toX] < 0, toY, 1);
                Square(at, from, from != grid[at + toY] < 0, 1, toX);
                Square(at, from, from != grid[at + 1] < 0, toX, toY);
            }

            void Square(int at, bool from, bool crossed, int u, int v)
            {
                if (crossed && corner.TryGetValue(at - u, out var a) && corner.TryGetValue(at - v, out var b) && corner.TryGetValue(at - u - v, out var c))
                {
                    var d = corner[at];
                    result.Corners.AddRange(from ? [d, a, c, d, c, b] : [d, c, a, d, b, c]);
                }
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(grid);
        }

        if (result.Corners.Count == 0)
        {
            return null;
        }

        Settle(field, result.Points, result.Normals, h, scratch);
        result.Marks = new Vector4[result.Points.Count];
        Array.Fill(result.Marks, new Vector4(1000));
        var distances = new float[result.Points.Count];
        for (var i = 0; i < part.Painted.Count; i++)
        {
            var place = new ShapeField(recipe.Steps, part.Painted[i].Step);
            Distances(place, CollectionsMarshal.AsSpan(result.Points), distances, place.NewScratch());
            for (var j = 0; j < distances.Length; j++)
            {
                result.Marks[j][i] = distances[j];
            }
        }

        return result;
    }

    private static float MaxOf(Vector3 v) => Math.Max(v.X, Math.Max(v.Y, v.Z));

    /// <summary>Moves every corner onto the exact surface and works out which way the surface faces there.</summary>
    private static void Settle(ShapeField field, List<Vector3> points, List<Vector3> normals, float h, float[] scratch)
    {
        var e = Math.Max(h * 0.35f, 0.03f);
        const int most = 480;
        var around = new Vector3[most * 7];
        var values = new float[around.Length];
        for (var at = 0; at < points.Count; at += most)
        {
            var n = Math.Min(most, points.Count - at);
            for (var round = 0; round < 2; round++)
            {
                for (var i = 0; i < n; i++)
                {
                    var p = points[at + i];
                    around[7 * i] = p;
                    (around[(7 * i) + 1], around[(7 * i) + 2]) = (p + (Vector3.UnitX * e), p - (Vector3.UnitX * e));
                    (around[(7 * i) + 3], around[(7 * i) + 4]) = (p + (Vector3.UnitY * e), p - (Vector3.UnitY * e));
                    (around[(7 * i) + 5], around[(7 * i) + 6]) = (p + (Vector3.UnitZ * e), p - (Vector3.UnitZ * e));
                }

                Distances(field, around.AsSpan(0, n * 7), values, scratch);
                for (var i = 0; i < n; i++)
                {
                    var v = values.AsSpan(7 * i, 7);
                    var slope = new Vector3(v[1] - v[2], v[3] - v[4], v[5] - v[6]) / (2 * e);
                    var steep = slope.Length();
                    var normal = steep > 1e-6f ? slope / steep : Vector3.UnitZ;
                    if (round == 0)
                    {
                        // At a sharp inner edge the way there is unclear, so a corner never moves further than its cell
                        points[at + i] -= normal * Math.Clamp(v[0] / Math.Max(steep, 0.3f), -h * 0.5f, h * 0.5f);
                    }
                    else
                    {
                        normals.Add(normal);
                    }
                }
            }
        }
    }

    /// <summary>Walks from every corner outwards through a rough grid of the piece's own distances.</summary>
    private static byte[] OpennessOf(ShapeField? solid, Vector3[] points, Vector3[] normals, ParallelOptions options)
    {
        var openness = new byte[points.Length * Ways.Length];
        if (solid is null)
        {
            Array.Fill(openness, (byte)255);
            return openness;
        }

        const int n = 64;
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        foreach (var p in points)
        {
            (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
        }

        var size = MaxOf(high - low);
        var h = size * 1.06f / (n - 1);
        low = ((low + high) / 2) - new Vector3(h * (n - 1) / 2);
        var grid = new float[n * n * n];
        Parallel.For(0, n, options, () => (Points: new Vector3[n * n], Scratch: solid.NewScratch()), (x, _, own) =>
        {
            for (var i = 0; i < n * n; i++)
            {
                own.Points[i] = low + (new Vector3(x, i / n, i % n) * h);
            }

            Distances(solid, own.Points, grid.AsSpan(x * n * n, n * n), own.Scratch);
            return own;
        }, _ => { });

        float At(Vector3 p)
        {
            var g = (p - low) / h;
            var (x, y, z) = ((int)g.X, (int)g.Y, (int)g.Z);
            if (g.X < 0 || g.Y < 0 || g.Z < 0 || x >= n - 1 || y >= n - 1 || z >= n - 1)
            {
                return float.MaxValue;
            }

            var (fx, fy, fz) = (g.X - x, g.Y - y, g.Z - z);
            var i = (((x * n) + y) * n) + z;
            float Line(int j) => grid[j] + ((grid[j + 1] - grid[j]) * fz);
            float Plane(int j) => Line(j) + ((Line(j + n) - Line(j)) * fy);
            return Plane(i) + ((Plane(i + (n * n)) - Plane(i)) * fx);
        }

        const int many = 1024;
        Parallel.For(0, (points.Length + many - 1) / many, options, part =>
        {
            for (var i = part * many; i < Math.Min(points.Length, (part + 1) * many); i++)
            {
                var start = points[i] + (normals[i] * h * 0.9f);
                for (var w = 0; w < Ways.Length; w++)
                {
                    var way = Ways[w];
                    if (Vector3.Dot(way, normals[i]) < -0.25f)
                    {
                        continue; // behind the surface
                    }

                    // How narrowly the ray gets past the piece says how much of a wide lamp it would see
                    var (free, t) = (1f, h * 0.6f);
                    for (var step = 0; step < 24; step++)
                    {
                        var d = At(start + (way * t));
                        if (d == float.MaxValue)
                        {
                            break;
                        }

                        free = Math.Min(free, 0.5f + (d / t * 1.6f));
                        if (free <= 0)
                        {
                            break;
                        }

                        t += Math.Max(d, h * 0.5f);
                    }

                    openness[(i * Ways.Length) + w] = (byte)(Math.Clamp(free, 0, 1) * 255);
                }
            }
        });
        return openness;
    }
}
