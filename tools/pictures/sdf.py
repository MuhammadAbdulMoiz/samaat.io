"""Signed distance shapes in millimetres. x is right, y goes away from the camera, z is up.

A shape is a function from an (n, 3) array of points to n distances. Rounded, blended bodies are easy this way,
and one body can be cut into parts that fit each other exactly (a lid and its case, a face plate and its bud).

Every shape also remembers how it was made (`tree`): recipes.py writes that down, and the app builds the same shape from
it (src/Samaat.UI/Solids/Shape.cs). A new kind of shape needs its line there too.
"""
import functools
import inspect

import numpy as np

F = np.float32


def shape(make):
    """Marks a function that makes a shape: the result keeps its name and what it was made from."""
    given = inspect.signature(make)

    @functools.wraps(make)
    def made(*args, **more):
        f = make(*args, **more)
        said = given.bind(*args, **more)
        said.apply_defaults()
        f.tree = (make.__name__, [a for v in said.arguments.values() for a in (v if isinstance(v, tuple) and v and callable(v[0]) else (v,))])
        return f
    made.makes_shape = True
    return made


def _v(a):
    return np.asarray(a, F)


def _len(p):
    return np.sqrt(np.einsum("ij,ij->i", p, p))


def once(f):
    """Remembers the last answers: a body is asked again for every piece let into it, at the same points."""
    seen = []

    def g(p):
        for q, d in seen:
            if q is p:
                return d
        d = f(p)
        seen.append((p, d))
        del seen[:-2]
        return d
    return g


@shape
def ellipsoid(centre, radii):
    c, r = _v(centre), _v(radii)

    def f(p):
        q = (p - c) / r
        k0 = _len(q)
        k1 = _len(q / r)
        return k0 * (k0 - 1) / np.maximum(k1, 1e-6)
    return f


@shape
def sphere(centre, radius):
    c = _v(centre)
    return lambda p: _len(p - c) - F(radius)


@shape
def box(centre, half, radius):
    """A box with rounded edges; half is the outer half size."""
    c, r = _v(centre), F(min(radius, *half))
    h = _v(half) - r

    def f(p):
        q = np.abs(p - c) - h
        return _len(np.maximum(q, 0)) + np.minimum(q.max(axis=1), 0) - r
    return f


@shape
def superbox(centre, half, power=4.0):
    """Between an ellipsoid (2) and a box (large): the soft pebble most cases are."""
    c, h = _v(centre), _v(half)
    n = F(power)

    def f(p):
        q = np.abs((p - c) / h) + 1e-6
        s = (q ** n).sum(axis=1)
        k = s ** (1 / n)
        g = (q ** (n - 1)) / h * (s ** (1 / n - 1))[:, None]
        return (k - 1) / np.maximum(_len(g), 1e-4)
    return once(f)


@shape
def slab2(centre, half, depth, power=5.0, edge=2.0):
    """A plate with a superellipse outline in x and z, and rounded edges."""
    c, h = _v(centre), _v(half)[[0, 2]]
    n, e = F(power), F(edge)

    def f(p):
        q = np.abs((p[:, [0, 2]] - c[[0, 2]]) / (h - e)) + 1e-6
        s = (q ** n).sum(axis=1)
        g = (q ** (n - 1)) / (h - e) * (s ** (1 / n - 1))[:, None]
        d = (s ** (1 / n) - 1) / np.maximum(_len(g), 1e-4)
        w = np.stack([d, np.abs(p[:, 1] - c[1]) - (F(depth) - e)], 1)
        return _len(np.maximum(w, 0)) + np.minimum(w.max(axis=1), 0) - e
    return once(f)


@shape
def plate(centre, half, depth, corner, edge=1.0):
    """A plate with straight sides and round corners in x and z, and rounded edges."""
    c, h = _v(centre), _v(half)[[0, 2]]
    r = F(min(corner, *h))
    e = F(min(edge, depth))

    def f(p):
        q = np.abs(p[:, [0, 2]] - c[[0, 2]]) - (h - r)
        d = _len(np.maximum(q, 0)) + np.minimum(q.max(axis=1), 0) - r + e
        w = np.stack([d, np.abs(p[:, 1] - c[1]) - (F(depth) - e)], 1)
        return _len(np.maximum(w, 0)) + np.minimum(w.max(axis=1), 0) - e
    return f


