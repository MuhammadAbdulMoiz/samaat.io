using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Samaat.UI.Solids;

/// <summary>
/// Answers how far points are from a shape's surface (negative inside), many at once. A recipe's steps become a list of
/// operations on whole columns of numbers, so a step that several others use is worked out once.
/// Each operation is the function of the same name in tools/pictures/sdf.py.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Counting every line makes this many times slower. SolidTests checks what comes out.")]
public sealed class ShapeField
{
    /// <summary>How many points are worked out together: few enough to stay in the processor's nearest memory.</summary>
    public const int Batch = 256;

    private sealed record Operation(ShapeKind Kind, float[] K, int[] From, int X, int Y, int Z, int To);

    private readonly List<Operation> _operations = [];
    private readonly Dictionary<(int Step, int Place), int> _known = [];
    private readonly int[] _results;
    private int _columns = 3;

    /// <summary>The distance to the nearest of <paramref name="steps"/>.</summary>
    public ShapeField(IReadOnlyList<ShapeStep> steps, params ReadOnlySpan<int> of)
    {
        _results = new int[of.Length];
        for (var i = 0; i < of.Length; i++)
        {
            _results[i] = Add(steps, of[i], 0);
        }
    }

    /// <summary>The room a caller lends for the columns, one per thread.</summary>
    public float[] NewScratch() => new float[_columns * Batch];

    /// <summary><paramref name="place"/> is the first of the three columns that hold the points as this step sees them.</summary>
    private int Add(IReadOnlyList<ShapeStep> steps, int index, int place)
    {
        if (_known.TryGetValue((index, place), out var known))
        {
            return known;
        }

        var step = steps[index];
        var k = step.Numbers;
        var inner = place;
        if (step.Kind is ShapeKind.Move or ShapeKind.Turn or ShapeKind.Flip or ShapeKind.Squash)
        {
            inner = _columns;
            _columns += 3;
            if (step.Kind == ShapeKind.Turn)
            {
                // about + (p - about) * m, where m turns by the angle
                var axis = Vector3.Normalize(new(k[0], k[1], k[2]));
                var a = k[3] * MathF.PI / 180;
                var (s, c) = MathF.SinCos(a);
                var t = 1 - c;
                var (x, y, z) = (axis.X, axis.Y, axis.Z);
                k =
                [
                    (t * x * x) + c, (t * x * y) + (s * z), (t * x * z) - (s * y),
                    (t * x * y) - (s * z), (t * y * y) + c, (t * y * z) + (s * x),
                    (t * x * z) + (s * y), (t * y * z) - (s * x), (t * z * z) + c, k[4], k[5], k[6],
                ];
            }

            _operations.Add(new Operation(step.Kind, k, [], place, place + 1, place + 2, inner));
            var child = Add(steps, step.Of[0], inner);
            if (step.Kind != ShapeKind.Squash)
            {
                return _known[(index, place)] = child;
            }

            var scaled = _columns++;
            _operations.Add(new Operation(ShapeKind.Squash, k, [child], -1, -1, -1, scaled));
            return _known[(index, place)] = scaled;
        }

        var from = Array.ConvertAll(step.Of, i => Add(steps, i, place));
        var to = _columns++;
        _operations.Add(new Operation(step.Kind, k, from, place, place + 1, place + 2, to));
        return _known[(index, place)] = to;
    }

    /// <summary>Writes the distances of the points (at most <see cref="Batch"/>) into <paramref name="distance"/>.</summary>
    public void Evaluate(ReadOnlySpan<float> x, ReadOnlySpan<float> y, ReadOnlySpan<float> z, Span<float> distance, float[] scratch)
    {
        var n = x.Length;
        x.CopyTo(scratch);
        y.CopyTo(scratch.AsSpan(Batch));
        z.CopyTo(scratch.AsSpan(2 * Batch));
        var count = (n + Vector<float>.Count - 1) / Vector<float>.Count;
        foreach (var o in _operations)
        {
            Run(o, scratch, count);
        }

        Column(scratch, _results[0], n).CopyTo(distance);
        for (var i = 1; i < _results.Length; i++)
        {
            var other = Column(scratch, _results[i], n);
            for (var j = 0; j < n; j++)
            {
                distance[j] = Math.Min(distance[j], other[j]);
            }
        }
    }

    /// <summary>The distance of one point.</summary>
    public float At(Vector3 point, float[] scratch)
    {
        // A whole vector of the same point: the operations know no smaller step
        scratch.AsSpan(0, Vector<float>.Count).Fill(point.X);
        scratch.AsSpan(Batch, Vector<float>.Count).Fill(point.Y);
        scratch.AsSpan(2 * Batch, Vector<float>.Count).Fill(point.Z);
        foreach (var o in _operations)
        {
            Run(o, scratch, 1);
        }

        return scratch[_results[0] * Batch];
    }

