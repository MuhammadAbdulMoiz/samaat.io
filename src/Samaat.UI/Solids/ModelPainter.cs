using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Samaat.UI.Solids;

/// <summary>
/// Draws a <see cref="ShapeMesh"/> from any side, on the processor: the same picture on every computer, also one whose
/// graphics can't draw in 3D. It looks at the model through the lens, and in the light, of tools/pictures/studio.py.
/// One painter serves one picture at a time.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Counting every line makes this many times slower. SolidTests checks what comes out.")]
public sealed class ModelPainter
{
    private const float Lens = 110f / 18f; // focal length over half the film's width

    private static readonly float[] WaysX = Array.ConvertAll(ShapeMesh.Ways, w => w.X), WaysY = Array.ConvertAll(ShapeMesh.Ways, w => w.Y), WaysZ = Array.ConvertAll(ShapeMesh.Ways, w => w.Z);

    private readonly Lock _gate = new();
    private readonly Body _still, _moving;
    private readonly Coat[] _coats;
    private readonly Vector3 _eye;
    private readonly StudioLight _light;
    private readonly ShapeView _view;
    private readonly float _scale;
    private readonly Vector3 _middle, _pivot;
    private readonly float _down;

    // The body that is being drawn, and what each frame works out for it, kept for the next one
    private ShapeMesh _mesh;
    private float[] _sky; // how much of the room each corner sees
    private Vector3[] _seen, _lit;
    private float[] _mirrors;
    private bool[] _shows; // the corners of the triangles that are in front somewhere
    private (float X, float Y, float Depth)[] _flat;
    private (int Low, int High)[] _rows;
    private float _near; // closer than this to the edge of a painted place, the shape itself is asked where it runs
    private int[] _first = [], _front = [], _back = [], _starts = [], _sorted = [];
    private (int From, int To)[] _spans = []; // between which samples of a row there is anything
    private float[] _depth = [], _frontDepth = [], _backDepth = [];

    /// <param name="framed">What the still picture shows, when the mesh holds more than that: it fills the frame, and the rest comes on top.</param>
    public ModelPainter(ShapeMesh mesh, IReadOnlyList<ShapeMaterial> materials, float light, ShapeView view, ShapeMesh? framed = null, int studio = 1)
    {
        _coats = [.. materials.Select(m => new Coat(m))];
        _eye = new Vector3(0, -5 / view.Fill * Lens, 0);
        _light = StudioLight.For(light, studio);
        _view = view;
        _still = new Body(mesh, 1.2f); // more than a corner's cell
        var cell = mesh.Size / Across;
        _moving = new Body(mesh.Simpler(cell), cell * 0.5f);
        Use(_still);

        // The frame is the one of the still picture, and stays that way while the model turns
        var axes = Axes(view.Yaw, view.Pitch);
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        var (bottom, top) = (float.MaxValue, float.MinValue);
        var still = (framed ?? mesh).Points;
        foreach (var p in still)
        {
            var q = new Vector3(Vector3.Dot(p, axes.Right), Vector3.Dot(p, axes.Up), Vector3.Dot(p, axes.Back));
            (low, high) = (Vector3.Min(low, q), Vector3.Max(high, q));
            (bottom, top) = (Math.Min(bottom, p.Z), Math.Max(top, p.Z));
        }

        var half = Math.Max(high.X - low.X, high.Y - low.Y) / 2;
        var middle = (low + high) / 2;
        _scale = 5 / half;
        _middle = (axes.Right * middle.X) + (axes.Up * middle.Y) + (axes.Back * middle.Z);

        // It turns about the spot it stands on
        var (from, to) = (new Vector2(float.MaxValue), new Vector2(float.MinValue));
        foreach (var p in still.Where(p => p.Z < bottom + ((top - bottom) * 0.12f)))
        {
            (from, to) = (Vector2.Min(from, new(p.X, p.Y)), Vector2.Max(to, new(p.X, p.Y)));
        }

        _pivot = new Vector3((from + to) / 2, 0);

        // A wide, low shape moves down to where the others stand (`standing` in tools/pictures/render.py)
        Place(0);
        var lowest = _flat.AsSpan(0, still.Length).ToArray().Max(f => f.Y); // what is framed comes first in the mesh
        var room = (1 - 0.055f) - ((lowest + 1) / 2);
        _down = room > 0.031f ? room * 2 : 0;
        Reach = Around();
    }

    /// <summary>
    /// How finely a moving model is cut: its longest side in this many cells. The still picture's triangles are smaller than
    /// a pixel on a phone, and each one costs time; these are about two pixels wide.
    /// </summary>
    private const int Across = 72;