@shape
def capsule(a, b, ra, rb=None):
    """A round bar from a to b; its radius may change along the way."""
    a, b = _v(a), _v(b)
    rb = ra if rb is None else rb
    ab = b - a
    L = float(ab @ ab)

    def f(p):
        pa = p - a
        t = np.clip(pa @ ab / L, 0, 1)
        return _len(pa - t[:, None] * ab) - (F(ra) + (F(rb) - F(ra)) * t)
    return f


@shape
def cylinder(a, b, radius, edge=0.5):
    a, b = _v(a), _v(b)
    ab = b - a
    L = float(np.sqrt(ab @ ab))
    n = ab / F(L)
    mid = (a + b) / 2

    def f(p):
        q = p - mid
        t = q @ n
        rad = _len(q - t[:, None] * n)
        w = np.stack([rad - (radius - edge), np.abs(t) - (L / 2 - edge)], 1)
        return _len(np.maximum(w, 0)) + np.minimum(w.max(axis=1), 0) - F(edge)
    return f


@shape
def torus(centre, axis, big, small):
    c, n = _v(centre), _v(axis)
    n = n / np.sqrt(n @ n)

    def f(p):
        q = p - c
        t = q @ n
        rad = _len(q - t[:, None] * n)
        return np.sqrt((rad - F(big)) ** 2 + t ** 2) - F(small)
    return f


@shape
def path(points, radius, radii=None, flat=None):
    """A bar along a line of points (a hook, a cable, a headband). flat=(axis, factor) squashes its section."""
    pts = _v(points)
    r = _v(radii) if radii is not None else np.full(len(pts), radius, F)

    def f(p):
        best = np.full(len(p), 1e9, F)
        for i in range(len(pts) - 1):
            a, ab = pts[i], pts[i + 1] - pts[i]
            pa = p - a
            t = np.clip(pa @ ab / F(max(float(ab @ ab), 1e-9)), 0, 1)
            d = pa - t[:, None] * ab
            if flat is not None:
                axis = _v(flat[0])
                d = d + (d @ axis)[:, None] * axis * F(1 / flat[1] - 1)
            best = np.minimum(best, _len(d) - (r[i] + (r[i + 1] - r[i]) * t))
        return best
    return f


@shape
def ink(lines, width):
    """Lettering seen from the front: lines of (x, z) points, each drawn this wide, and as deep as one likes.

    Further than 1.5 from the box around them it's the way to that box: the app doesn't ask every line there."""
    every = np.concatenate([np.asarray(line, float) for line in lines])
    low, high = _v(every.min(0)), _v(every.max(0))

    def f(p):
        best = np.full(len(p), 1e9, F)
        for line in lines:
            q = _v(line)
            for a, b in zip(q[:-1], q[1:]):
                ab = b - a
                pa = p[:, [0, 2]] - a
                t = np.clip(pa @ ab / F(max(float(ab @ ab), 1e-9)), 0, 1)
                best = np.minimum(best, _len(pa - t[:, None] * ab))
        out = np.maximum(np.maximum(low - p[:, [0, 2]], p[:, [0, 2]] - high), 0)
        return np.where((out < 1.5).all(1), best - F(width / 2), _len(out))
    return f


