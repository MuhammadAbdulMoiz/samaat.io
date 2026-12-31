using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Samaat.UI.Solids;

/// <summary>The fine texture of plastic and leather: a small cube of slopes that repeats in every direction.</summary>
[ExcludeFromCodeCoverage(Justification = "Counting every line makes this many times slower. SolidTests checks what comes out.")]
internal static class Grain
{
    private const int Side = 32, Row = Side + 1, Dots = 8; // samples along the cube, and bumps (four samples each)

    private static readonly Lazy<Vector4[]> LazyNoise = new(() => Slopes(Bumps)), LazyCells = new(() => Slopes(Creases));

    /// <summary>Soft bumps, as on moulded plastic.</summary>
    public static Vector4[] Noise => LazyNoise.Value;

    /// <summary>Small cells with creases between them, as on leather.</summary>
    public static Vector4[] Cells => LazyCells.Value;

    /// <summary>The slope at a place, where one unit is one bump.</summary>
    public static Vector3 At(Vector4[] cube, Vector3 place)
    {
        var at = (place * (Side / Dots)) + new Vector3(4096);
        var (x, y, z) = ((int)at.X, (int)at.Y, (int)at.Z);
        var (fx, fy, fz) = (at.X - x, at.Y - y, at.Z - z);
        var i = ((((x & (Side - 1)) * Row) + (y & (Side - 1))) * Row) + (z & (Side - 1));
        var low = Vector4.Lerp(Vector4.Lerp(cube[i], cube[i + 1], fz), Vector4.Lerp(cube[i + Row], cube[i + Row + 1], fz), fy);
        i += Row * Row;
        var high = Vector4.Lerp(Vector4.Lerp(cube[i], cube[i + 1], fz), Vector4.Lerp(cube[i + Row], cube[i + Row + 1], fz), fy);
        return Vector4.Lerp(low, high, fx).AsVector3();
    }

    private static Vector4[] Slopes(Func<Random, float[]> heights)
    {
        var h = heights(new Random(7));
        // The first layer again at the end of every side, so the cube repeats without asking where it ends
        var cube = new Vector4[Row * Row * Row];
        float At(int x, int y, int z) => h[(((((x + Side) % Side) * Side) + ((y + Side) % Side)) * Side) + ((z + Side) % Side)];
        const float k = Side / Dots / 2f;
        for (int x = 0, i = 0; x < Row; x++)
        {
            for (var y = 0; y < Row; y++)
            {
                for (var z = 0; z < Row; z++, i++)
                {
                    cube[i] = new Vector4(At(x + 1, y, z) - At(x - 1, y, z), At(x, y + 1, z) - At(x, y - 1, z), At(x, y, z + 1) - At(x, y, z - 1), 0) * k;
                }
            }
        }

        return cube;
    }

    private static float[] Bumps(Random random)
    {
        var dots = Enumerable.Range(0, Dots * Dots * Dots).Select(_ => random.NextSingle()).ToArray();
        float Dot(int x, int y, int z) => dots[((((x % Dots) * Dots) + (y % Dots)) * Dots) + (z % Dots)];
        static float Ease(float t) => t * t * (3 - (2 * t));
        return All((x, y, z) =>
        {
            var (ix, iy, iz) = ((int)x, (int)y, (int)z);
            var (fx, fy, fz) = (Ease(x - ix), Ease(y - iy), Ease(z - iz));
            float Line(int a, int b) => float.Lerp(Dot(ix + a, iy + b, iz), Dot(ix + a, iy + b, iz + 1), fz);
            return float.Lerp(float.Lerp(Line(0, 0), Line(0, 1), fy), float.Lerp(Line(1, 0), Line(1, 1), fy), fx);
        });
    }

    private static float[] Creases(Random random)
    {
        var dots = Enumerable.Range(0, Dots * Dots * Dots).Select(_ => new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle())).ToArray();
        return All((x, y, z) =>
        {
            var p = new Vector3(x, y, z);
            var (ix, iy, iz) = ((int)x, (int)y, (int)z);
            var sum = 0f;
            for (var i = 0; i < 27; i++)
            {
                var (a, b, c) = (ix + (i % 3) - 1, iy + (i / 3 % 3) - 1, iz + (i / 9) - 1);
                var dot = dots[(((((a + Dots) % Dots) * Dots) + ((b + Dots) % Dots)) * Dots) + ((c + Dots) % Dots)];
                sum += MathF.Exp(-9 * Vector3.Distance(p, new Vector3(a, b, c) + dot));
            }

            return -MathF.Log(sum) / 9; // the distance to the nearest dot, with the creases rounded
        });
    }

    private static float[] All(Func<float, float, float, float> height)
    {
        var h = new float[Side * Side * Side];
        const float unit = (float)Dots / Side;
        for (var i = 0; i < h.Length; i++)
        {
            h[i] = height(i / (Side * Side) * unit, i / Side % Side * unit, i % Side * unit);
        }

        return h;
    }
}