    private static Span<float> Column(float[] scratch, int column, int n) => scratch.AsSpan(column * Batch, n);

    private static Span<Vector<float>> Wide(float[] scratch, int column, int count) =>
        MemoryMarshal.Cast<float, Vector<float>>(scratch.AsSpan(column * Batch, Batch))[..count];

    private static void Run(Operation o, float[] scratch, int count)
    {
        var k = o.K;
        var to = Wide(scratch, o.To, count);
        if (o.Kind is ShapeKind.Squash && o.From.Length == 1)
        {
            var d = Wide(scratch, o.From[0], count);
            for (var i = 0; i < count; i++)
            {
                to[i] = d[i] * k[0];
            }

            return;
        }

        var x = Wide(scratch, o.X, count);
        var y = Wide(scratch, o.Y, count);
        var z = Wide(scratch, o.Z, count);
        switch (o.Kind)
        {
            case ShapeKind.Move:
            case ShapeKind.Flip:
            case ShapeKind.Squash:
            {
                var toY = Wide(scratch, o.To + 1, count);
                var toZ = Wide(scratch, o.To + 2, count);
                for (var i = 0; i < count; i++)
                {
                    (to[i], toY[i], toZ[i]) = o.Kind switch
                    {
                        ShapeKind.Move => (x[i] - V(k[0]), y[i] - V(k[1]), z[i] - V(k[2])),
                        ShapeKind.Flip => (-x[i], y[i], z[i]),
                        _ => (x[i], y[i] / k[0], z[i]),
                    };
                }

                break;
            }

            case ShapeKind.Turn:
            {
                var toY = Wide(scratch, o.To + 1, count);
                var toZ = Wide(scratch, o.To + 2, count);
                for (var i = 0; i < count; i++)
                {
                    var (px, py, pz) = (x[i] - V(k[9]), y[i] - V(k[10]), z[i] - V(k[11]));
                    to[i] = (px * k[0]) + (py * k[1]) + (pz * k[2]) + V(k[9]);
                    toY[i] = (px * k[3]) + (py * k[4]) + (pz * k[5]) + V(k[10]);
                    toZ[i] = (px * k[6]) + (py * k[7]) + (pz * k[8]) + V(k[11]);
                }

                break;
            }

            case ShapeKind.Ellipsoid:
                for (var i = 0; i < count; i++)
                {
                    var (qx, qy, qz) = ((x[i] - V(k[0])) / k[3], (y[i] - V(k[1])) / k[4], (z[i] - V(k[2])) / k[5]);
                    var k0 = Length(qx, qy, qz);
                    to[i] = k0 * (k0 - V(1)) / Vector.Max(Length(qx / k[3], qy / k[4], qz / k[5]), V(1e-6f));
                }

                break;

            case ShapeKind.Sphere:
                for (var i = 0; i < count; i++)
                {
                    to[i] = Length(x[i] - V(k[0]), y[i] - V(k[1]), z[i] - V(k[2])) - V(k[3]);
                }

                break;

            case ShapeKind.Box:
            {
                var r = Math.Min(k[6], Math.Min(k[3], Math.Min(k[4], k[5])));
                for (var i = 0; i < count; i++)
                {
                    var qx = Vector.Abs(x[i] - V(k[0])) - V(k[3] - r);
                    var qy = Vector.Abs(y[i] - V(k[1])) - V(k[4] - r);
                    var qz = Vector.Abs(z[i] - V(k[2])) - V(k[5] - r);
                    to[i] = Length(Positive(qx), Positive(qy), Positive(qz)) + Vector.Min(Vector.Max(qx, Vector.Max(qy, qz)), V(0)) - V(r);
                }

                break;
            }

            case ShapeKind.Superbox:
            {
                var n = k[6];
                for (var i = 0; i < count; i++)
                {
                    var qx = Vector.Abs((x[i] - V(k[0])) / k[3]) + V(1e-6f);
                    var qy = Vector.Abs((y[i] - V(k[1])) / k[4]) + V(1e-6f);
                    var qz = Vector.Abs((z[i] - V(k[2])) / k[5]) + V(1e-6f);
                    var (ax, ay, az) = (Power(qx, n - 1), Power(qy, n - 1), Power(qz, n - 1));
                    var s = (ax * qx) + (ay * qy) + (az * qz);
                    var root = Power(s, 1 / n);
                    var slope = root / s;
                    to[i] = (root - V(1)) / Vector.Max(Length(ax / k[3] * slope, ay / k[4] * slope, az / k[5] * slope), V(1e-4f));
                }

                break;
            }

            case ShapeKind.Slab2: // centre, half, depth, power, edge
            {
                var (n, e) = (k[7], k[8]);
                var (hx, hz) = (k[3] - e, k[5] - e);
                for (var i = 0; i < count; i++)
                {
                    to[i] = Rim(Superellipse((x[i] - V(k[0])) / hx, (z[i] - V(k[2])) / hz, hx, hz, n), Vector.Abs(y[i] - V(k[1])) - V(k[6] - e), e);
                }

                break;
            }

            case ShapeKind.Earcup: // centre, half depth along x, half y, half z, edge, power
            {
                var (n, e) = (k[7], k[6]);
                var (hy, hz) = (k[4] - e, k[5] - e);
                for (var i = 0; i < count; i++)
                {
                    to[i] = Rim(Superellipse((y[i] - V(k[1])) / hy, (z[i] - V(k[2])) / hz, hy, hz, n), Vector.Abs(x[i] - V(k[0])) - V(k[3] - e), e);
                }

                break;
            }

            case ShapeKind.Plate: // centre, half, depth, corner, edge
            {
                var r = Math.Min(k[7], Math.Min(k[3], k[5]));
                var e = Math.Min(k[8], k[6]);
                for (var i = 0; i < count; i++)
                {
                    var qx = Vector.Abs(x[i] - V(k[0])) - V(k[3] - r);
                    var qz = Vector.Abs(z[i] - V(k[2])) - V(k[5] - r);
                    var d = Length(Positive(qx), Positive(qz)) + Vector.Min(Vector.Max(qx, qz), V(0)) - V(r - e);
                    to[i] = Rim(d, Vector.Abs(y[i] - V(k[1])) - V(k[6] - e), e);
                }

                break;
            }

            case ShapeKind.Capsule:
            {
                var (ab, a) = (new Vector3(k[3] - k[0], k[4] - k[1], k[5] - k[2]), new Vector3(k[0], k[1], k[2]));
                for (var i = 0; i < count; i++)
                {
                    to[i] = Bar(x[i], y[i], z[i], a, ab, k[6], k[7]);
                }

                break;
            }

            case ShapeKind.Path: // count, points, radii
            {
                var n = (int)k[0];
                for (var i = 0; i < count; i++)
                {
                    var best = V(1e9f);
                    for (var j = 0; j < n - 1; j++)
                    {
                        var at = 1 + (3 * j);
                        var a = new Vector3(k[at], k[at + 1], k[at + 2]);
                        var b = new Vector3(k[at + 3], k[at + 4], k[at + 5]);
                        best = Vector.Min(best, Bar(x[i], y[i], z[i], a, b - a, k[1 + (3 * n) + j], k[2 + (3 * n) + j]));
                    }

                    to[i] = best;
                }

                break;
            }

            case ShapeKind.Strap: // count, points, half width, half thickness
            {
                var n = (int)k[0];
                var (w, h) = (k[1 + (3 * n)], k[2 + (3 * n)]);
                for (var i = 0; i < count; i++)
                {
                    var best = V(1e9f);
                    for (var j = 0; j < n - 1; j++)
                    {
                        var at = 1 + (3 * j);
                        var ab = new Vector3(k[at + 3] - k[at], k[at + 4] - k[at + 1], k[at + 5] - k[at + 2]);
                        var (px, pz) = (x[i] - V(k[at]), z[i] - V(k[at + 2]));
                        var t = Vector.Max(V(0), Vector.Min(V(1), ((px * ab.X) + (pz * ab.Z)) / ab.LengthSquared()));
                        var (dx, dy, dz) = (px - (t * ab.X), t * ab.Y, pz - (t * ab.Z));
                        best = Vector.Min(best, (dx * dx) + (dy * dy) + (dz * dz));
                    }

                    var side = Positive(Vector.Abs(y[i]) - V(w - h));
                    to[i] = Vector.SquareRoot(best + (side * side)) - V(h);
                }

                break;
            }

            case ShapeKind.Ink: // half a line's width, the box around all of them, and the lines: seen from the front, as deep as one likes
            {
                var (mx, mz, hx, hz) = (V((k[1] + k[3]) / 2), V((k[2] + k[4]) / 2), V((k[3] - k[1]) / 2), V((k[4] - k[2]) / 2));
                for (var i = 0; i < count; i++)
                {
                    var (ox, oz) = (Positive(Vector.Abs(x[i] - mx) - hx), Positive(Vector.Abs(z[i] - mz) - hz));
                    var out2 = (ox * ox) + (oz * oz);
                    if (Vector.GreaterThanAll(out2, V(1.5f * 1.5f)))
                    {
                        to[i] = Vector.SquareRoot(out2); // too far off to ask every line
                        continue;
                    }

                    var best = V(1e9f);
                    for (var at = 5; at < k.Length; at += 1 + (2 * (int)k[at]))
                    {
                        for (var j = at + 1; j < at + (2 * (int)k[at]) - 2; j += 2)
                        {
                            var (abx, abz) = (k[j + 2] - k[j], k[j + 3] - k[j + 1]);
                            var (px, pz) = (x[i] - V(k[j]), z[i] - V(k[j + 1]));
                            var t = Vector.Max(V(0), Vector.Min(V(1), ((px * abx) + (pz * abz)) / Math.Max((abx * abx) + (abz * abz), 1e-9f)));
                            var (dx, dz) = (px - (t * abx), pz - (t * abz));
                            best = Vector.Min(best, (dx * dx) + (dz * dz));
                        }
                    }

                    to[i] = Vector.SquareRoot(best) - V(k[0]);
                }

                break;
            }

            case ShapeKind.Cylinder: // a, b, radius, edge
            {
                var (a, b) = (new Vector3(k[0], k[1], k[2]), new Vector3(k[3], k[4], k[5]));
                var (mid, half, axis) = ((a + b) / 2, (b - a).Length() / 2, Vector3.Normalize(b - a));
                for (var i = 0; i < count; i++)
                {
                    var (t, rho) = Along(x[i], y[i], z[i], mid, axis);
                    to[i] = Rim(rho - V(k[6] - k[7]), Vector.Abs(t) - V(half - k[7]), k[7]);
                }

                break;
            }

            case ShapeKind.Torus: // centre, axis, big, small
            {
                var (c, axis) = (new Vector3(k[0], k[1], k[2]), Vector3.Normalize(new(k[3], k[4], k[5])));
                for (var i = 0; i < count; i++)
                {
                    var (t, rho) = Along(x[i], y[i], z[i], c, axis);
                    to[i] = Length(rho - V(k[6]), t) - V(k[7]);
                }

                break;
            }

            case ShapeKind.Half:
            {
                var n = Vector3.Normalize(new(k[0], k[1], k[2]));
                for (var i = 0; i < count; i++)
                {
                    to[i] = (x[i] * n.X) + (y[i] * n.Y) + (z[i] * n.Z) - V(k[3]);
                }

                break;
            }

            case ShapeKind.Dome: // base, axis, size, oval
            {
                var a = new Vector3(k[3], k[4], k[5]);
                var size = k[6];
                for (var i = 0; i < count; i++)
                {
                    var (qx, qy, qz) = (x[i] - V(k[0]), y[i] - V(k[1]), z[i] - V(k[2]));
                    var t = (qx * a.X) + (qy * a.Y) + (qz * a.Z);
                    var rho = Length(qx - (t * a.X), qy - (t * a.Y), (qz - (t * a.Z)) / k[7]) / (6.1f * size);
                    to[i] = (Length(Positive(t) / (7.2f * size), rho, Vector.Min(t, V(0)) / (1.6f * size)) - V(1)) * (5 * size);
                }

                break;
            }

            default:
                Combine(o, scratch, count, to, x, y, z);
                break;
        }
    }