def smooth_path(points, n=12):
    """Catmull-Rom through the points, so a few points make a smooth line."""
    p = np.asarray(points, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for i in range(1, len(p) - 2):
        for t in np.linspace(0, 1, n, endpoint=False):
            a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    out.append(p[-2])
    return np.array(out)


@shape
def half(normal, offset):
    """Everything on the side the normal points away from."""
    n = _v(normal)
    n = n / np.sqrt(n @ n)
    return lambda p: p @ n - F(offset)


@shape
def union(*fs):
    return lambda p: np.minimum.reduce([f(p) for f in fs])


@shape
def blend(k, *fs):
    """A union whose joints are filled with a fillet of about k."""
    def f(p):
        d = fs[0](p)
        for g in fs[1:]:
            e = g(p)
            h = np.maximum(F(k) - np.abs(d - e), 0) / F(k)
            d = np.minimum(d, e) - h * h * F(k) / 4
        return d
    return once(f)


@shape
def both(*fs):
    return lambda p: np.maximum.reduce([f(p) for f in fs])


@shape
def cut(f, *gs):
    return lambda p: np.maximum.reduce([f(p)] + [-g(p) for g in gs])


@shape
def soft_cut(k, f, g):
    def h(p):
        d, e = f(p), -g(p)
        m = np.maximum(F(k) - np.abs(d - e), 0) / F(k)
        return np.maximum(d, e) + m * m * F(k) / 4
    return h


@shape
def soft_both(k, f, g):
    """What f and g share, with the edge between them rounded off."""
    return soft_cut(k, f, lambda p: -g(p))


@shape
def grow(f, r):
    return lambda p: f(p) - F(r)


@shape
def shell(f, t):
    """The skin of f, t thick, inwards."""
    return lambda p: np.maximum(f(p), -f(p) - F(t))


@shape
def outside(f, deep):
    """Everything deeper than this inside f is left out: what remains is the space around it and its outermost skin."""
    return lambda p: -f(p) - F(deep)


@shape
def squash(f, flat):
    """Thinner from front to back."""
    k = _v((1, 1 / flat, 1))
    return lambda p: f(p * k) * F(flat)


@shape
def dome(base, axis, size, oval):
    """A silicone tip without its hole: a profile turned around the axis."""
    at, a = _v(base), _v(axis)

    def f(p):
        q = p - at
        t = q @ a
        side = q - t[:, None] * a
        rho = np.sqrt((side ** 2).sum(1)) if oval == 1 else np.sqrt(side[:, 0] ** 2 + side[:, 1] ** 2 + (side[:, 2] / F(oval)) ** 2)
        k = np.sqrt((np.maximum(t, 0) / F(7.2 * size)) ** 2 + (rho / F(6.1 * size)) ** 2 + (np.minimum(t, 0) / F(1.6 * size)) ** 2)
        return (k - 1) * F(5.0 * size)
    return f


@shape
def strap(points, half_width, half_thick):
    """A flat strap along points in the x and z plane: wide along y, thin across."""
    pp, w, h = _v(points), F(half_width), F(half_thick)

    def f(p):
        best = np.full(len(p), 1e9, F)
        yy = np.maximum(np.abs(p[:, 1]) - (w - h), 0)
        for i in range(len(pp) - 1):
            a, ab = pp[i], pp[i + 1] - pp[i]
            pa = (p - a) * _v([1, 0, 1])
            t = np.clip(pa @ ab / F(ab @ ab), 0, 1)
            d = pa - t[:, None] * ab
            best = np.minimum(best, (d ** 2).sum(1))
        return np.sqrt(best + yy ** 2) - h
    return f


@shape
def earcup(centre, half_deep, half_y, half_z, edge, power):
    """A headphone's cup, lying on its side: a superellipse outline in y and z, half_deep thick along x, with round edges."""
    c, h2, e = _v(centre), _v((half_y - edge, half_z - edge)), F(edge)
    hx, n = F(half_deep), F(power)

    def f(p):
        q = np.abs((p[:, [1, 2]] - c[[1, 2]]) / h2) + 1e-6
        k = (q ** n).sum(1)
        g = (q ** (n - 1)) / h2 * (k ** (1 / n - 1))[:, None]
        d = (k ** (1 / n) - 1) / np.maximum(_len(g), 1e-4)
        w = np.stack([d, np.abs(p[:, 0] - c[0]) - (hx - e)], 1)
        return _len(np.maximum(w, 0)) + np.minimum(w.max(1), 0) - e
    return f


@shape
def ribs(f, across, period, height, centre, radius):
    """Shallow ribs over a part of f: they run square to `across`, and are gone at `radius` from the centre."""
    a, c = _v(across), _v(centre)

    def g(p):
        t = (p @ a) / F(period)
        t = t - np.floor(t)
        rise = np.where(t < 0.68, t / F(0.68), (1 - t) / F(0.32))
        near = np.clip(F(1.6) * (1 - _len(p - c) / F(radius)), 0, 1)
        return f(p) - F(height) * rise * rise * (3 - 2 * rise) * near * near * (3 - 2 * near)
    return g


@shape
def move(f, by):
    b = _v(by)
    return lambda p: f(p - b)


def matrix(axis, degrees):
    x, y, z = np.asarray(axis, float) / np.linalg.norm(axis)
    a = np.radians(degrees)
    c, s, t = np.cos(a), np.sin(a), 1 - np.cos(a)
    return np.array([[t * x * x + c, t * x * y - s * z, t * x * z + s * y],
                     [t * x * y + s * z, t * y * y + c, t * y * z - s * x],
                     [t * x * z - s * y, t * y * z + s * x, t * z * z + c]])


@shape
def turn(f, axis, degrees, about=(0, 0, 0)):
    m, c = matrix(axis, degrees).astype(F), _v(about)
    return lambda p: f((p - c) @ m + c)


@shape
def flip(f):
    """The mirror image: a left piece becomes a right one."""
    s = _v([-1, 1, 1])
    return lambda p: f(p * s)