    /// <summary>A mesh, and the room to work out a frame of it.</summary>
    private sealed class Body(ShapeMesh mesh, float near)
    {
        public readonly float Near = near;
        public readonly ShapeMesh Mesh = mesh;
        public readonly float[] Sky = SkyOf(mesh);
        public readonly Vector3[] Seen = new Vector3[mesh.Points.Length], Lit = new Vector3[mesh.Points.Length];
        public readonly float[] Mirrors = new float[mesh.Points.Length];
        public readonly bool[] Shows = new bool[mesh.Points.Length];
        public readonly (float X, float Y, float Depth)[] Flat = new (float, float, float)[mesh.Points.Length];
        public readonly (int Low, int High)[] Rows = new (int, int)[mesh.PartOf.Length];
    }

    [MemberNotNull(nameof(_mesh), nameof(_sky), nameof(_seen), nameof(_lit), nameof(_mirrors), nameof(_shows), nameof(_flat), nameof(_rows))]
    private void Use(Body body)
    {
        (_mesh, _sky, _seen, _lit, _mirrors, _shows, _flat, _rows) = (body.Mesh, body.Sky, body.Seen, body.Lit, body.Mirrors, body.Shows, body.Flat, body.Rows);
        _near = body.Near;
    }

    /// <summary>
    /// How far the model gets out of the still picture's frame on its way round, on the left, above, on the right and below:
    /// a share of the frame's width. An earbud stands on its stem, so its head swings wide.
    /// </summary>
    public (float Left, float Top, float Right, float Bottom) Reach { get; }

    /// <summary>The canvas for a still picture's frame of this many pixels, and where on it the frame begins.</summary>
    public (int Width, int Height, int Left, int Top) Canvas(int frame)
    {
        int Pixels(float share) => (int)MathF.Ceiling(share * frame) + 1;
        var (left, top) = (Pixels(Reach.Left), Pixels(Reach.Top));
        return (left + frame + Pixels(Reach.Right), top + frame + Pixels(Reach.Bottom), left, top);
    }

    /// <summary>
    /// Draws the model turned by <paramref name="degrees"/> onto the <see cref="Canvas"/> of a frame: rows of premultiplied
    /// pixels (blue, green, red, alpha). <paramref name="fine"/> is how many samples a pixel has in each direction: 3 for a
    /// still picture, 2 while the model moves, which is also drawn from fewer triangles.
    /// </summary>
    public void Paint(uint[] pixels, int frame, float degrees, int fine, CancellationToken cancel = default)
    {
        lock (_gate)
        {
            Use(fine > 2 ? _still : _moving);
            Draw(pixels, frame, degrees, fine, cancel);
        }
    }

    private void Draw(uint[] pixels, int frame, float degrees, int fine, CancellationToken cancel)
    {
        var (width, height, frameLeft, frameTop) = Canvas(frame);
        if (pixels.Length < width * height)
        {
            throw new ArgumentException("Too small for the canvas", nameof(pixels));
        }

        var turn = Place(degrees);
        var (w, h) = (width * fine, height * fine);
        var size = w * h;
        if (_first.Length < size)
        {
            (_first, _front, _back) = (new int[size], new int[size], new int[size]);
            (_depth, _frontDepth, _backDepth) = (new float[size], new float[size], new float[size]);
        }

        if (_spans.Length < h)
        {
            _spans = new (int, int)[h];
        }

        var half = frame * fine / 2f;
        var (left, top) = ((frameLeft * fine) + half, (frameTop * fine) + half);
        const int band = 16;
        var bands = (height + band - 1) / band;
        Sort(bands, band * fine, h, half, top);
        var options = new ParallelOptions { CancellationToken = cancel };
        Parallel.For(0, bands, options, i => Cover(i, i * band * fine, Math.Min(height, (i + 1) * band) * fine, w, half, left, top));
        Light(turn);
        Parallel.For(0, bands, options, i =>
        {
            var (from, to) = (i * band, Math.Min(height, (i + 1) * band));
            for (var y = from; y < to; y++)
            {
                var (first, last) = (w, -1);
                foreach (var span in _spans.AsSpan(y * fine, fine))
                {
                    (first, last) = (Math.Min(first, span.From), Math.Max(last, span.To));
                }

                pixels.AsSpan(y * width, width).Clear();
                for (var x = first / fine; x <= last / fine && last >= 0; x++)
                {
                    pixels[(y * width) + x] = Pixel(x, y, w, fine, half, left, top, turn);
                }
            }
        });
    }

