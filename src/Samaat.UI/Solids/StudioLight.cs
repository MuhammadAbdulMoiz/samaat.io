using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Samaat.UI.Solids;

/// <summary>
/// The lamps of the studio in tools/pictures/studio.py, so a model that is drawn live stands in the light of the
/// pictures. They stay where they are while the model turns. x is right, y goes away from the camera, z is up; the
/// model is 10 units across.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Counting every line makes this many times slower. SolidTests checks what comes out.")]
public sealed class StudioLight
{
    private static readonly ConcurrentDictionary<(int Step, int Studio), StudioLight> Made = new();

    /// <summary>How rough a surface each mirrored room in <see cref="_rooms"/> is for, and how many pixels high it is.</summary>
    private static readonly (float Rough, int High)[] Levels = [(0.05f, 64), (0.14f, 48), (0.26f, 32), (0.38f, 24), (0.52f, 16), (0.75f, 12)];

    private readonly Vector3[][] _rooms;
    private readonly float _room;

    private readonly Vector3 _toe;

    private StudioLight(float light, int studio)
    {
        // A white model shows its shape by shadow, a black one by what it mirrors
        var dark = Math.Max(0, 1 - (light / 0.22f));
        var pale = Math.Min(1, light / 0.75f);
        _room = 0.13f + (0.09f * pale) + (0.06f * dark);
        var cold = new Vector3(0.90f, 0.95f, 1);
        if (studio >= 2)
        {
            // As product photographs are lit: one large cloth from above, two slim ones that draw the edges, and a dark room,
            // so that black stays black and every curve shows by where the lamps end on it.
            _room = 0.055f + (0.11f * pale);
            _toe = new Vector3(0.012f * dark);

            // Polished black is all mirror: for it (studio 3) the two slim lamps are wide soft cloths, or its hollows stay dark
            var (wide, soft, low) = studio == 3 ? (4.5f, 2f, 6f) : (1f, 1f, 0f);
            Lamps =
            [
                new(new(-8, -12, 12), new(0, 0, 0.5f), 10, 7, 2700 + (700 * pale) + (500 * dark), new(1, 0.98f, 0.95f), 4),
                new(new(-13, -3, 2 - low), default, 2.0f * wide, 18, (420 + (420 * dark)) * soft, Vector3.One, 2),
                new(new(12.5f, -6.5f + (low / 2), 3 - low), default, 2.6f * wide, 18, (420 + (100 * pale) + (420 * dark)) * soft, Vector3.One, 2),
                new(new(1, 4, 14), default, 16, 5, 900 + (300 * dark), Vector3.One),
                new(new(-11, 11, 5), default, 4, 16, 1700 + (900 * dark), cold, 2),
                new(new(10, 11, 6), default, 5, 16, 1700 + (900 * dark), cold, 2),
                new(new(2, -11, -8), default, 12, 5, 190 + (140 * pale), Vector3.One, 2) { Mirrored = false },
            ];
            _rooms = Mirrors();
            return;
        }

        Lamps =
        [
            new(new(-11, -11, 12), new(0, 0, 0.5f), 9, 9, 2500 + (900 * pale) + (900 * dark), new(1, 0.97f, 0.93f)),
            new(new(-13, -5, 1), default, 2.4f, 17, 260 + (60 * pale) + (520 * dark), Vector3.One, 2),
            new(new(12, -8, 2), default, 2.4f, 17, 330 + (120 * pale) + (700 * dark), Vector3.One, 2),
            new(new(0, 3, 14), default, 16, 5, 620 + (300 * dark), Vector3.One),
            new(new(-11, 11, 5), default, 5, 16, 1700 + (2600 * dark), cold, 2),
            new(new(10, 11, 6), default, 6, 16, 1700 + (2600 * dark), cold, 2),
            new(new(2, -9, -11), default, 12, 6, 110 + (140 * pale) + (170 * dark), Vector3.One) { Mirrored = false },
        ];
        _rooms = Mirrors();
    }

    public Lamp[] Lamps { get; }

    /// <summary>The studio for a model that is this light, from 0 (black) to 1 (white).</summary>
    public static StudioLight For(float light, int studio = 1)
    {
        var step = (int)MathF.Round(Math.Clamp(light, 0, 1) * 20);
        return Made.GetOrAdd((step, studio), s => new StudioLight(s.Step / 20f, s.Studio));
    }

