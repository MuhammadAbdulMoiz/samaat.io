using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Samaat.UI.Solids;

/// <summary>
/// How far every spot is from the lines of some lettering, worked out once on a fine grid. A word has a hundred little
/// lines, and while a model turns its edge is asked about for every pixel on it.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Counting every line makes this many times slower. SolidTests checks what comes out.")]
internal sealed class InkMap
{
    private const float Around = 1.5f; // beyond this only the way to the box around the lettering is known
    private const int Most = 160_000;

    private static readonly ConditionalWeakTable<float[], InkMap> Made = [];

    private readonly float _left, _low, _per, _midX, _midZ, _halfX, _halfZ;
    private readonly int _wide, _high;
    private readonly float[] _far;

    /// <param name="k">Half a line's width, the box around all lines (4), then every line: how many points, and x and z of each.</param>
    private InkMap(float[] k)
    {
        (_midX, _midZ, _halfX, _halfZ) = ((k[1] + k[3]) / 2, (k[2] + k[4]) / 2, (k[3] - k[1]) / 2, (k[4] - k[2]) / 2);
        var (across, up) = (k[3] - k[1] + (2 * Around), k[4] - k[2] + (2 * Around));
        var step = Math.Max(0.05f, MathF.Sqrt(across * up / Most));
        (_left, _low, _per) = (k[1] - Around, k[2] - Around, 1 / step);
        (_wide, _high) = ((int)(across * _per) + 2, (int)(up * _per) + 2);
        var far = _far = new float[_wide * _high];
        Parallel.For(0, _high, row =>
        {
            for (var column = 0; column < _wide; column++)
            {
                var p = new Vector2(_left + (column * step), _low + (row * step));
                var best = float.MaxValue;
                for (var at = 5; at < k.Length; at += 1 + (2 * (int)k[at]))
                {
                    for (var j = at + 1; j < at + (2 * (int)k[at]) - 2; j += 2)
                    {
                        var a = new Vector2(k[j], k[j + 1]);
                        var ab = new Vector2(k[j + 2], k[j + 3]) - a;
                        var t = Math.Clamp(Vector2.Dot(p - a, ab) / Math.Max(ab.LengthSquared(), 1e-9f), 0, 1);
                        best = Math.Min(best, (p - a - (ab * t)).LengthSquared());
                    }
                }

                far[(row * _wide) + column] = MathF.Sqrt(best) - k[0];
            }
        });
    }

    public static InkMap Of(float[] k) => Made.GetValue(k, static numbers => new InkMap(numbers));

    public float At(float x, float z)
    {
        var (ox, oz) = (Math.Max(Math.Abs(x - _midX) - _halfX, 0), Math.Max(Math.Abs(z - _midZ) - _halfZ, 0));
        if (ox >= Around || oz >= Around)
        {
            return MathF.Sqrt((ox * ox) + (oz * oz));
        }

        var (u, v) = ((x - _left) * _per, (z - _low) * _per);
        var (iu, iv) = (Math.Clamp((int)u, 0, _wide - 2), Math.Clamp((int)v, 0, _high - 2));
        var (fu, fv) = (u - iu, v - iv);
        var at = (iv * _wide) + iu;
        var low = _far[at] + ((_far[at + 1] - _far[at]) * fu);
        var high = _far[at + _wide] + ((_far[at + _wide + 1] - _far[at + _wide]) * fu);
        return low + ((high - low) * fv);
    }
}