    private static void Combine(Operation o, float[] scratch, int count, Span<Vector<float>> to, Span<Vector<float>> x, Span<Vector<float>> y, Span<Vector<float>> z)
    {
        var k = o.K;
        var a = Wide(scratch, o.From[0], count);
        switch (o.Kind)
        {
            case ShapeKind.Union:
            case ShapeKind.Both:
            case ShapeKind.Cut:
            case ShapeKind.Blend:
                a.CopyTo(to);
                foreach (var other in o.From.AsSpan(1))
                {
                    var b = Wide(scratch, other, count);
                    for (var i = 0; i < count; i++)
                    {
                        to[i] = o.Kind switch
                        {
                            ShapeKind.Union => Vector.Min(to[i], b[i]),
                            ShapeKind.Both => Vector.Max(to[i], b[i]),
                            ShapeKind.Cut => Vector.Max(to[i], -b[i]),
                            _ => Vector.Min(to[i], b[i]) - Fillet(to[i], b[i], k[0]),
                        };
                    }
                }

                break;

            case ShapeKind.Soft_cut:
            case ShapeKind.Soft_both:
            {
                var b = Wide(scratch, o.From[1], count);
                for (var i = 0; i < count; i++)
                {
                    var e = o.Kind == ShapeKind.Soft_cut ? -b[i] : b[i];
                    to[i] = Vector.Max(a[i], e) + Fillet(a[i], e, k[0]);
                }

                break;
            }

            case ShapeKind.Grow:
                for (var i = 0; i < count; i++)
                {
                    to[i] = a[i] - V(k[0]);
                }

                break;

            case ShapeKind.Shell:
                for (var i = 0; i < count; i++)
                {
                    to[i] = Vector.Max(a[i], -a[i] - V(k[0]));
                }

                break;

            case ShapeKind.Outside:
                for (var i = 0; i < count; i++)
                {
                    to[i] = -a[i] - V(k[0]);
                }

                break;

            case ShapeKind.Ribs: // across, period, height, centre, radius
                for (var i = 0; i < count; i++)
                {
                    var t = ((x[i] * k[0]) + (y[i] * k[1]) + (z[i] * k[2])) / k[3];
                    t -= Vector.Floor(t);
                    var rise = Vector.ConditionalSelect(Vector.LessThan(t, V(0.68f)), t / 0.68f, (V(1) - t) / 0.32f);
                    var near = Length(x[i] - V(k[5]), y[i] - V(k[6]), z[i] - V(k[7])) / k[8];
                    near = Vector.Max(V(0), Vector.Min(V(1), (V(1) - near) * 1.6f));
                    to[i] = a[i] - (Smooth(rise) * Smooth(near) * k[4]);
                }

                break;

            default:
                throw new InvalidOperationException($"{o.Kind} is not a shape that combines others");
        }
    }