    /// <summary>Lists, for every band of rows, the triangles that show there, in their own order.</summary>
    private void Sort(int bands, int rows, int height, float half, float top)
    {
        var corners = _mesh.Corners;
        if (_starts.Length < bands + 1)
        {
            _starts = new int[bands + 1];
        }

        var counts = _starts.AsSpan(0, bands + 1);
        counts.Clear();
        Array.Clear(_shows);
        for (var t = 0; t < _rows.Length; t++)
        {
            var (a, b, c) = (_flat[corners[3 * t]], _flat[corners[(3 * t) + 1]], _flat[corners[(3 * t) + 2]]);
            // y runs down on the film, so a triangle that faces the camera turns against the clock there
            var area = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
            var low = Math.Max(0, (int)MathF.Ceiling((Math.Min(a.Y, Math.Min(b.Y, c.Y)) * half) + top - 0.5f));
            var high = Math.Min(height - 1, (int)MathF.Floor((Math.Max(a.Y, Math.Max(b.Y, c.Y)) * half) + top - 0.5f));
            var shows = low <= high && (area < 0 || (area > 0 && t >= _mesh.ClearFrom));
            _rows[t] = shows ? (low, high) : (0, -1);

            for (var i = low / rows; shows && i <= high / rows; i++)
            {
                counts[i + 1]++;
            }
        }

        for (var i = 0; i < bands; i++)
        {
            counts[i + 1] += counts[i];
        }

        if (_sorted.Length < counts[bands])
        {
            _sorted = new int[counts[bands] * 5 / 4];
        }

        Span<int> next = stackalloc int[bands];
        counts[..bands].CopyTo(next);
        for (var t = 0; t < _rows.Length; t++)
        {
            var (low, high) = _rows[t];
            for (var i = low / rows; high >= 0 && i <= high / rows; i++)
            {
                _sorted[next[i]++] = t;
            }
        }
    }

    private static (Vector3 Right, Vector3 Up, Vector3 Back) Axes(float yaw, float pitch)
    {
        var (sa, ca) = MathF.SinCos(yaw * MathF.PI / 180);
        var (sb, cb) = MathF.SinCos(pitch * MathF.PI / 180);
        var back = new Vector3(sa * cb, -ca * cb, sb);
        var right = new Vector3(ca, sa, 0);
        return (right, Vector3.Cross(back, right), back);
    }

    /// <summary>From the model to the studio: which way its axes point there once it's turned.</summary>
    private readonly record struct Turned(Vector3 X, Vector3 Y, Vector3 Z)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 Out(Vector3 v) => (X * v.X) + (Y * v.Y) + (Z * v.Z);