    /// <summary>The film's answer to very little light: in the second studio a dark model keeps its depth.</summary>
    public Vector3 Deepen(Vector3 light) => _toe == Vector3.Zero ? light : light * light / (light + _toe);

    /// <summary>What the room itself throws on a surface that faces <paramref name="up"/> (its z).</summary>
    public Vector3 Room(float up) => new Vector3(0.80f, 0.88f, 1) * _room * (0.869f + (0.69f * up));

    /// <summary>Between which two of the mirrored rooms a surface this rough is, and how far.</summary>
    public static (int Level, float Share) LevelFor(float rough)
    {
        var level = 0;
        while (level < Levels.Length - 2 && rough > Levels[level + 1].Rough)
        {
            level++;
        }

        return (level, Math.Clamp((rough - Levels[level].Rough) / (Levels[level + 1].Rough - Levels[level].Rough), 0, 1));
    }

    /// <summary>What a surface mirrors from a direction.</summary>
    public Vector3 Mirror(Vector3 from, (int Level, float Share) rough)
    {
        var across = (FastAtan2(from.X, -from.Y) * (0.5f / MathF.PI)) + 0.5f;
        var down = 0.5f - (from.Z * (0.25f + (0.25f * Math.Abs(from.Z)))); // finer towards the poles than the sine, and cheap
        var sharp = Look(_rooms[rough.Level], Levels[rough.Level].High, across, down);
        return Vector3.Lerp(sharp, Look(_rooms[rough.Level + 1], Levels[rough.Level + 1].High, across, down), rough.Share);
    }

    private static Vector3 Look(Vector3[] room, int high, float across, float down)
    {
        var wide = high * 2;
        var (x, y) = ((across * wide) - 0.5f, Math.Clamp((down * high) - 0.5f, 0, high - 1.001f));
        x = x < 0 ? x + wide : x;
        var (ix, iy) = ((int)x, (int)y);
        var (fx, fy) = (x - ix, y - iy);
        ix = ix >= wide ? ix - wide : ix;
        var next = ix + 1 == wide ? 0 : ix + 1;
        var row = iy * wide;
        return Vector3.Lerp(Vector3.Lerp(room[row + ix], room[row + next], fx), Vector3.Lerp(room[row + wide + ix], room[row + wide + next], fx), fy);
    }

    private static Vector3 Direction(float across, float down)
    {
        // The other way round of Mirror's `down`: d = 0.5 - z/4 - z|z|/4
        var v = (0.5f - down) * 4;
        var z = Math.Sign(v) * ((-1 + MathF.Sqrt(1 + (4 * Math.Abs(v)))) / 2);
        var flat = MathF.Sqrt(Math.Max(0, 1 - (z * z)));
        var (s, c) = MathF.SinCos((across - 0.5f) * 2 * MathF.PI);
        return new Vector3(s * flat, -c * flat, z);
    }

    /// <summary>An angle within 0.002, which no mirror image shows.</summary>
    private static float FastAtan2(float y, float x)
    {
        var (ax, ay) = (Math.Abs(x), Math.Abs(y));
        var a = Math.Min(ax, ay) / Math.Max(Math.Max(ax, ay), 1e-9f);
        var s = a * a;
        var r = ((((((-0.0464964749f * s) + 0.15931422f) * s) - 0.327622764f) * s) * a) + a;
        r = ay > ax ? (MathF.PI / 2) - r : r;
        r = x < 0 ? MathF.PI - r : r;
        return y < 0 ? -r : r;
    }

    private Vector3 Radiance(Vector3 to)
    {
        // The room: dim, and darker below
        var sum = new Vector3(0.80f, 0.88f, 1) * _room * (0.35f + (1.35f * Math.Clamp((to.Z + 0.5f) / 1.3f, 0, 1)));
        foreach (var lamp in Lamps)
        {
            if (lamp.Mirrored)
            {
                sum += lamp.Seen(to);
            }
        }

        return sum;
    }