    private static Vector<float> V(float value) => new(value);

    private static Vector<float> Positive(Vector<float> v) => Vector.Max(v, Vector<float>.Zero);

    private static Vector<float> Length(Vector<float> a, Vector<float> b) => Vector.SquareRoot((a * a) + (b * b));

    private static Vector<float> Length(Vector<float> a, Vector<float> b, Vector<float> c) => Vector.SquareRoot((a * a) + (b * b) + (c * c));

    private static Vector<float> Smooth(Vector<float> t) => t * t * (V(3) - (2 * t));

    private static Vector<float> Power(Vector<float> v, float n) => Vector.Exp(Vector.Log(v) * n);

    /// <summary>How much two surfaces that meet are rounded into each other.</summary>
    private static Vector<float> Fillet(Vector<float> a, Vector<float> b, float k)
    {
        var h = Positive(V(k) - Vector.Abs(a - b)) / k;
        return h * h * (k / 4);
    }

    /// <summary>A body with a round edge from the distance to its outline and to its ends.</summary>
    private static Vector<float> Rim(Vector<float> outline, Vector<float> end, float edge) =>
        Length(Positive(outline), Positive(end)) + Vector.Min(Vector.Max(outline, end), V(0)) - V(edge);

    private static Vector<float> Superellipse(Vector<float> qx, Vector<float> qz, float hx, float hz, float n)
    {
        qx = Vector.Abs(qx) + V(1e-6f);
        qz = Vector.Abs(qz) + V(1e-6f);
        var (ax, az) = (Power(qx, n - 1), Power(qz, n - 1));
        var s = (ax * qx) + (az * qz);
        var root = Power(s, 1 / n);
        var slope = root / s;
        return (root - V(1)) / Vector.Max(Length(ax / hx * slope, az / hz * slope), V(1e-4f));
    }

    private static Vector<float> Bar(Vector<float> x, Vector<float> y, Vector<float> z, Vector3 a, Vector3 ab, float ra, float rb)
    {
        var (px, py, pz) = (x - V(a.X), y - V(a.Y), z - V(a.Z));
        var t = Vector.Max(V(0), Vector.Min(V(1), ((px * ab.X) + (py * ab.Y) + (pz * ab.Z)) / Math.Max(ab.LengthSquared(), 1e-9f)));
        return Length(px - (t * ab.X), py - (t * ab.Y), pz - (t * ab.Z)) - V(ra) - (t * (rb - ra));
    }

    private static (Vector<float> T, Vector<float> Rho) Along(Vector<float> x, Vector<float> y, Vector<float> z, Vector3 at, Vector3 axis)
    {
        var (qx, qy, qz) = (x - V(at.X), y - V(at.Y), z - V(at.Z));
        var t = (qx * axis.X) + (qy * axis.Y) + (qz * axis.Z);
        return (t, Length(qx - (t * axis.X), qy - (t * axis.Y), qz - (t * axis.Z)));
    }
}