        public Vector3 In(Vector3 v) => new(Vector3.Dot(X, v), Vector3.Dot(Y, v), Vector3.Dot(Z, v));
    }

    /// <summary>Puts every corner where it is in the studio, and on the film.</summary>
    private Turned Place(float degrees)
    {
        var (right, up, back) = Axes(_view.Yaw, _view.Pitch);
        // Studio: x right, y away, z up. The model turns about its own upright axis first.
        var (s, c) = MathF.SinCos(degrees * MathF.PI / 180);
        Vector3 Studio(Vector3 v) => new(Vector3.Dot(v, right), -Vector3.Dot(v, back), Vector3.Dot(v, up));
        var turn = new Turned(Studio(new(c, s, 0)), Studio(new(-s, c, 0)), Studio(Vector3.UnitZ));
        var move = Studio(_pivot - _middle) * _scale;
        var far = 5 / _view.Fill * Lens;
        var points = _mesh.Points;
        for (var i = 0; i < points.Length; i++)
        {
            var p = (turn.Out(points[i] - _pivot) * _scale) + move;
            _seen[i] = p;
            var near = Lens / (p.Y + far);
            _flat[i] = (p.X * near, (-p.Z * near) + _down, p.Y);
        }

        return turn;
    }

    /// <summary>How far out of the frame it gets on a whole turn.</summary>
    private (float Left, float Top, float Right, float Bottom) Around()
    {
        // Every corner goes round a circle: on the film an ellipse, seen from the view's height
        var (low, high) = (new Vector2(float.MaxValue), new Vector2(float.MinValue));
        var (right, up, back) = Axes(_view.Yaw, _view.Pitch);
        var (sin, cos) = MathF.SinCos(_view.Pitch * MathF.PI / 180);
        var far = 5 / _view.Fill * Lens;
        var move = (_pivot - _middle) * _scale;
        var (x, y, z) = (Vector3.Dot(move, right), -Vector3.Dot(move, back), Vector3.Dot(move, up));
        foreach (var p in _mesh.Points)
        {
            var r = new Vector2(p.X - _pivot.X, p.Y - _pivot.Y).Length() * _scale;
            var tall = p.Z * _scale;
            var (near, deep) = (Lens / (y - (tall * sin) - (r * cos) + far), Lens / (y - (tall * sin) + (r * cos) + far));
            var middle = z + (tall * cos);
            low = Vector2.Min(low, new Vector2((x - r) * near, Math.Min(-(middle + (r * sin)) * near, -(middle + (r * sin)) * deep) + _down));
            high = Vector2.Max(high, new Vector2((x + r) * near, Math.Max(-(middle - (r * sin)) * near, -(middle - (r * sin)) * deep) + _down));
        }

        static float Out(float beyond) => Math.Max(0, (beyond - 1) / 2);
        return (Out(-low.X), Out(-low.Y), Out(high.X), Out(high.Y));
    }

    /// <summary>What falls on every corner that can be seen: each lamp, less what the model itself keeps away, and the room.</summary>
    private void Light(Turned turn)
    {
        var ways = ShapeMesh.Ways;
        var lamps = _light.Lamps;
        // How much each way counts for each lamp: the lamps stay, the model turns
        var shares = new float[lamps.Length][];
        for (var l = 0; l < lamps.Length; l++)
        {
            var to = turn.In(Vector3.Normalize(lamps[l].At));
            var share = Array.ConvertAll(ways, w => MathF.Exp(14 * (Vector3.Dot(w, to) - 1)));
            var all = share.Sum() * 255;
            shares[l] = Array.ConvertAll(share, s => s / all);
        }

        var eye = _eye;
        const int many = 2048;
        Parallel.For(0, (_seen.Length + many - 1) / many, part =>
        {
            Span<float> open = stackalloc float[32];
            var wide = MemoryMarshal.Cast<float, Vector<float>>(open);
            for (var i = part * many; i < Math.Min(_seen.Length, (part + 1) * many); i++)
            {
                if (!_shows[i])
                {
                    continue;
                }

                var p = _seen[i];
                var look = Vector3.Normalize(eye - p);
                var n = Facing(turn.Out(_mesh.Normals[i]), look);

                var free = _mesh.Openness.AsSpan(i * 32, 32);
                for (var w = 0; w < 32; w++)
                {
                    open[w] = free[w];
                }

                var sum = Vector3.Zero;
                for (var l = 0; l < lamps.Length; l++)
                {
                    var lamp = lamps[l];
                    var to = lamp.At - p;
                    var away = to.Length();
                    to /= away;
                    // A lamp with a size still reaches a little around the edge
                    var soft = lamp.Width / away;
                    var falls = Math.Max(0, (Vector3.Dot(n, to) + (soft * 0.5f)) / (1 + (soft * 0.5f)));
                    if (falls <= 0)
                    {
                        continue;
                    }

                    var share = MemoryMarshal.Cast<float, Vector<float>>(shares[l].AsSpan());
                    var got = Vector<float>.Zero;
                    for (var w = 0; w < share.Length; w++)
                    {
                        got += share[w] * wide[w];
                    }

                    sum += lamp.Flux * (falls * lamp.Towards(-to) / (away * away) * Vector.Sum(got));
                }

                _lit[i] = sum + (_light.Room(n.Z) * _sky[i]);

                // Whether the way a mirror image comes from is free
                var from = turn.In(Vector3.Reflect(-look, n));
                var (seen, whole) = (Vector<float>.Zero, Vector<float>.Zero);
                var wx = MemoryMarshal.Cast<float, Vector<float>>(WaysX);
                var wy = MemoryMarshal.Cast<float, Vector<float>>(WaysY);
                var wz = MemoryMarshal.Cast<float, Vector<float>>(WaysZ);
                for (var w = 0; w < wx.Length; w++)
                {
                    var d = Vector.Max(Vector<float>.Zero, (wx[w] * from.X) + (wy[w] * from.Y) + (wz[w] * from.Z));
                    d *= d;
                    d *= d;
                    d *= d;
                    seen += d * wide[w];
                    whole += d;
                }

                _mirrors[i] = Vector.Sum(seen) / (Vector.Sum(whole) * 255);
            }
        });
    }

    /// <summary>At a sharp edge a corner's direction can point just away from the camera, though what it belongs to is seen: then as good as sideways.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector3 Facing(Vector3 n, Vector3 look) => Vector3.Dot(n, look) is var f && f < 0 ? Vector3.Normalize(n - (look * f)) : n;

    private static float[] SkyOf(ShapeMesh mesh)
    {
        var ways = ShapeMesh.Ways;
        var sky = new float[mesh.Points.Length];
        Parallel.For(0, sky.Length, i =>
        {
            var (sum, all) = (0f, 0f);
            for (var w = 0; w < ways.Length; w++)
            {
                var d = Math.Max(0, Vector3.Dot(ways[w], mesh.Normals[i]));
                sum += d * mesh.Openness[(i * ways.Length) + w];
                all += d;
            }

            sky[i] = sum / (all * 255);
        });
        return sky;
    }

    /// <summary>Finds, for every sample of some rows, the triangle in front.</summary>
    private void Cover(int band, int from, int to, int w, float half, float left, float top)
    {
        var clears = _mesh.ClearFrom < _mesh.PartOf.Length;
        _first.AsSpan(from * w, (to - from) * w).Fill(-1);
        _depth.AsSpan(from * w, (to - from) * w).Fill(float.MaxValue);
        if (clears)
        {
            _front.AsSpan(from * w, (to - from) * w).Fill(-1);
            _back.AsSpan(from * w, (to - from) * w).Fill(-1);
            _frontDepth.AsSpan(from * w, (to - from) * w).Fill(float.MaxValue);
            _backDepth.AsSpan(from * w, (to - from) * w).Fill(float.MaxValue);
        }

        var corners = _mesh.Corners;
        var partOf = _mesh.PartOf;
        var touch = 0.12f * _scale;
        _spans.AsSpan(from, to - from).Fill((w, -1));
        foreach (var t in _sorted.AsSpan(_starts[band].._starts[band + 1]))
        {
            var (low, high) = _rows[t];
            low = Math.Max(low, from);
            high = Math.Min(high, to - 1);

            var (a, b, c) = (_flat[corners[3 * t]], _flat[corners[(3 * t) + 1]], _flat[corners[(3 * t) + 2]]);
            var area = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
            var clear = t >= _mesh.ClearFrom;
            var part = partOf[t];
            var (mine, depths) = !clear ? (_first, _depth) : area < 0 ? (_front, _frontDepth) : (_back, _backDepth);
            var (ax, ay, bx, by, cx, cy) = ((a.X * half) + left - 0.5f, (a.Y * half) + top - 0.5f, (b.X * half) + left - 0.5f, (b.Y * half) + top - 0.5f,
                (c.X * half) + left - 0.5f, (c.Y * half) + top - 0.5f);
            var x0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ax, Math.Min(bx, cx))));
            var x1 = Math.Min(w - 1, (int)MathF.Floor(Math.Max(ax, Math.Max(bx, cx))));
            if (x0 > x1)
            {
                continue;
            }

            var over = 1 / (((bx - ax) * (cy - ay)) - ((by - ay) * (cx - ax)));
            var (ubx, uby, ucx, ucy) = ((cy - ay) * over, -(cx - ax) * over, -(by - ay) * over, (bx - ax) * over);
            var slope = (ubx * (b.Depth - a.Depth)) + (ucx * (c.Depth - a.Depth));
            for (var y = low; y <= high; y++)
            {
                var (dx, dy) = (x0 - ax, y - ay);
                var ub = (dx * ubx) + (dy * uby);
                var uc = (dx * ucx) + (dy * ucy);
                var depth = a.Depth + (ub * (b.Depth - a.Depth)) + (uc * (c.Depth - a.Depth));
                var row = y * w;
                ref var span = ref _spans[y];
                span = (Math.Min(span.From, x0), Math.Max(span.To, x1));
                for (var x = x0; x <= x1; x++, ub += ubx, uc += ucx, depth += slope)
                {
                    if (ub < -1e-4f || uc < -1e-4f || ub + uc > 1.0001f || depth >= depths[row + x] + touch)
                    {
                        continue;
                    }

                    // Where two parts touch, the later one is in front
                    if (depth < depths[row + x] || (mine[row + x] is >= 0 and var before && partOf[before] != part))
                    {
                        depths[row + x] = depth;
                        mine[row + x] = t;
                    }
                }
            }
        }

        Note(_first.AsSpan(from * w, (to - from) * w));
        if (clears)
        {
            Note(_front.AsSpan(from * w, (to - from) * w));
            Note(_back.AsSpan(from * w, (to - from) * w));
        }
    }

    /// <summary>Notes the corners of the triangles that are in front somewhere: only those need light.</summary>
    private void Note(ReadOnlySpan<int> samples)
    {
        var last = -1;
        foreach (var t in samples)
        {
            if (t != last && t >= 0)
            {
                (_shows[_mesh.Corners[3 * t]], _shows[_mesh.Corners[(3 * t) + 1]], _shows[_mesh.Corners[(3 * t) + 2]]) = (true, true, true);
            }

            last = t;
        }
    }

    private uint Pixel(int px, int py, int w, int fine, float half, float left, float top, in Turned turn)
    {
        var clears = _mesh.ClearFrom < _mesh.PartOf.Length;
        var (sum, alpha) = (Vector3.Zero, 0f);
        var (last, lastDepth, lastColour) = (-1, 0f, Vector3.Zero);
        for (var j = 0; j < fine; j++)
        {
            for (var i = 0; i < fine; i++)
            {
                var (x, y) = ((px * fine) + i, (py * fine) + j);
                var at = (y * w) + x;
                var t = _first[at];
                var (colour, cover) = (Vector3.Zero, 0f);
                if (t >= 0)
                {
                    // One look per pixel does, unless something else begins inside it
                    if (last < 0 || _mesh.PartOf[t] != _mesh.PartOf[last] || Math.Abs(_depth[at] - lastDepth) > 0.12f)
                    {
                        lastColour = Shade(t, x, y, half, left, top, turn, half / fine, out _);
                        (last, lastDepth) = (t, _depth[at]);
                    }

                    (colour, cover) = (lastColour, 1);
                }

                if (clears)
                {
                    for (var side = 0; side < 2; side++)
                    {
                        var (which, depths) = side == 0 ? (_back, _backDepth) : (_front, _frontDepth);
                        if (which[at] >= 0 && depths[at] < _depth[at])
                        {
                            var shine = Shade(which[at], x, y, half, left, top, turn, half / fine, out var solid);
                            colour = shine + (colour * (1 - solid));
                            cover = solid + (cover * (1 - solid));
                        }
                    }
                }

                sum += colour;
                alpha += cover;
            }
        }

        if (alpha <= 0)
        {
            return 0;
        }

        // The film works on the light itself, and only then is the edge mixed with what is behind it
        var share = alpha / (fine * fine);
        var film = _light.Deepen(sum / alpha);
        var a = (uint)((share * 255) + 0.5f);
        return (a << 24) | (Film.Of(film.X, share) << 16) | (Film.Of(film.Y, share) << 8) | Film.Of(film.Z, share);
    }

    /// <summary>The light that comes from a triangle at a sample.</summary>
    private Vector3 Shade(int t, int x, int y, float half, float left, float top, in Turned turn, float pixels, out float solid)
    {
        var (ia, ib, ic) = (_mesh.Corners[3 * t], _mesh.Corners[(3 * t) + 1], _mesh.Corners[(3 * t) + 2]);
        var (a, b, c) = (_flat[ia], _flat[ib], _flat[ic]);
        var (fx, fy) = ((x + 0.5f - left) / half, (y + 0.5f - top) / half);
        var over = 1 / (((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X)));
        var ub = Math.Clamp((((fx - a.X) * (c.Y - a.Y)) - ((fy - a.Y) * (c.X - a.X))) * over, 0, 1);
        var uc = Math.Clamp((((b.X - a.X) * (fy - a.Y)) - ((b.Y - a.Y) * (fx - a.X))) * over, 0, 1 - ub);
        var ua = 1 - ub - uc;

        var own = (_mesh.Points[ia] * ua) + (_mesh.Points[ib] * ub) + (_mesh.Points[ic] * uc);
        var flat = Vector3.Normalize((_mesh.Normals[ia] * ua) + (_mesh.Normals[ib] * ub) + (_mesh.Normals[ic] * uc));
        var point = (_seen[ia] * ua) + (_seen[ib] * ub) + (_seen[ic] * uc);
        var perMillimetre = pixels * _scale / 5 * _view.Fill;
        var spot = new Spot
        {
            Own = own, Flat = flat, Smooth = turn.Out(flat), Look = Vector3.Normalize(_eye - point), PerMillimetre = perMillimetre,
            Lit = (_lit[ia] * ua) + (_lit[ib] * ub) + (_lit[ic] * uc),
            Free = (_mirrors[ia] * ua) + (_mirrors[ib] * ub) + (_mirrors[ic] * uc),
            Open = (_sky[ia] * ua) + (_sky[ib] * ub) + (_sky[ic] * uc),
        };
        var which = _mesh.PartOf[t];
        var part = _mesh.Parts[which];
        var painted = part.Painted;
        if (painted.Count == 0)
        {
            return Shade(_coats[part.Material], spot, turn, out solid);
        }

        // The painted places, each with the fine line where it's let in. What a later one covers whole isn't worked out.
        var marks = (_mesh.Marks[ia] * ua) + (_mesh.Marks[ib] * ub) + (_mesh.Marks[ic] * uc);
        var first = -1;
        for (var i = painted.Count - 1; i >= 0; i--)
        {
            var r = marks[i];
            if (Math.Abs(r) < _near)
            {
                // Between the corners the edge runs where the shape says, not in a straight line
                marks[i] = r = _mesh.Places[which][i].At(Vector3.Transform(own, _mesh.Back[which]), _scratch ??= new float[128 * ShapeField.Batch]);
            }

            if (0.5f - (r * perMillimetre) >= 1 && _coats[painted[i].Material].Clear <= 0 && _coats[part.Material].Clear <= 0)
            {
                first = i;
                break;
            }
        }

        solid = 1;
        var light = first < 0 ? Shade(_coats[part.Material], spot, turn, out solid) : Vector3.Zero;
        for (var i = Math.Max(first, 0); i < painted.Count; i++)
        {
            var inside = Math.Clamp(0.5f - (marks[i] * perMillimetre), 0, 1);
            if (inside > 0)
            {
                var paint = Shade(_coats[painted[i].Material], spot, turn, out var covers); // a clear plate leaves what is under it
                light = Vector3.Lerp(light, paint + (light * (1 - covers)), inside);
            }

            if (painted[i].LetIn)
            {
                var line = Math.Clamp(((Gap - Math.Abs(marks[i])) * perMillimetre) + 0.5f, 0, 1) * Math.Min(1, 2 * Gap * perMillimetre);
                light *= 1 - (line * 0.8f);
            }
        }

        return light;
    }

    /// <summary>A place on the model that is seen, and what falls on it: the same whatever it's made of.</summary>
    private struct Spot
    {
        public Vector3 Own, Flat, Smooth, Look, Lit;
        public float Free, Open, PerMillimetre;
    }

    /// <summary>A material, with everything about it that is the same all over the model worked out.</summary>
    private sealed class Coat
    {
        public Coat(ShapeMaterial m)
        {
            Rough = Math.Max(m.Rough, 0.06f);
            (Skin, Grain, Clear, Soft, Lacquer, Metal, Color) = (m.Skin, m.Grain, m.Clear, m.Soft, m.Coat, m.Metal, m.Color);
            Glow = m.Color * m.Glow;
            Middle = m.HoleAxis;
            // The fine texture tilts the surface a little, never finer than the picture can show
            (Size, Fine) = m.Skin switch
            {
                Skin.Rubber => (0.35f, 1.4f), Skin.Leather => (0.42f, 1.7f), Skin.Fabric => (0.30f, 1.2f), Skin.Metal => (0.16f, 1.2f), Skin.Spun => (0.16f, 1.2f), _ => (0.24f, 1.35f),
            };
            Stretch = m.Skin == Skin.Metal ? new Vector3(0.10f, 0.10f, 2.4f) : Vector3.One;
            Texture = m.Skin is Skin.Mesh or Skin.Spun || m.Grain <= 0.02f ? null : m.Skin == Skin.Leather ? Solids.Grain.Cells : Solids.Grain.Noise;
            HoleU = m.Skin == Skin.Mesh ? Vector3.Normalize(Vector3.Cross(Math.Abs(m.HoleAxis.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX, m.HoleAxis)) : default;
            HoleV = Vector3.Cross(m.HoleAxis, HoleU);
            // How much a surface throws back by itself, and how much more at its edge (Karis' fit for rough surfaces)
            R0 = 1 - Rough;
            R1 = 0.0425f - (0.0275f * Rough);
            R2 = 1.04f - (0.572f * Rough);
            R3 = (0.022f * Rough) - 0.04f;
            Mirror = StudioLight.LevelFor(Rough);
        }

        public readonly Skin Skin;
        public readonly Vector3 Color, Glow, Stretch, HoleU, HoleV, Middle;
        public readonly Vector4[]? Texture;
        public readonly float Rough, Grain, Clear, Soft, Lacquer, Metal, Size, Fine, R0, R1, R2, R3;
        public readonly (int Level, float Share) Mirror;
    }

    private static readonly (int Level, float Share) Polished = StudioLight.LevelFor(0.06f);

    /// <summary>The light that comes from a spot when it's made of <paramref name="m"/>.</summary>
    private Vector3 Shade(Coat m, in Spot spot, in Turned turn, out float solid)
    {
        var (own, look, smooth) = (spot.Own, spot.Look, spot.Smooth);
        var colour = m.Color;
        var n = smooth;
        if (m.Texture is { } texture)
        {
            var wave = 1 / Math.Max(m.Size, m.Fine / spot.PerMillimetre);
            var tilt = Grain.At(texture, own * m.Stretch * wave);
            tilt -= spot.Flat * Vector3.Dot(tilt, spot.Flat);
            n = turn.Out(Vector3.Normalize(spot.Flat - (tilt * (m.Grain * 0.55f))));
        }
        else if (m.Skin == Skin.Mesh)
        {
            // Round holes in rows, seen from the axis
            var cell = 1 / Math.Max(0.62f, 4.2f / spot.PerMillimetre);
            var (hx, hy) = ((Vector3.Dot(own, m.HoleU) * cell) + 1000, (Vector3.Dot(own, m.HoleV) * cell) + 1000);
            (hx, hy) = (hx - (int)hx - 0.5f, hy - (int)hy - 0.5f);
            colour *= Math.Clamp((MathF.Sqrt((hx * hx) + (hy * hy)) - 0.26f) / 0.10f, 0.02f, 1);
        }

        var facing = Vector3.Dot(n, look);
        if (facing < 0 && m.Clear > 0)
        {
            (n, smooth, facing) = (-n, -smooth, -facing); // the inside of clear plastic
        }
        else
        {
            (n, smooth) = (Facing(n, look), Facing(smooth, look));
        }

        facing = Math.Clamp(facing, 0.02f, 1);
        var free = spot.Free;
        var shine = m.Skin == Skin.Spun ? Spun(m, spot, turn, n, look) : _light.Mirror(Mirrored(look, n), m.Mirror);
        if (m.Clear > 0)
        {
            var edge = 0.04f + (0.96f * Pow5(1 - facing));
            // Towards its edges it bends the light away: what is seen there is the dark of the room
            solid = Math.Clamp(0.04f + edge + MathF.Pow(1 - facing, 2.5f), 0, 1);
            return (shine * edge) + (m.Color * _light.Room(0) * 0.10f);
        }

        solid = 1;
        // The grain catches the lamps too: tilted towards the key light it's a little brighter
        var lit = spot.Lit * (1 + (Vector3.Dot(n - smooth, KeyLight) * 0.9f));
        // Light that got in between pale parts comes out again, tinted by them
        var paint = colour * (1 - m.Metal);
        lit += lit * paint * ((1 - spot.Open) * 0.5f);
        if (m.Soft > 0)
        {
            lit = Vector3.Lerp(lit, _light.Room(0.2f) * 1.6f, m.Soft * 0.25f); // silicone lets some light through
        }

        var bare = Vector3.Lerp(new Vector3(0.04f), colour, m.Metal);
        var rim = (Math.Min(m.R0 * m.R0, MathF.Exp(-6.43f * facing)) * m.R0) + m.R1;
        var back = (bare * ((-1.04f * rim) + m.R2)) + new Vector3((1.04f * rim) + m.R3);
        var result = (paint * lit * (1 - back.X)) + (shine * back * free);
        if (m.Skin is Skin.Leather or Skin.Fabric)
        {
            result += lit * (0.35f * Pow5(1 - facing));
        }

        if (m.Lacquer > 0)
        {
            var clearEdge = Math.Clamp(Vector3.Dot(smooth, look), 0.02f, 1);
            var lacquer = m.Lacquer * (0.04f + (0.96f * Pow5(1 - clearEdge)));
            result = (result * (1 - lacquer)) + (_light.Mirror(Mirrored(look, smooth), Polished) * (lacquer * free));
        }

        return result + m.Glow;
    }

    /// <summary>
    /// Metal turned on a lathe, its middle at <see cref="Coat.Middle"/> and its face to the front. Every groove runs round the
    /// middle and throws the light to both sides of itself, so the lamps show as rays that go round with the eye.
    /// </summary>
    private Vector3 Spun(Coat m, in Spot spot, in Turned turn, Vector3 n, Vector3 look)
    {
        var (x, z) = (spot.Own.X - m.Middle.X, spot.Own.Z - m.Middle.Z);
        var far = MathF.Sqrt((x * x) + (z * z));
        if (far < 1e-3f)
        {
            return _light.Mirror(Mirrored(look, n), m.Mirror);
        }

        var across = turn.Out(new Vector3(x / far, 0, z / far));
        var sum = Vector3.Zero;
        for (var i = -3; i <= 3; i++)
        {
            sum += _light.Mirror(Mirrored(look, Vector3.Normalize(n + (across * (i * 0.13f)))), m.Mirror) * SpunShare[i + 3];
        }

        // Fine rings, as far as the picture can show them
        var ring = MathF.Sin(far * 9) * Math.Clamp((spot.PerMillimetre - 3) / 8, 0, 1);
        return sum * (1 + (0.05f * ring));
    }

    private static readonly float[] SpunShare = [0.07f, 0.13f, 0.19f, 0.22f, 0.19f, 0.13f, 0.07f];

    /// <summary>Where the light comes from that a surface facing <paramref name="n"/> sends to the camera.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector3 Mirrored(Vector3 look, Vector3 n) => (n * (2 * Vector3.Dot(n, look))) - look;

    /// <summary>Half as wide as the gap around a piece that is let in, in millimetres.</summary>
    private const float Gap = 0.09f;

    [ThreadStatic]
    private static float[]? _scratch;

    private static readonly Vector3 KeyLight = Vector3.Normalize(new Vector3(-11, -11, 12));

    private static float Pow5(float v) => v * v * v * v * v;

    /// <summary>The film's answer to light: straight up to a knee, then a soft shoulder, and the screen's own curve.</summary>
    private static class Film
    {
        private const int Steps = 4096;
        private const float Most = 6;
        private static readonly float[] Curve = Make();

        public static uint Of(float light, float share)
        {
            var at = MathF.Sqrt(Math.Clamp(light, 0, Most - 0.01f) / Most) * Steps;
            var i = (int)at;
            var v = Curve[i] + ((Curve[i + 1] - Curve[i]) * (at - i));
            return (uint)((v * share) + 0.5f);
        }

        private static float[] Make()
        {
            const float knee = 0.55f;
            var curve = new float[Steps + 2];
            for (var i = 0; i < curve.Length; i++)
            {
                var x = (float)i / Steps;
                x = x * x * Most;
                x = x < knee ? x : knee + ((1 - knee) * (1 - MathF.Exp(-(x - knee) / (1 - knee))));
                curve[i] = 255 * Math.Clamp(x <= 0.0031308f ? x * 12.92f : (1.055f * MathF.Pow(x, 1 / 2.4f)) - 0.055f, 0, 1);
            }

            return curve;
        }
    }
}