    private Vector3[][] Mirrors()
    {
        const int high = 160, wide = 320, samples = 96;
        var sharp = new Vector3[wide * high];
        for (var i = 0; i < sharp.Length; i++)
        {
            sharp[i] = Radiance(Direction(((i % wide) + 0.5f) / wide, ((i / wide) + 0.5f) / high));
        }

        return Array.ConvertAll(Levels, level =>
        {
            var room = new Vector3[level.High * level.High * 2];
            var a = level.Rough * level.Rough;
            for (var i = 0; i < room.Length; i++)
            {
                var n = Direction(((i % (level.High * 2)) + 0.5f) / (level.High * 2), ((i / (level.High * 2)) + 0.5f) / level.High);
                var u = Vector3.Normalize(Vector3.Cross(Math.Abs(n.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX, n));
                var v = Vector3.Cross(n, u);
                var (sum, weight) = (Vector3.Zero, 0f);
                for (var s = 0; s < samples; s++)
                {
                    // Tiny mirrors tilted as the roughness says (GGX), each looking its own way
                    var e = (s + 0.5f) / samples;
                    var cos = MathF.Sqrt((1 - e) / (1 + (((a * a) - 1) * e)));
                    var sin = MathF.Sqrt(1 - (cos * cos));
                    var (sp, cp) = MathF.SinCos(s * 2.3999632f);
                    var h = (u * sin * cp) + (v * sin * sp) + (n * cos);
                    var l = (2 * Vector3.Dot(n, h) * h) - n;
                    var towards = Vector3.Dot(n, l);
                    if (towards > 0)
                    {
                        var x = (int)(((MathF.Atan2(l.X, -l.Y) * (0.5f / MathF.PI)) + 0.5f) * wide) % wide;
                        var y = Math.Clamp((int)((0.5f - (l.Z * (0.25f + (0.25f * Math.Abs(l.Z))))) * high), 0, high - 1);
                        sum += sharp[(y * wide) + x] * towards;
                        weight += towards;
                    }
                }

                room[i] = sum / weight;
            }

            return room;
        });
    }

    /// <summary>A lamp behind a cloth: a rectangle, bright in the middle and fading to its edges.</summary>
    public sealed class Lamp
    {
        private readonly Vector3 _u, _v, _face, _glow;
        private readonly float _wide, _high, _fade;

        public Lamp(Vector3 at, Vector3 look, float wide, float high, float power, Vector3 colour, float fade = 3)
        {
            At = at;
            _face = Vector3.Normalize(look - at);
            _u = Vector3.Normalize(Vector3.Cross(_face, Vector3.UnitZ));
            _v = Vector3.Cross(_u, _face);
            (_wide, _high, _fade) = (wide, high, fade);
            _glow = colour * (power * 1.6f / (MathF.PI * wide * high)) * Blender;
            Width = MathF.Sqrt(wide * high) / 2;
            Flux = _glow * (wide * high) * (fade / (fade + 1)) * (fade / (fade + 1)) / MathF.PI;
        }

        /// <summary>What Blender counts as one watt of a lamp's surface, measured against its pictures.</summary>
        private const float Blender = 1f;

        public Vector3 At { get; }

        public bool Mirrored { get; init; } = true;

        /// <summary>Half as wide as the lamp is, on average.</summary>
        public float Width { get; }

        /// <summary>All of its light, as a white surface shows it.</summary>
        public Vector3 Flux { get; }

        /// <summary>How much of its light goes towards a direction from it.</summary>
        public float Towards(Vector3 away) => Math.Max(0, Vector3.Dot(_face, away));

        /// <summary>What one sees of the lamp from the middle of the studio.</summary>
        internal Vector3 Seen(Vector3 to)
        {
            var along = Vector3.Dot(to, _face);
            if (along > -1e-4f)
            {
                return default;
            }

            var hit = (to * (Vector3.Dot(At, _face) / along)) - At;
            var (x, y) = (Math.Abs(Vector3.Dot(hit, _u)) / _wide * 2, Math.Abs(Vector3.Dot(hit, _v)) / _high * 2);
            return x >= 1 || y >= 1 ? default : _glow * ((1 - MathF.Pow(x, _fade)) * (1 - MathF.Pow(y, _fade)));
        }
    }
}
