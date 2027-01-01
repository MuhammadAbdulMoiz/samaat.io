"""Models measured one by one from pictures of the real thing: their proportions, how the parts meet, the colours, and the name on them.

A part is (shape, material, [(how, place, material), …]): what is painted on it says so itself, "~" for a skin and "+" for a
piece let in with a fine gap (see recipes.py). The maker's name is set in plain strokes of our own (`word`), where the real
one has it; no logo and no maker's lettering is traced. Only the app draws these: studio.py has no part in them.
"""
import numpy as np
from sdf import *
from shapes import FINISH, eartip, grille_of, luminance, mat, paint, silicone, unit


# ---- lettering -----------------------------------------------------------------------------------------------------

def _arc(x, z, r, a, b, n=9, tall=None):
    t = np.radians(np.linspace(a, b, n))
    return [(x + r * np.cos(v), z + (tall or r) * np.sin(v)) for v in t]


LETTERS = {  # how wide, and its strokes: 1 is the height of a capital
    "A": (0.74, [[(0, 0), (0.37, 1), (0.74, 0)], [(0.14, 0.32), (0.60, 0.32)]]),
    "B": (0.66, [[(0, 0), (0, 1), (0.36, 1), *_arc(0.36, 0.765, 0.235, 90, -90, 7), (0, 0.53)], [(0.36, 0.53), *_arc(0.38, 0.265, 0.265, 90, -90, 7), (0, 0)]]),
    "E": (0.62, [[(0.62, 1), (0, 1), (0, 0), (0.62, 0)], [(0, 0.5), (0.54, 0.5)]]),
    "G": (0.80, [[*_arc(0.44, 0.5, 0.44, 48, 350, 19, 0.5), (0.48, 0.44)]]),
    "H": (0.70, [[(0, 0), (0, 1)], [(0.70, 0), (0.70, 1)], [(0, 0.52), (0.70, 0.52)]]),
    "I": (0.0, [[(0, 0), (0, 1)]]),
    "J": (0.50, [[(0.50, 1), (0.50, 0.26), *_arc(0.25, 0.26, 0.25, 0, -170, 9)]]),
    "L": (0.56, [[(0, 1), (0, 0), (0.56, 0)]]),
    "M": (0.84, [[(0, 0), (0, 1), (0.42, 0.18), (0.84, 1), (0.84, 0)]]),
    "N": (0.72, [[(0, 0), (0, 1), (0.72, 0), (0.72, 1)]]),
    "O": (0.88, [[*_arc(0.44, 0.5, 0.44, 0, 360, 25, 0.5)]]),
    "P": (0.64, [[(0, 0), (0, 1), (0.37, 1), *_arc(0.37, 0.72, 0.27, 90, -90, 7, 0.28), (0, 0.44)]]),
    "R": (0.66, [[(0, 0), (0, 1), (0.38, 1), *_arc(0.38, 0.74, 0.26, 90, -90, 7), (0, 0.48)], [(0.36, 0.48), (0.66, 0)]]),
    "S": (0.58, [[*_arc(0.30, 0.755, 0.245, 35, 270, 9), *_arc(0.28, 0.255, 0.255, 90, -145, 9)]]),
    "T": (0.68, [[(0, 1), (0.68, 1)], [(0.34, 1), (0.34, 0)]]),
    "U": (0.70, [[(0, 1), (0, 0.34), *_arc(0.35, 0.34, 0.35, 190, 350, 11), (0.70, 1)]]),
    "W": (1.10, [[(0, 1), (0.28, 0), (0.55, 0.9), (0.82, 0), (1.10, 1)]]),
    "Y": (0.72, [[(0, 1), (0.36, 0.48), (0.72, 1)], [(0.36, 0.48), (0.36, 0)]]),
    "Z": (0.68, [[(0, 1), (0.66, 1), (0, 0), (0.68, 0)]]),
    "a": (0.50, [[*_arc(0.25, 0.33, 0.25, 0, 360, 17, 0.33)], [(0.50, 0.66), (0.50, 0)]]),
    "c": (0.50, [[*_arc(0.29, 0.33, 0.29, 48, 312, 13, 0.33)]]),
    "d": (0.54, [[*_arc(0.27, 0.33, 0.27, 0, 360, 17, 0.33)], [(0.54, 1), (0.54, 0)]]),
    "e": (0.54, [[(0.02, 0.35), (0.54, 0.35), *_arc(0.28, 0.33, 0.27, 5, 315, 15, 0.33)]]),
    "h": (0.46, [[(0, 0), (0, 1)], [(0, 0.40), *_arc(0.23, 0.43, 0.23, 170, 0, 8), (0.46, 0)]]),
    "i": (0.0, [[(0, 0), (0, 0.66)], [(0, 0.90), (0, 0.93)]]),
    "l": (0.0, [[(0, 0), (0, 1)]]),
    "m": (0.80, [[(0, 0), (0, 0.66)], [(0, 0.44), *_arc(0.20, 0.46, 0.20, 170, 0, 7), (0.40, 0)], [(0.40, 0.44), *_arc(0.60, 0.46, 0.20, 170, 0, 7), (0.80, 0)]]),
    "n": (0.46, [[(0, 0), (0, 0.66)], [(0, 0.40), *_arc(0.23, 0.43, 0.23, 170, 0, 8), (0.46, 0)]]),
    "o": (0.56, [[*_arc(0.28, 0.33, 0.28, 0, 360, 17, 0.33)]]),
    "p": (0.54, [[(0, 0.66), (0, -0.30)], [*_arc(0.27, 0.33, 0.27, 0, 360, 17, 0.33)]]),
    "r": (0.28, [[(0, 0), (0, 0.66)], [(0, 0.38), *_arc(0.26, 0.38, 0.26, 170, 80, 5)]]),
    "s": (0.42, [[*_arc(0.21, 0.495, 0.165, 35, 270, 8, 0.165), *_arc(0.20, 0.165, 0.18, 90, -145, 8, 0.165)]]),
    "t": (0.30, [[(0.12, 0.90), (0.12, 0.10), (0.30, 0)], [(0, 0.66), (0.30, 0.66)]]),
    "b": (0.54, [[(0, 1), (0, 0)], [*_arc(0.27, 0.33, 0.27, 0, 360, 17, 0.33)]]),
    "x": (0.46, [[(0, 0.66), (0.46, 0)], [(0.46, 0.66), (0, 0)]]),
    "u": (0.46, [[(0, 0.66), (0, 0.25), *_arc(0.23, 0.24, 0.23, 190, 350, 8), (0.46, 0.66)], [(0.46, 0.66), (0.46, 0)]]),
}


def word(text, at, high, width=None, weight=0.13, gap=0.24, wide=1.0, down=False, mirrored=False, slant=0.0):
    """A word around (x, z), its capitals this high. down: it runs downwards. mirrored: for a piece that is mirrored later."""
    lines, x = [], 0.0
    for c in text:
        w, strokes = LETTERS[c]
        lines += [[((x + px * wide + pz * slant) * high, pz * high) for px, pz in s] for s in strokes]
        x += w * wide + gap
    long = (x - gap) * high
    k = width / long if width else 1.0
    out = []
    for s in lines:
        q = [((px * k - long * k / 2), pz - high / 2) for px, pz in s]
        if down:
            q = [(pz, -px) for px, pz in q]
        out.append([((-px if mirrored else px) + at[0], pz + at[1]) for px, pz in q])
    return ink(out, high * weight)


FRONT = half((0, 1, 0), 0)


def tone(color, by):
    """The colour, lighter (over 1) or darker."""
    return "#" + "".join(f"{int(min(255, max(0, int(color[i:i + 2], 16) * by))):02x}" for i in (1, 3, 5))


def glow(color, strength=0.9):
    return mat(color, rough=0.3) | {"glow": strength}


def on(how, place, m, before=0.0):
    """Painted on the front: only what lies before this y, so that nothing prints through to the back of a stem or a thin wall."""
    return (how, both(place, half((0, 1, 0), before)), m)


def tip(at, axis, color, size=1.0, oval=1.0):
    return [(f, m, []) for f, m in eartip(at, axis, color, size, oval)]


def rod(x, z, r):
    """A round place on the front."""
    return cylinder((x, -40, z), (x, 40, z), r, 0.02)


# ---- Audionic ParadoX-E --------------------------------------------------------------------------------------------

def paradox_bud(m, right=False):
    """A ball behind a broad flat stem with a round top; slanting waves over the stem, its light near the top, the name down its edge."""
    c = m["color"]
    x = 4.0
    stem = plate((x, -5.6, -7.2), (4.3, 0, 16.2), 2.7, 4.2, 1.1)
    stem = ribs(stem, unit((-0.50, 0, 0.86)), 5.0, 0.13, (x, -8, -9), 19)
    head = ellipsoid((3.2, 1.6, 0.2), (8.7, 7.0, 8.9))
    axis = unit((-0.80, 0.50, -0.34))
    at = np.array((-0.2, 2.8, -1.2))
    body = blend(2.2, head, capsule(at, at + axis * 6.6, 5.4, 4.0), stem)
    side = 1 if not right else -1  # the name is on the same side of both, seen from the front
    white = mat("#fffaf2", rough=0.45)
    lamp = ink([[(x - 0.95, 5.55), (x - 0.5, 5.72), (x + 0.5, 5.72), (x + 0.95, 5.55)]], 0.95)
    return [(body, mat(c, rough=0.34, coat=0.35, grain=0.05), [
        on("+", lamp, glow("#eef6ff", 0.9), -5.6),
        on("~", word("Audionic", (x + 1.9, -6.6), 1.9, width=10.8, weight=0.14, down=True, mirrored=right), white, -5.6),
    ])] + tip(at + axis * 5.8, axis, m.get("tip") or "#141416", 1.05)


def hinge_lid(f, zs, d, angle, back=0.86):
    return turn(f, (1, 0, 0), -angle, (0, d * back, zs))


def paradox_case(k):
    """An orange case in a black jacket. At the front the two meet in a lens: orange swells up over the rim and down into the
    black, the same to both sides, with the name in its middle and the light at its lowest point."""
    orange, black = k["lip"], k["color"]
    w, h, d, zs = 30.5, 27.5, 15.5, 9.6
    s = superbox((0, 0, 0), (w, d, h), 2.7)
    hump = lambda up, wide, tall: ellipsoid((0, -d * 1.05, up), (wide, d * 0.95, tall))
    top = lambda f: blend(4.5, half((0, 0, 1), zs), f)
    rise, dip = top(hump(zs, 15.5, 7.0)), hump(zs - 1.6, 16.5, 7.6)
    inner = grow(s, -0.9)
    cup = soft_both(0.7, inner, rise)
    cup = soft_cut(0.5, cup, both(grow(s, -2.7), half((0, 0, -1), -(zs - 1.6))))
    wells = union(*[ellipsoid((x * 12.6, -0.5, zs + 0.5), (10.6, 9.0, 11.0)) for x in (-1, 1)])
    cup = soft_cut(0.7, cup, wells)
    # the black jacket: slanting waves that run round the body and fade towards one side, and an edge that stands proud
    wave = ribs(s, unit((0.90, 0, -0.44)), 8.4, 0.58, (-15, -d * 0.7, 1), w * 1.28)
    low = soft_cut(4.5, half((0, 0, 1), zs - 1.5), dip)
    jacket = soft_both(0.55, wave, low)
    jacket = cut(jacket, grow(s, -1.6))
    shade = mat(tone(black, 1.3), rough=0.46, coat=0.06, grain=0.06)
    skin = mat(orange, rough=0.36, coat=0.22, grain=0.05)
    white = mat("#fffaf2", rough=0.45)
    lamp = ink([[(-1.35, zs - 5.75), (-0.6, zs - 5.95), (0.6, zs - 5.95), (1.35, zs - 5.75)]], 1.05)
    parts = [(cup, skin, [on("~", word("Audionic", (0, zs - 0.3), 2.75, width=12.2, weight=0.13), white, -13.2), on("+", lamp, glow("#eef6ff", 0.9), -13.2)]),
             (jacket, shade, [])]
    lid = soft_both(0.8, wave, cut(half((0, 0, -1), -(zs + 0.3)), grow(hump(zs, 15.5, 7.0), 0.4)))
    hollow = soft_cut(1.2, lid, soft_both(3, grow(s, -3.0), half((0, 0, 1), h - 4.2)))
    parts.append((hinge_lid(hollow, zs, d, 82), shade, [("~", hinge_lid(grow(s, -1.25), zs, d, 82), skin)]))
    return parts


# ---- Zero Lifestyle Quantum ZBuds ----------------------------------------------------------------------------------

def _kite(r, *corners):
    """A prism along y over a convex outline of (x, z) corners, clockwise, its edges rounded."""
    sides = []
    for (x, z), (u, w) in zip(corners, corners[1:] + corners[:1]):
        n = unit((-(w - z), 0, u - x))
        sides.append(half(n, n[0] * x + n[2] * z))
    f = sides[0]
    for g in sides[1:]:
        f = soft_both(r, f, g)
    return f


def quantum_bud(m, right=False):
    """A long kite: a blunt top, a shoulder on the side of the ear, and a slim end, cut in facets, before a large round head."""
    c = m["color"]
    kite = _kite(2.6, (4.4, 12.8), (8.6, 11.8), (10.2, 5.0), (10.0, -17.6), (4.7, -17.6), (-1.2, 2.0))
    for n, at, k in (((0, -1, 0), (0, -8.4, 0), 1.2), ((0, 1, 0), (0, -2.6, 0), 2.4),
                     ((-0.56, -0.82, -0.12), (4.6, -8.4, -4.0), 1.4), ((0.46, -0.88, 0.0), (7.6, -8.4, 0), 1.4),
                     ((0.0, -0.84, 0.54), (6.0, -8.4, 8.0), 2.2)):
        n = unit(n)
        kite = soft_both(k, kite, half(n, float(np.dot(n, at))))
    head = ellipsoid((-0.6, 2.0, 0.6), (8.0, 7.2, 8.0))
    axis = unit((-0.90, 0.34, -0.26))
    at = np.array((-3.4, 2.8, -0.4))
    body = blend(1.5, blend(2.0, head, capsule(at, at + axis * 6.4, 5.6, 4.3)), kite)
    mark = mat("#c4c8cc" if luminance(c) < 0.5 else "#3b3d41", rough=0.35, metal=0.6)
    ring = cut(rod(5.5, 1.8, 2.0), rod(5.5, 1.8, 1.64))
    hole = mat("#020203", rough=0.9)
    return [(body, mat(c, rough=0.20, coat=0.85, grain=0.0), [
        on("~", ring, mark, -5.2), on("+", rod(8.0, -11.0, 0.5), hole, -5.2), on("~", rod(6.6, 9.4, 0.28), hole, -4.2),
    ])] + tip(at + axis * 5.9, axis, m.get("tip") or (tone(c, 0.9) if luminance(c) > 0.1 else "#101113"), 1.14)


def quantum_case(k):
    """A broad box, round below. Its front is a raised panel as wide as the rim at the top, that sweeps in to both sides and
    is round below; beside it lie two deep scoops, which carry the light."""
    c = k["color"]
    w, h, d, zs = 30.5, 23.5, 12.6, 13.6
    outline = lambda deep, edge: soft_both(6, slab2((0, 0, 0), (w, 0, h), deep, 5.0, edge), slab2((0, 0, 9.5), (w + 0.9, 0, 33.0), deep + 1, 2.7, edge))
    full, core = outline(d, 2.4), outline(d - 2.2, 4.0)
    scoops = union(*[path([(x * 35.2, -16.4, zs + 2), (x * 34.8, -16.4, -3.0), (x * 32.2, -17.0, -10.0), (x * 26.0, -18.0, -16.0)], 13.0, [13.0, 13.0, 12.6, 10.0]) for x in (-1, 1)])
    core = soft_cut(2.4, core, scoops)
    panel = plate((0, -d, 11.5), (23.0, 0, 29.4), d - 2, 11.5, 0.4)
    panel = blend(13, panel, box((0, 0, zs + 3.2), (w + 3, d * 2, 4.2), 1.0))
    low = half((0, 0, 1), zs)
    body = blend(0.35, soft_both(0.8, core, low), soft_both(0.8, soft_both(1.2, full, panel), low))
    wells = union(*[ellipsoid((x * 11.6, -0.3, zs + 0.6), (10.2, 8.6, 12.0)) for x in (-1, 1)])
    body = soft_cut(0.6, body, soft_both(1.5, grow(full, -2.6), half((0, 0, -1), -(zs - 0.9))))
    body = soft_cut(0.8, body, wells)
    gloss = mat(c, rough=0.18, coat=0.85, grain=0.0)
    inside = mat(tone(c, 0.8), rough=0.24, coat=0.8)
    name = mat("#dfe2e5" if luminance(c) < 0.5 else "#3b3d41", rough=0.4, metal=0.1)
    parts = [(body, gloss, [("~", both(grow(full, -2.4), half((0, 0, -1), -(zs - 8))), inside), on("~", word("ZERO", (0, zs - 19.6), 3.4, width=17.6, weight=0.21), name)])]
    lw = 26.0
    lid = soft_both(0.8, slab2((0, 0, 4), (lw, 0, h - 3.0), d - 0.6, 4.0, 4.4), half((0, 0, -1), -(zs + 0.3)))
    hollow = soft_cut(1.0, lid, soft_both(2, slab2((0, 0, 4), (lw - 1.5, 0, h - 4.4), d - 2.3, 4.0, 3.6), half((0, 0, 1), h - 1.0)))
    bed = union(*[ellipsoid((x * 10.6, -1.0, h - 1.0), (11.8, 9.0, 6.4)) for x in (-1, 1)])
    hollow = blend(0.8, hollow, soft_cut(1.6, soft_both(0.5, grow(lid, -1.2), half((0, 0, -1), -(h - 4.6))), bed))  # where the heads lie
    parts.append((hinge_lid(hollow, zs, d, 92), gloss, [("~", hinge_lid(slab2((0, 0, 4), (lw - 1.3, 0, h - 4.2), d - 2.1, 4.0, 3.6), zs, d, 92), inside)]))
    return parts


# ---- CMF Buds ------------------------------------------------------------------------------------------------------

def cmf_bud(m, right=False):
    """A ball behind a broad flat bar: round at the top, nearly square at the end. Low on it a ring and a filled dot."""
    c = tone(m["color"], 1.25) if luminance(m["color"]) < 0.1 else m["color"]
    x = 3.6
    bar = both(plate((x, -5.4, -11.5), (4.3, 0, 20.0), 2.5, 4.29, 0.9), plate((x, -5.4, -0.2), (4.3, 0, 20.0), 2.5, 2.0, 0.9))
    head = ellipsoid((2.2, 2.2, 0.6), (8.3, 7.0, 8.3))
    axis = unit((-0.84, 0.46, -0.24))
    at = np.array((-1.0, 3.0, -0.6))
    body = blend(1.2, head, capsule(at, at + axis * 6.6, 5.4, 4.0), bar)
    dark, pale = mat(tone(c, 0.45), rough=0.5), mat(m.get("dot", "#85898f") if luminance(c) < 0.3 else tone(c, 0.72), rough=0.45)
    hole = mat("#060607", rough=0.9)
    return [(body, mat(c, rough=0.40, grain=0.09, coat=0.05), [
        on("~", cut(rod(x, -10.6, 1.5), rod(x, -10.6, 1.2)), dark, -5.4), on("+", rod(x, -16.2, 1.45), pale, -5.4), on("~", rod(x, 6.0, 0.5), hole, -5.4),
    ])] + tip(at + axis * 5.8, axis, m.get("tip") or (tone(c, 1.0) if luminance(c) > 0.3 else "#18191b"), 1.0)


def cmf_case(k):
    """A flat square with a large metal dial set into its corner; the corner is cut round for it. Low on the right a ring, a field of dots and a disc."""
    c = tone(k["color"], 1.25) if luminance(k["color"]) < 0.1 else k["color"]
    w, h, d = 27.3, 27.3, 11.6
    r, at = 12.9, np.array((-w + 14.4, 0, h - 12.7))
    s = plate((0, 0, 0), (w, 0, h), d, 7.0, 2.6)
    near = 0.5  # where the lid's front half ends
    well = union(cylinder(at - (0, d * 0.30, 0), at - (0, d + 9, 0), r + 0.4, 0.1), both(box(at + (-12, -d * 0.65 - 4.5, 12), (12.2, d * 0.35 + 4.5, 12.2), 0.1)))
    s = soft_cut(1.1, s, well)
    front, back = soft_both(0.6, s, half((0, 1, 0), near - 0.16)), soft_both(0.6, s, half((0, -1, 0), -near - 0.16))
    shell_ = mat(c, rough=0.40, grain=0.12, coat=0.05)
    shade = mat("#060607" if luminance(c) < 0.45 else "#54575c", rough=0.7)
    dial = soft_cut(0.7, cylinder(at - (0, d + 0.35, 0), at - (0, d * 0.28, 0), r + 0.5, 1.0), ellipsoid(at - (0, d + 14.6, 0), (r * 1.6, 15.0, r * 1.6)))
    z = -h + 10.2
    grid = [rod(13.4 + i * 1.45, z + j * 1.45, 0.42) for i in (-1.5, -0.5, 0.5, 1.5) for j in (-1.5, -0.5, 0.5, 1.5)]
    return [(front, shell_, [on("+", cut(rod(5.6, z, 3.1), rod(5.6, z, 2.75)), shade), on("~", union(*grid), shade), on("+", rod(21.0, z, 2.9), mat(tone(c, 0.62), rough=0.35, coat=0.3))]),
            (back, shell_, []), (grow(s, -0.9), shade, []),
            (dial, mat(k.get("dial") or "#aeb3ba", rough=0.40, metal=0.8, skin="spun", axis=tuple(float(v) for v in at)), [])]


# ---- Zero Lifestyle Nebula -----------------------------------------------------------------------------------------

def nebula_bud(m, right=False):
    """A glossy ball with a slim round stem that ends in metal."""
    c = m["color"]
    stem = move(squash(capsule((3.9, 0, 3.9), (4.7, 0, -20.8), 3.9, 3.1), 0.86), (0, -4.6, 0))
    head = ellipsoid((1.2, 2.0, 0.0), (7.9, 6.9, 8.0))
    axis = unit((-0.86, 0.38, -0.26))
    at = np.array((-1.8, 2.8, -1.0))
    body = blend(2.6, head, capsule(at, at + axis * 6.6, 5.3, 4.0), stem)
    c = tone(c, 0.74) if luminance(c) < 0.3 else c
    steel = mat("#d9dce0", rough=0.34, metal=0.85)
    hole = mat("#020203", rough=0.9)
    ring = cut(rod(4.45, -14.6, 1.7), rod(4.45, -14.6, 1.42))
    return [(body, mat(c, rough=0.24, coat=0.9), [
        on("~", rod(4.0, 4.4, 0.45), hole, -4.6), on("~", ring, steel, -4.6), ("+", half((0, 0, 1), -20.6), steel),
    ])] + tip(at + axis * 5.8, axis, m.get("tip") or tone(c, 0.9), 1.02)


def nebula_case(k):
    """A soft, nearly round case in leather, with a bright metal band under the lid and the name small on its front."""
    c = k["color"]
    w, h, d, zs = 29, 26, 14.5, 9.5
    s = superbox((0, 0, 0), (w, d, h), 2.55)
    c = tone(c, 0.84) if luminance(c) < 0.3 else c
    leather = mat(c, rough=0.34, grain=0.50, coat=0.10, skin="leather")
    steel = mat("#d3d6da", rough=0.16, metal=1.0)
    dark = luminance(c) < 0.45
    inside = mat("#17181b" if dark else tone(c, 0.86), rough=0.42, coat=0.15, grain=0.04)
    body = soft_both(0.7, s, half((0, 0, 1), zs))
    body = soft_cut(0.5, body, both(grow(s, -2.2), half((0, 0, -1), -(zs - 1.2))))
    body = soft_cut(0.8, body, union(*[ellipsoid((x * 11.8, -0.3, zs + 0.5), (10.0, 8.8, 12.0)) for x in (-1, 1)]))
    name = mat("#eceff1" if dark else "#55585d", rough=0.4, metal=0.1)
    print_ = union(word("ZERO", (0, -1.5), 2.4, width=10.4, weight=0.24), rod(0, -6.2, 0.5))
    parts = [(body, leather, [("~", both(grow(s, -2.0), half((0, 0, -1), -(zs - 14))), inside), ("+", both(half((0, 0, -1), -(zs - 2.3)), outside(s, 1.9)), steel), on("~", print_, name),
                              ("+", plate((0, 0, -h), (4.6, 0, 3.0), 1.7, 1.7, 0.2), mat("#0a0b0c", rough=0.5))])]
    lid = soft_both(0.7, s, half((0, 0, -1), -(zs + 0.3)))
    hollow = soft_cut(1.0, lid, soft_both(3, grow(s, -2.6), half((0, 0, 1), h - 3.6)))
    parts.append((hinge_lid(hollow, zs, d, 82), leather, [("~", hinge_lid(grow(s, -1.5), zs, d, 82), inside)]))
    return parts


# ---- realme Buds T200 Lite -----------------------------------------------------------------------------------------

def realme_bud(m, right=False):
    """A round touch face, and a straight round stem out of its lower edge."""
    c = m["color"]
    x, z = 3.0, 1.0
    knob = cylinder((x, -7.6, z), (x, 3, z), 5.9, 1.4)
    stem = capsule((x + 0.3, -4.0, 0), (x + 2.2, -4.0, -21.4), 3.2, 3.0)
    head = ellipsoid((1.0, 2.0, 0.8), (8.6, 6.8, 8.4))
    axis = unit((-0.84, 0.44, -0.24))
    at = np.array((-2.0, 2.8, -0.2))
    body = blend(2.4, head, capsule(at, at + axis * 6.6, 5.3, 4.0), blend(1.4, knob, stem))
    dark = luminance(c) < 0.3
    face = mat("#84888e" if dark else tone(c, 1.1), rough=0.28, metal=0.8, skin="spun", axis=(x, -7.6, z))
    hole = mat("#020203", rough=0.9)
    return [(body, mat(c, rough=0.42, grain=0.10, coat=0.05), [
        on("+", rod(x, z, 4.5), face, -4.0) if not m.get("plain") else ("~", half((0, 1, 0), -7.0), mat(tone(c, 1.12), rough=0.34, coat=0.3)), on("~", ink([[(x + 1.1, -8.2), (x + 1.25, -9.9)]], 0.85), hole, -4.0),
    ])] + tip(at + axis * 5.8, axis, m.get("tip") or ("#141416" if dark else tone(c, 0.95)), 1.02)


def realme_case(k):
    """A smooth egg of a case, bright inside: the lining stands over the rim, and two deep beds with a soft ridge between."""
    c = k["color"]
    w, h, d, zs = 30.5, 24.5, 14.6, 7.6
    s = superbox((0, 0, 0), (w, d, h), 2.6)
    shell_ = mat(tone(c, 1.2) if luminance(c) < 0.1 else c, rough=0.44, coat=0.05, grain=0.08)
    lining = mat(k["inside"], rough=0.30, coat=0.45)
    jacket = cut(soft_both(0.6, s, half((0, 0, 1), zs)), grow(s, -1.3))
    bed = soft_both(0.6, grow(s, -1.35), half((0, 0, 1), zs + 1.1))  # its edge stands over the rim
    bed = soft_cut(0.7, bed, both(grow(s, -3.1), half((0, 0, -1), -(zs - 0.8))))
    bed = soft_cut(1.6, bed, union(*[ellipsoid((x * 12.0, -0.3, zs), (10.6, 9.2, 12.5)) for x in (-1, 1)]))
    parts = [(bed, lining, []), (jacket, shell_, [on("~", rod(10.5, zs - 20.5, 0.6), glow("#58ff5a", 1.0))])]
    lid = soft_both(0.6, s, half((0, 0, -1), -(zs + 0.3)))
    hollow = soft_cut(1.2, lid, soft_both(3, grow(s, -3.0), half((0, 0, 1), h - 7.5)))
    hollow = soft_cut(1.6, hollow, both(grow(s, -1.9), union(*[ellipsoid((x * 11.4, -0.5, h - 8.4), (10.2, 8.8, 5.4)) for x in (-1, 1)])))
    parts.append((hinge_lid(hollow, zs, d, 84), shell_, [("~", hinge_lid(grow(s, -1.1), zs, d, 84), lining)]))
    return parts


# ---- a case with a hinged lid, for the models below ----------------------------------------------------------------

def clam(s, size, zs, shell_, inside, painted=(), angle=82, bed=(11.8, 10.0, 8.8, 12.0), wall=2.2, rise=0.0, marks=(), ceiling=3.6, lid_=None, lid_marks=()):
    """Cut open at the height zs. rise: how far a lining of its own stands over the rim; without one the shell itself is hollowed out."""
    w, d, h = size
    wells = union(*[ellipsoid((x * bed[0], -0.3, zs + 0.5 + rise * 0.6), bed[1:]) for x in (-1, 1)])
    body = soft_both(0.6, s, half((0, 0, 1), zs))
    parts = []
    if rise:
        lining = soft_both(0.7, grow(s, -wall - 0.05), half((0, 0, 1), zs + rise))
        parts.append((soft_cut(0.9, lining, wells), inside, list(marks)))
        parts.append((cut(body, grow(s, -wall)), shell_, list(painted)))
    else:
        body = soft_cut(0.5, body, both(grow(s, -wall), half((0, 0, -1), -(zs - 1.2))))
        parts.append((soft_cut(0.8, body, wells), shell_, [("~", both(grow(s, -wall + 0.2), half((0, 0, -1), -(zs - 14))), inside), *painted]))
    lid = soft_both(0.6, s, half((0, 0, -1), -(zs + 0.3)))
    hollow = soft_cut(1.2, lid, soft_both(3, grow(s, -wall - 0.3), half((0, 0, 1), h - ceiling)))
    parts.append((hinge_lid(hollow, zs, d, angle), lid_ or shell_, [("~", hinge_lid(grow(s, -1.2), zs, d, angle), inside), *[("~", hinge_lid(f, zs, d, angle), q) for f, q in lid_marks]]))
    return parts


# ---- Apple ---------------------------------------------------------------------------------------------------------

def _white(c):
    return mat(tone(c, 1.0), rough=0.24, coat=0.75)


def airpro_bud(m, right=False):
    """A smooth egg drawn out to its tip, a black vent lying slantwise on it, and a short round stem that ends in metal."""
    c = m["color"]
    axis = unit((-0.86, 0.38, -0.30))
    at = np.array((-1.8, 2.4, -0.6))
    head = blend(3.0, ellipsoid((1.4, 1.2, 0.6), (8.3, 7.4, 8.5)), capsule(at, at + axis * 6.4, 5.8, 4.3))
    stem = cylinder((4.9, -2.6, 5.0), (5.6, -2.6, -22.2), 2.95, 1.5)
    body = blend(1.8, head, stem)
    black, steel = mat("#08090a", rough=0.5, grain=0.3, skin="fabric"), mat("#dfe2e5", rough=0.32, metal=0.55)
    press = ink([[(5.35, -11.2), (5.45, -15.6)]], 1.5)
    return [(body, _white(c), [
        on("+", ink([[(2.6, 2.6), (4.9, 5.4)]], 2.5), black, 0), ("+", half((0, 0, 1), -20.6), steel), on("~", press, mat(tone(c, 0.90), rough=0.3, coat=0.5), -4.0),
    ])] + tip(at + axis * 5.6, axis, m.get("tip") or tone(c, 0.97), 1.08)


def airpro_case(k):
    """A wide white pebble with round ends; the lid is its upper third."""
    w, h, d, zs = 30.3, 22.6, 10.85, 7.6
    s = plate((0, 0, 0), (w, 0, h), d, 17.5, 8.6)
    white = _white(k["color"])
    return clam(s, (w, d, h), zs, white, mat(tone(k["color"], 0.97), rough=0.34, coat=0.4), [on("~", rod(0, zs - 7.4, 0.6), glow("#58e070", 0.9), -5)], 80, (14.0, 11.0, 6.9, 12.0), 1.9)


def airfour_bud(m, right=False):
    """An egg with no tip: the sound comes out of a dark mesh in its side. A dark vent in front, another over the top."""
    c = m["color"]
    head = blend(2.5, ellipsoid((1.2, 0.8, 1.0), (8.2, 7.3, 7.8)), ellipsoid((-2.4, 1.4, -0.6), (7.2, 6.3, 6.6)))
    stem = cylinder((4.6, -2.4, 4.0), (5.3, -2.4, -20.6), 2.9, 1.5)
    body = blend(1.8, head, stem)
    mesh, steel = mat("#101113", rough=0.5, grain=0.5, skin="fabric"), mat("#dfe2e5", rough=0.32, metal=0.55)
    out = unit((-0.93, -0.20, -0.30))
    o = np.array((-2.4, 1.0, -0.8))
    press = ink([[(5.2, -10.2), (5.3, -14.4)]], 1.5)
    return [(body, _white(c), [
        ("+", cylinder(o, o + out * 30, 3.9, 0.05), steel), ("~", cylinder(o, o + out * 30, 3.35, 0.05), mesh),
        on("+", ink([[(2.0, 1.9), (3.0, 3.0)]], 2.0), mesh, 0), ("+", union(half((0, 0, 1), -19.0), both(turn(box((1.6, 1.6, 9), (3.6, 1.5, 4), 1.2), (0, 1, 0), 8), half((0, 0, -1), -6))), steel),
    ])]


def airfour_case(k):
    """The smallest of them: nearly square, with round corners and a deep lid."""
    w, h, d, zs = 25.05, 23.1, 10.6, 8.6
    s = plate((0, 0, 0), (w, 0, h), d, 15.5, 8.4)
    return clam(s, (w, d, h), zs, _white(k["color"]), mat(tone(k["color"], 0.97), rough=0.34, coat=0.4), [on("~", rod(0, zs - 6.6, 0.6), glow("#58e070", 0.9), -5)], 80, (11.3, 9.4, 6.9, 12.0), 1.9)


# ---- Samsung -------------------------------------------------------------------------------------------------------

def _silver(c):
    return mat(c, rough=0.30, coat=0.5, metal=0.25) if luminance(c) > 0.8 else mat(tone(c, 1.02), rough=0.33, metal=0.85, grain=0.04)


def blade_bud(m, right=False):
    """A metal dome folded to a crease, and the crease runs on down a stem with three flat sides and a sharp front edge."""
    c = m["color"]
    x = 4.4
    fold = lambda n, o: half(unit(n), o)
    stem = soft_both(0.35, soft_both(0.9, fold((0.80, -0.60, 0), 4.45 + 0.8 * x), fold((-0.80, -0.60, 0), 4.45 - 0.8 * x)), half((0, 1, 0), -2.2))
    stem = soft_both(0.5, stem, both(half((0, 0, -1), 20.4), half(unit((0, -0.55, 0.84)), 7.6)))
    axis = unit((-0.84, 0.44, -0.26))
    at = np.array((-1.2, 2.8, 0.4))
    dome_ = soft_both(1.6, ellipsoid((2.4, 1.0, 2.0), (8.6, 8.2, 8.4)), both(fold((0.62, -0.78, 0.10), 8.0), fold((-0.50, -0.85, 0.12), 4.6)))
    back = blend(1.5, ellipsoid((1.0, 3.2, 1.4), (7.6, 5.8, 7.6)), capsule(at, at + axis * 6.6, 5.4, 4.1))
    if m.get("open_"):
        back = blend(2.0, ellipsoid((1.0, 3.2, 1.4), (7.6, 5.8, 7.6)), ellipsoid((-3.4, 3.4, 0.2), (6.6, 5.4, 6.2)))
    dark = tone(c, 0.96) if luminance(c) > 0.8 or m.get("open_") else "#2b2d30"
    metal = _silver(c)
    hole = mat("#050506", rough=0.8)
    return [(blend(1.1, dome_, stem), metal, [on("~", ink([[(x - 0.5, 8.4), (x + 0.5, 8.4)]], 0.8), hole, 0), ("+", half((0, 0, 1), -19.0), mat(tone(c, 0.7), rough=0.35, metal=0.6))]),
            (back, mat(dark, rough=0.34, coat=0.4), [("+", cylinder((-3.4, 3.4, 0.2), np.array((-3.4, 3.4, 0.2)) + unit((-0.92, -0.10, -0.34)) * 30, 3.2, 0.05), mat("#101113", rough=0.5, grain=0.5, skin="fabric"))] if m.get("open_") else [])] + tip(at + axis * 5.8, axis, m.get("tip") or dark, 1.05)[:0 if m.get("open_") else None]


def blade_case(k):
    """A metal tub with round ends, a dark cradle that stands over its rim with a blue and an orange mark, and a smoky lid."""
    c = k["color"]
    pale = luminance(c) > 0.8
    w, h, d, zs = 29.4, 24.3, 12.2, 3.4
    s = plate((0, 0, 0), (w, 0, h), d, 15.5, 8.5)
    z = zs + 1.7
    inside = mat(tone(c, 0.93) if pale else "#1d1f22", rough=0.36, coat=0.2)
    marks = [on("~", ink([[(-14.0, z), (-11.6, z)]], 1.15), mat("#5b86e0", rough=0.4), 0), on("~", ink([[(11.6, z), (14.0, z)]], 1.15), mat("#f0702c", rough=0.4), 0)]
    smoke = mat(tone(c, 0.98) if pale else "#7b7f85", rough=0.16, coat=0.9)
    parts = clam(s, (w, d, h), zs, _silver(c), inside, [on("~", rod(0, zs - 6.6, 0.45), mat("#101113", rough=0.6), -5)], 80, (10.8, 9.6, 7.6, 14.0), 1.5, 4.2, marks, 2.0, smoke)
    f, m, _ = parts[-1]
    lens = hinge_lid(grow(s, -1.2), zs, d, 80)
    return parts[:-1] + [(f, m, [("~", lens, mat(tone(c, 0.95) if pale else "#8d9197", rough=0.22, coat=0.7))])]


def egg_bud(m, right=False):
    """A smooth egg worn slantwise, an oval touch face in a fine ring, and a soft wing over the top."""
    c = m["color"]
    slant = lambda f: turn(f, (0, 1, 0), 24)
    axis = unit((-0.66, 0.66, -0.36))
    at = np.array((-3.0, 3.2, -2.2))
    body = blend(2.6, slant(ellipsoid((0, 0, 0), (8.7, 7.8, 10.2))), capsule(at, at + axis * 7.0, 5.8, 4.2))
    dark = luminance(c) < 0.4
    shell_ = mat(tone(c, 1.2) if dark else c, rough=0.40, coat=0.12, grain=0.05)
    face = mat(tone(c, 1.35) if dark else tone(c, 1.01), rough=0.30, coat=0.45)
    line = mat(tone(c, 0.6) if dark else "#b9bcbf", rough=0.3, metal=0.6)
    oval = lambda r: slant(ellipsoid((-0.6, -9, 0.2), (r, 14, r * 1.3)))
    hole = mat("#1c1d1f", rough=0.9)
    parts = []
    places = []
    if m.get("wing"):
        places += [("~", cut(oval(6.25), oval(5.95)), line), on("~", oval(5.95), face, 0)]
    places.append(on("~", union(rod(7.0, 4.4, 0.45), rod(-2.4, -8.0, 0.5)), hole, 0))
    if m.get("pro"):  # dull, with no ring: a fine slot for the wind across its upper edge instead
        places = [on("~", ink([[(3.4, 8.2), (6.2, 6.0)]], 0.9), hole, 0), on("~", rod(-2.4, -8.0, 0.5), hole, 0)]
        shell_ = mat(tone(c, 1.2) if dark else c, rough=0.50, grain=0.12)
    elif not m.get("wing") and m.get("lens"):  # a polished oval on a dull body
        places = [("~", both(oval(6.6), half((0, 1, 0), 0)), mat(tone(c, 1.08), rough=0.16, coat=0.9, metal=0.3)), on("~", union(rod(6.9, 5.4, 0.45), rod(-3.4, -7.9, 0.5)), hole, 0)]
    elif not m.get("wing"):  # one glossy pebble
        places = [on("~", union(rod(6.4, 5.4, 0.45), rod(-3.4, -7.4, 0.5)), hole, 0)]
        shell_ = mat(tone(c, 1.1) if dark else c, rough=0.24, coat=0.8)
    parts.append((body, shell_, places))
    if m.get("wing"):
        fin = slant(blend(2.0, soft_cut(0.4, ellipsoid((0, 1.6, 0.4), (9.2, 5.0, 10.7)), half((0, -1, 0), -3.4)), capsule((1.0, 2.8, 8.5), (3.2, 3.6, 13.0), 3.4, 1.9)))
        parts.append((fin, silicone(m["wing"]) if isinstance(m["wing"], str) else silicone(tone(c, 0.92)), []))
    return parts + tip(at + axis * 6.0, axis, m.get("tip") or ("#2b2c2f" if dark else "#c9ccce"), 1.06)


def square_case(k):
    """A soft square lying flat, opened like a shell around its middle. flat: its own half sizes, and how round its corners and edges are."""
    c = k["color"]
    w, d, h, zs, corner, edge = k.get("flat", (25, 25, 13.9, 1.0, 15.5, 11.0))
    s = turn(plate((0, 0, 0), (w, 0, d), h, corner, edge), (1, 0, 0), 90)
    dark = luminance(c) < 0.4
    shell_ = mat(tone(c, 1.2) if dark else c, rough=k.get("rough", 0.36), coat=0.25 if k.get("rough", 0.36) < 0.4 else 0.05, grain=0.03 if k.get("rough", 0.36) < 0.4 else 0.10)
    inside = mat(k.get("lining") or (("#1b1c1e" if dark else tone(c, 0.90))), rough=0.42, coat=0.15)
    if k.get("cloth"):
        shell_ = mat(tone(c, 1.25) if dark else c, rough=0.9, grain=0.5, skin="fabric")
    lamp = on("~", rod(0, zs - 4.2, 0.55), glow("#ff5a4a", 0.7), -15)
    if k.get("bar"):  # a lit bar in a dark badge under the lid
        lamp = on("+", ink([[(-5.0, zs - 5.0), (5.0, zs - 5.0)]], 3.0), mat("#151618", rough=0.3, coat=0.4), -12)
    if k.get("line"):
        lamp = on("~", ink([[(-k["line"], zs - 3.6), (k["line"], zs - 3.6)]], 0.8), glow("#f4f8ff", 1.0), -12)
    places = [lamp] + ([on("~", ink([[(-4.4, zs - 5.0), (4.4, zs - 5.0)]], 0.9), glow(k.get("light", "#eef6ff"), 1.0), -12)] if k.get("bar") else [])
    name = [(turn(both(word(k["name"], (0, 0), k["high"], width=k["wide"], weight=0.2), half((0, 1, 0), -(h - 2.4))), (1, 0, 0), -90), mat(k.get("print") or (tone(c, 0.55)), rough=0.35, coat=0.3))] if k.get("name") else []
    smoke = mat(k["smoke"], rough=0.14, coat=0.9) if k.get("smoke") else None
    return clam(s, (w, d, h), zs, shell_, inside, places, k.get("open", 72), (w * 0.43, w * 0.37, d * 0.5, 9.5), 2.0, 0.8, lid_=smoke, lid_marks=name)


def front_case(k):
    """A standing case with round ends, the maker's name on its front. round_: how round its corners and edges are."""
    c = k["color"]
    w, h, d = k["size"]
    zs, corner, edge = k.get("cut", (h * 0.3, h * 0.8, d * 0.8))
    s = plate((0, 0, 0), (w, 0, h), d, corner, edge) if corner else superbox((0, 0, 0), (w, d, h), edge)
    dark = luminance(c) < 0.4
    gloss = k.get("finish") in ("gloss", "pearl")
    shell_ = mat(tone(c, 1.2) if dark else c, **(dict(rough=0.25, coat=0.7) if gloss else dict(rough=0.44, coat=0.06, grain=0.08)))
    inside = mat(k.get("lining") or ("#1b1c1e" if dark else tone(c, 0.93)), rough=0.38, coat=0.2)
    bars = k.get("bars")  # three slanting bars of light
    places = [on("~", ink([[(x - 0.7, zs - 5.4), (x + 0.3, zs - 3.4)] for x in (-3.2, 0.2, 3.6)], 1.3), glow("#f4f8ff", 1.0), -3)] if bars else [on("~", rod(k.get("lamp", (0, 0))[0], zs - k.get("lamp", (0, 5.5))[1], 0.55), glow(k.get("light", "#e8f2ff"), 0.9), -3)]
    if k.get("screen"):  # a dark touch screen with three round keys
        lit = mat("#f2f4f6", rough=0.4) | {"glow": 0.5}
        places = [on("+", plate((0, 0, -0.5), (16.5, 0, 9.0), 40, 2.6, 0.1), mat("#060708", rough=0.14, coat=0.9), -3),
                  on("~", union(rod(-9.0, -3.0, 3.1), *[cut(rod(a, -3.0, 3.1), rod(a, -3.0, 2.75)) for a in (0, 9.0)], ink([[(-13.5, 5.6), (-5.0, 5.6)], [(9, 5.6), (13.0, 5.6)]], 0.55)), lit, -3)]
    if k.get("badge"):  # a pill under the lid with a line of light in it
        places = [on("+", ink([[(-4.6, zs - 4.6), (4.6, zs - 4.6)]], 4.4), mat(tone(c, 1.08), rough=0.3, coat=0.4), -3), on("~", ink([[(-3.9, zs - 4.6), (3.9, zs - 4.6)]], 1.0), glow("#f4f8ff", 1.0), -3)]
    if k.get("line"):
        places = [on("~", ink([[(-k["line"], zs - 4.2), (k["line"], zs - 4.2)]], 0.75), glow("#f4f8ff", 1.0), -3)]
    if k.get("name"):
        ink_ = mat(k.get("print") or (tone(c, 0.5) if not dark else "#d6d9dc"), rough=0.35, metal=0.3)
        places.append(on("~", word(k["name"], (k.get("aside", 0), k.get("at", -5.0)), k["high"], width=k.get("wide"), weight=k.get("weight", 0.16)), ink_, -3))
    return clam(s, (w, d, h), zs, shell_, inside, places, 82, (w * 0.46, w * 0.36, d * 0.64, h * 0.52), 2.0, k.get("rise", 0.7))


# ---- Sony ----------------------------------------------------------------------------------------------------------

def xm_bud(m, right=False):
    """A glossy ball with a dull touch face on it like a second ball, the name between the two, and a copper vent at the face's foot."""
    c = m["color"]
    dark = luminance(c) < 0.4
    c = tone(c, 1.15) if dark else c
    axis = unit((-0.78, 0.50, -0.40))
    at = np.array((-2.4, 2.8, -1.6))
    ball = blend(2.2, ellipsoid((0, 0.6, 0), (9.0, 7.6, 9.2)), capsule(at, at + axis * 6.8, 5.6, 4.3))
    face = turn(ellipsoid((3.6, -2.6, 1.0), (6.6, 6.2, 8.2)), (0, 1, 0), -14)
    body = blend(0.35, ball, face)
    gold = mat("#c79a6b", rough=0.3, metal=0.7)
    return [(body, mat(c, rough=0.20, coat=0.9), [
        ("~", grow(face, 0.10), mat(tone(c, 1.15) if dark else tone(c, 0.99), rough=0.46, grain=0.10)),
        on("~", word("SONY", (-4.2, 1.0), 1.55, width=5.6, weight=0.20, down=True, mirrored=right), gold, 0),
        on("+", ellipsoid((5.9, -8, -5.0), (1.7, 14, 1.2)), mat(m.get("mic") or "#c08a63", rough=0.34, metal=0.7), 0),
    ])] + tip(at + axis * 6.0, axis, m.get("tip") or "#1a1b1d", 1.1)


def xm_case(k):
    """A dull pill of a case, its lid a third of it, with a thin line of light under the lid."""
    c = k["color"]
    dark = luminance(c) < 0.4
    w, h, d, zs = k.get("pill", (32.3, 20.0, 13.2, 5.6))
    s = plate((0, 0, 0), (w, 0, h), d, 20.0, 11.5)
    shell_ = mat(tone(c, 1.25) if dark else c, rough=0.48, grain=0.14)
    inside = mat("#141517" if dark else tone(c, 0.90), rough=0.5, grain=0.06)
    return clam(s, (w, d, h), zs, shell_, inside, [on("+", ink([[(-3.6, zs - 4.4), (3.6, zs - 4.4)]], 0.8), glow("#fff3e0", 0.7), -5)], 82, (13.0, 10.6, 9.6, 11.0), 2.2, 0.7)


# ---- soundcore P20i ------------------------------------------------------------------------------------------------

def slab_bud(m, right=False):
    """A glossy ball behind a long flat bar that narrows downwards, its dull face bevelled along both sides."""
    c = m["color"]
    dark = luminance(c) < 0.4
    c = tone(c, 1.3) if dark else c
    x = 4.0
    bar = both(plate((x, -4.8, -8.4), (4.9, 0, 17.6), 2.9, 4.2, 1.0), both(half(unit((1, 0, -0.055)), x + 4.9), half(unit((-1, 0, -0.055)), -x + 4.9)))
    if m.get("round"):
        bar = soft_both(0.9, plate((x, -4.8, -8.0), (4.7, 0, 15.6), 3.0, 4.7, 1.5), sphere((x, 18.0, -8.0), 25.8 + 4.0))
    else:
        bar = soft_both(0.3, bar, both(half(unit((0.62, -0.78, 0)), 0.62 * (x + 2.7) + 0.78 * 7.7), half(unit((-0.62, -0.78, 0)), 0.62 * (2.7 - x) + 0.78 * 7.7)))
    head = ellipsoid((1.8, 1.8, 0.8), (8.4, 7.2, 8.4))
    axis = unit((-0.84, 0.46, -0.26))
    at = np.array((-1.4, 2.8, -0.6))
    back = blend(2.0, head, capsule(at, at + axis * 6.6, 5.4, 4.0))
    shine = mat(tone(c, 0.9), rough=0.24, coat=0.85)
    end = tip(at + axis * 5.8, axis, m.get("tip") or (tone(c, 0.8) if dark else tone(c, 0.96)), 1.02)
    mouth = []
    if m.get("open_"):  # no tip: the sound comes out of a net in the side of the head
        out = unit((-0.92, -0.10, -0.34))
        back, end = blend(2.4, head, ellipsoid((-2.6, 2.2, -0.2), (7.0, 6.0, 6.6))), []
        mouth = [("+", cylinder((-2.6, 2.2, -0.2), np.array((-2.6, 2.2, -0.2)) + out * 30, 3.5, 0.05), mat("#101113", rough=0.5, grain=0.5, skin="fabric"))]
    hole = mat("#020203", rough=0.9)
    if m.get("foil"):  # a strip of bright metal let into the bar
        strip = plate((x, -4.8, -8.0), (3.6, 0, 16.0), 9, 3.0, 0.1)
        return [(blend(0.5, back, bar), mat(c, rough=0.40, coat=0.1, grain=0.05), [on("+", strip, mat(m["foil"], rough=0.30, metal=0.5, grain=0.03), -5.4), on("~", rod(x, 6.0, 0.5), hole, -5), *mouth])] + end
    return [(blend(0.5, back, bar), shine, [("~", half((0, 1, 0), -5.0), mat(tone(c, 1.12) if dark else c, **(dict(rough=0.24, coat=0.8, metal=0.3) if m.get("gloss") else dict(rough=0.42, metal=0.25, grain=0.05)))), on("~", rod(x, 6.6, 0.5), hole, -5) if not m.get("dial") else on("+", rod(x, 3.9, 3.7), mat(tone(c, 1.25) if dark else tone(c, 0.88), rough=0.3, metal=0.6), -5),
        *([on("~", word(m["name"], (x, m.get("name_", (2.3, 11.5, -7.0))[2]), m.get("name_", (2.3, 11.5))[0], width=m.get("name_", (2.3, 11.5))[1], weight=0.18, down=True, mirrored=right), mat(tone(c, 0.62) if not dark else "#a9adb2", rough=0.3, metal=0.3), -5)] if m.get("name") else []), *mouth])] + end


# ---- a dull head under a bright stem ---------------------------------------------------------------------------------

def leaf_bud(m, right=False):
    """A dull round head; over its front lies a polished leaf that runs out into the round stem. cap: what the stem ends in."""
    c = m["color"]
    dark = luminance(c) < 0.4
    c = tone(c, 1.2) if dark else c
    axis = unit((-0.84, 0.46, -0.26))
    at = np.array((-1.4, 2.8, -0.6))
    head = blend(2.2, ellipsoid((1.0, 1.6, 0.6), (8.5, 7.0, 8.4)), capsule(at, at + axis * 6.6, 5.4, 4.0))
    leaf = blend(2.6, turn(ellipsoid((2.4, -3.4, 1.0), (6.6, 3.9, 7.4)), (0, 1, 0), 20), cylinder((4.6, -3.6, 2), (6.2, -3.6, -21.6), 3.25, 1.5))
    shine = mat(m.get("leaf") or tone(c, 1.1), rough=0.22, coat=0.8, metal=m.get("steel", 0.4))
    hole = mat("#050506", rough=0.9)
    places = [on("~", ink([[(2.6, 5.4), (4.4, 5.8)]], 0.9), hole, 0)]
    if m.get("dip"):  # dull as the head, and only the lower stem polished
        shine, places = mat(c, rough=0.44, grain=0.08, coat=0.05), [("+", half((0, 0, 1), -7.0), mat(m["dip"], rough=0.24, metal=0.55, coat=0.3))]
    if m.get("cap"):
        places.append(("+", half((0, 0, 1), -20.2), mat(m["cap"], rough=0.32, metal=0.55)))
    return [(head, mat(c, rough=0.44, grain=0.08, coat=0.05), []), (leaf, shine, places)] + tip(at + axis * 5.8, axis, m.get("tip") or (tone(c, 0.8) if dark else tone(c, 0.96)), 1.04)


def disc_bud(m, right=False):
    """A big round touch face on a small body, with a copper vent standing out of its upper edge."""
    c = m["color"]
    dark = luminance(c) < 0.4
    c = tone(c, 1.15) if dark else c
    axis = unit((-0.72, 0.56, -0.40))
    at = np.array((-2.0, 3.0, -2.0))
    back = blend(2.5, ellipsoid((0, 1.8, 0), (9.0, 6.4, 9.2)), capsule(at, at + axis * 7.0, 5.8, 4.4))
    face = cylinder((0.8, -7.4, 0.6), (0.4, 0.5, 0.4), 9.3, 2.0)
    gold = mat(m.get("mic") or "#c08a63", rough=0.30, metal=0.7)
    horn = blend(1.2, cylinder((6.8, -3.4, 6.2), (8.2, -4.4, 7.6), 2.5, 0.6), sphere((6.0, -2.6, 5.4), 2.6))
    dull = mat(c, rough=0.46, grain=0.10)
    if m.get("small"):  # a low button of a bud, with a slot over the face
        face = soft_both(1.5, cylinder((0.8, -6.4, 0.6), (0.4, 0.5, 0.4), 8.6, 2.6), sphere((0.6, 11.5, 0.5), 18.4))
        return [(blend(2.0, back, face), dull, [on("~", ink([[(-1.4, 7.0), (1.6, 7.4)]], 0.8), mat("#050506", rough=0.9), -3)])] + tip(at + axis * 6.0, axis, m.get("tip") or tone(c, 0.95), 1.06)
    return [(blend(0.9, back, face), dull, [on("~", rod(-6.0, -4.2, 0.45), mat("#050506", rough=0.9), -4)]), (horn, gold, [])] + tip(at + axis * 6.0, axis, m.get("tip") or "#1a1b1d", 1.1)


# ---- buds with the name on a face of their own ------------------------------------------------------------------------

def oval_bud(m, right=False):
    """A pebble with an oval face standing a little out of it, and the maker's letters on the face."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.2) if dark else c
    axis = unit((-0.70, 0.60, -0.38))
    at = np.array((-2.6, 3.0, -1.8))
    lean = lambda f: turn(f, (0, 1, 0), 18)
    back = blend(2.4, lean(ellipsoid((0, 1.4, 0), (8.6, 6.8, 10.0))), capsule(at, at + axis * 6.8, 5.7, 4.3))
    face = lean(soft_both(1.0, plate((0, -4.0, 0), (6.9, 0, 9.4), 2.8, 6.9, 1.4), sphere((0, 24, 0), 30.6)))
    shine = mat("#b5b8bc" if dark else tone(c, 0.60), rough=0.28, metal=0.6)
    name = word(m.get("name", "JBL"), (0, 0.4), m.get("high", 4.3), width=m.get("wide", 9.2), weight=0.22, mirrored=right)
    return [(blend(0.5, back, face), mat(c, rough=0.40, grain=0.07, coat=0.08), [*([] if m.get("name") == "none" else [on("~", name, shine, -4)]), on("~", ink([[(4.0, 6.6), (5.2, 5.9)]], 0.8), mat("#050506", rough=0.9), -3)])] + tip(
        at + axis * 6.0, axis, m.get("tip") or tone(c, 0.9), 1.06)


def button_bud(m, right=False):
    """A dull ball with a round flat button let into its face, and the maker's name small beside it."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.25) if dark else c
    axis = unit((-0.74, 0.56, -0.38))
    at = np.array((-2.2, 3.0, -1.6))
    ball = soft_both(3.0, ellipsoid((0.4, 0.6, 0.2), (9.2, 8.0, 9.2)), half((0, -1, 0), 6.4))
    body = blend(2.4, ball, capsule(at, at + axis * 6.8, 5.7, 4.3))
    pale = mat("#b9bcc0" if dark else tone(c, 0.62), rough=0.4)
    hole = mat("#050506", rough=0.9)
    return [(body, mat(c, rough=0.46, grain=0.12), [on("+", rod(2.0, 0.6, 6.2), mat(tone(c, 1.06), rough=0.36, coat=0.15) if not m.get("steel") else mat(tone(c, 1.5) if dark else c, rough=0.30, metal=0.6), 0),
        *([] if m.get("steel") else [on("~", word("SONY", (-5.9, 1.4), 1.5, width=5.6, weight=0.18, down=True, mirrored=right), pale, 0)]), on("~", union(rod(4.2, 7.9, 0.5), rod(0.5, -7.3, 0.5)), hole, 0)])] + tip(
        at + axis * 6.0, axis, m.get("tip") or tone(c, 0.85), 1.08)


def window_bud(m, right=False):
    """A plain head; its stem is a clear bar with its black works showing, a white and a red dot, a fine net at both ends, and the name."""
    c = m["color"]
    x = 4.0
    pale = luminance(c) > 0.6
    bar = plate((x, -5.4, -6.8), (4.4, 0, 16.0), 2.9, 4.0, 1.2)
    axis = unit((-0.84, 0.46, -0.26))
    at = np.array((-1.4, 2.8, -0.6))
    head = blend(2.0, ellipsoid((1.6, 1.8, 1.4), (8.6, 7.0, 8.4)), capsule(at, at + axis * 6.6, 5.4, 4.0))
    works = plate((x, -5.0, -7.6), (2.7, 0, 14.0), 1.5, 2.4, 0.4)
    front = -6.3
    net = union(plate((x + 0.1, -5.4, 4.4), (1.4, 0, 1.1), 9, 0.9, 0.1), plate((x, -5.4, -19.6), (1.7, 0, 0.8), 9, 0.7, 0.1))
    grey = mat("#a4a9ae", rough=0.4)
    clear = mat("#f4f6f7", **FINISH["clear"])
    return [(cut(head, grow(bar, 0.1)), mat(c, rough=0.30, coat=0.5), []), (shell(bar, 0.7), clear, []),
            (works, mat("#15171a" if pale else "#202327", rough=0.34, coat=0.4), [
                on("~", net, mat("#e9ebed", rough=0.5, grain=0.4, skin="fabric"), front),
                on("~", rod(x + 0.1, 1.2, 1.5), mat("#d8141c" if right else "#eef0f2", rough=0.35), front),
                on("~", word("NOTHING", (x, -8.8), 1.7, width=12.0, weight=0.15, down=True, mirrored=right), grey, front)])] + tip(
        at + axis * 5.8, axis, m.get("tip") or tone(c, 0.94), 1.04)


def tablet_bud(m, right=False):
    """A rounded body under a tall glossy tablet that narrows downwards, the maker's name up its middle, and a soft band round the back."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.2) if dark else c
    axis = unit((-0.80, 0.50, -0.20))
    at = np.array((-1.8, 2.8, 1.6))
    lean = lambda f: turn(f, (0, 1, 0), 10, (1.5, 0, 0))
    back = blend(2.6, ellipsoid((0.6, 1.6, 2.4), (8.4, 6.8, 8.6)), capsule(at, at + axis * 6.8, 5.6, 4.2))
    slab_ = plate((1.8, -4.2, -2.4), (6.0, 0, 13.0), 3.0, 5.6, 1.7)
    slab_ = soft_both(1.4, slab_, both(half(unit((1, 0, -0.10)), 1.8 + 5.7), half(unit((-1, 0, -0.10)), -1.8 + 5.7)))
    slab_ = lean(soft_both(1.0, slab_, sphere((1.8, 30, -2.0), 37.0)))
    pale = mat("#a9adb2" if dark else tone(c, 0.70), rough=0.35, metal=0.4)
    wing_ = blend(1.0, torus((0.4, 3.4, 2.4), (0, 1, 0), 7.6, 1.5), capsule((1.0, 3.4, 10.0), (3.0, 3.6, 12.4), 2.2, 1.5))
    return [(blend(1.4, back, slab_), mat(c, rough=0.36, coat=0.3, grain=0.03), [
        ("~", both(grow(slab_, 0.06), half((0, 1, 0), -5.6)), mat(tone(c, 0.94), rough=0.20, coat=0.9, metal=0.2)),
        on("~", lean(word("BOSE", (1.8, -2.6), 2.7, width=11.0, weight=0.18, down=True, mirrored=right, slant=0.2)), pale, -5)]),
        (wing_, silicone(tone(c, 0.95)), [])] + tip(at + axis * 6.0, axis, m.get("tip") or tone(c, 0.9), 1.08)


def bean_bud(m, right=False):
    """A polished kidney bean that lies in the ear with nothing in the canal: two round ends, a waist, two small nets."""
    c = m["color"]
    line = smooth_path([(-5.4, 0.4, 7.2), (-0.6, -1.8, 5.4), (2.6, -2.4, 0.0), (0.4, -1.8, -5.8), (-4.4, 0.4, -8.0)])
    body = path([tuple(q) for q in line], 6.2)
    back = ellipsoid((-1.6, 3.0, 0.0), (6.0, 4.6, 9.6))
    hole = mat("#08090a", rough=0.5, grain=0.4, skin="fabric")
    return [(blend(4.5, body, back), mat(tone(c, 1.1) if luminance(c) < 0.3 else c, rough=0.17, coat=0.9, metal=0.4), [
        on("+", ink([[(-3.2, 10.6), (-1.0, 9.8)]], 1.7), hole, 0), on("+", ink([[(-2.4, -11.2), (-0.4, -10.4)]], 1.5), hole, 0),
        ("~", both(half((0, -1, 0), -4.6), half((0, 1, 0), 40)), mat(tone(c, 0.6), rough=0.4)),
        ("+", ellipsoid((-1.0, 9.0, 0.5), (3.2, 3.0, 4.6)), hole)])]


def ring_bud(m, right=False):
    """A ball that stays in the shell of the ear, and under it an open ring that lets the world in: you see right through it."""
    c = m["color"]
    dark = luminance(c) < 0.4
    c = tone(c, 1.2) if dark else c
    stone = mat(c, rough=0.52, grain=0.30)
    at, axis = np.array((-3.4, 1.6, -7.2)), unit((-0.42, 0.90, -0.10))
    ball = blend(2.0, ellipsoid((2.0, -0.6, 3.6), (8.4, 6.6, 8.2)), ellipsoid((0.4, 2.4, 1.0), (6.6, 4.4, 6.4)))
    ring = torus(at, axis, 5.9, 3.5)
    bore = capsule(at - axis * 20, at + axis * 20, 2.9)
    well = capsule(at - axis * 20, at + axis * 20, 5.0)
    pale = mat("#b9bcc0" if dark else tone(c, 0.55), rough=0.4)
    fin = path([tuple(q) for q in smooth_path([(-4.2, 3.0, 8.4), (-2.0, 3.0, 12.6), (3.0, 2.8, 13.2), (6.4, 2.4, 9.6)], 6)], 1.05)
    return [(soft_cut(0.3, blend(1.4, ball, ring), bore), stone, [("~", well, mat("#2a2c2f", rough=0.22, metal=0.7)),
        on("~", word("SONY", (1.2, 4.6), 2.3, width=8.6, weight=0.17, mirrored=right), pale, 0), on("~", ink([[(7.0, 6.6), (7.6, 5.4)]], 1.1), mat("#050506", rough=0.9), 0)]),
        (fin, silicone(tone(c, 1.3) if dark else tone(c, 0.9)), [])]


def clip_bud(m, right=False):
    """A polished ball in front of the ear and a bean behind it, held together over the edge of the ear by a thin springy bridge."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.15) if dark else c
    shine = mat(tone(c, 1.1), rough=0.20, coat=0.9, metal=0.35)
    ball = ellipsoid((-6.2, -0.6, -5.6), (5.7, 5.7, 5.9))
    bean = capsule((6.6, 0.4, -1.8), (5.9, 0.6, -9.6), 4.6, 5.1)
    bow = smooth_path([(-6.4, -0.4, -1.0), (-6.0, 0.0, 6.0), (-1.2, 0.4, 11.0), (4.0, 0.6, 8.8), (6.6, 0.6, 2.4)])
    net = mat("#101113", rough=0.5, grain=0.4, skin="fabric")
    return [(ball, shine, [on("+", ink([[(-7.6, -6.6), (-5.0, -5.8)]], 1.9), net, 0)]), (bean, shine, [on("~", rod(6.4, -4.0, 0.5), net, 0)]),
            (path([tuple(q) for q in bow], 1.8), mat(c, rough=0.42, grain=0.05), [])]


def pill_bud(m, right=False):
    """A long pill worn slantwise: a bright round touch face at one end, a copper ring beside it, and the name."""
    c = m["color"]
    dark = luminance(c) < 0.4
    c = tone(c, 1.15) if dark else c
    axis = unit((-0.66, 0.62, -0.42))
    at = np.array((-3.2, 2.6, -2.8))
    lean = lambda f: turn(f, (0, 1, 0), -28)
    body = lean(plate((0, 0, 0), (13.4, 0, 7.9), 6.4, 7.9, 3.4))
    back = blend(2.4, body, capsule(at, at + axis * 7.4, 5.8, 4.3))
    gold = mat("#c79a6b", rough=0.3, metal=0.7)
    name = word("SONY", (-3.6, 0), 2.1, width=8.0, weight=0.18, mirrored=right)
    return [(back, mat(c, rough=0.44, grain=0.08), [("~", lean(both(rod(7.3, 0, 5.3), half((0, 1, 0), 0))), mat(tone(c, 1.3) if dark else tone(c, 1.02), rough=0.24, coat=0.6, metal=0.2)),
        on("~", lean(cut(rod(1.9, 2.6, 1.25), rod(1.9, 2.6, 0.75))), gold, 0), on("~", lean(name), gold, 0)])] + tip(at + axis * 6.6, axis, m.get("tip") or "#1a1b1d", 1.08)


def bar_bud(m, right=False):
    """A dull ball with a polished bar lying slantwise over its face, which is its button; the maker's letter stands at the bar's end."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.15) if dark else c
    axis = unit((-0.74, 0.56, -0.38))
    at = np.array((-2.2, 3.0, -1.6))
    back = blend(2.4, ellipsoid((0, 1.6, 0), (8.6, 7.0, 8.8)), capsule(at, at + axis * 6.8, 5.7, 4.3))
    bar = turn(plate((0.6, -4.4, 0), (4.1, 0, 10.0), 3.4, 4.1, 1.3), (0, 1, 0), 34)
    shine = mat(m.get("print") or ("#c9a25e" if dark else tone(c, 0.5)), rough=0.28, metal=0.6)
    return [(blend(0.7, back, bar), mat(c, rough=0.42, grain=0.08), [("~", both(grow(bar, 0.08), half((0, 1, 0), -4.0)), mat(c, rough=0.24, coat=0.8)),
        on("~", word("b", (3.9, 4.2), 3.6, weight=0.17, mirrored=right), shine, -4)])] + tip(at + axis * 6.0, axis, m.get("tip") or tone(c, 0.9), 1.06)


# ---- headsets ------------------------------------------------------------------------------------------------------

def _arch(rx, rz, z0, lim, n=97):
    a = np.linspace(-lim, lim, n) * np.pi / 2
    return np.stack([np.sin(a) * rx, np.zeros_like(a), z0 + np.cos(a) * rz], 1)


def _sided(s, f, x, y, z):
    """Something made to be seen from the front, put on the outside of the cup on side s."""
    return move(turn(f, (0, 0, 1), s * 90), (0, y, z))


def bose_headset(m):
    """Two deep oval cups under broad tongues that come down from a padded band; the name in the middle of each cup."""
    c = m["color"]
    dark = luminance(c) < 0.45
    if luminance(c) < 0.16:
        c = "#262325"  # its black is a warm one
    X, Z = 51, -50
    satin, soft = mat(tone(c, 1.35) if dark else c, rough=0.32, coat=0.14, grain=0.06), mat(tone(c, 0.9), rough=0.5, grain=0.13, skin="leather")
    shine = mat(tone(c, 2.1) if dark else tone(c, 0.92), rough=0.32 if dark else 0.38, metal=0.7 if dark else 0.45, coat=0.2 if dark else 0.1)
    hole = mat("#050506" if dark else tone(c, 0.35), rough=0.8)
    name = mat("#d5d8dc" if dark else tone(c, 0.45), rough=0.4, metal=0.2)
    parts = [(strap(_arch(69, 76, 18, 0.97), 14.0, 3.9), satin, []),
             (strap(_arch(64.0, 71.0, 18, 0.955), 13.2, 4.6), soft, [])]
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 6, (x, 0, Z + 30))
        put = lambda a, b, gy, gz, edge, n, dz=0.0: earcup((x + s * (a + b) / 2, 0, Z + dz), (b - a) / 2, gy, gz, edge, n)
        cup = soft_both(6, put(1, 24, 38, 45.5, 9, 2.25), sphere((x + s * (22.0 - 100), 0, Z), 100))
        face = soft_both(1.2, put(12, 27, 32.5, 38.5, 2.2, 2.25, -4.0), sphere((x + s * (24.6 - 100), 0, Z - 4), 100))
        crown = soft_both(1.6, put(12, 30, 36.5, 43.6, 2.0, 2.25), sphere((x + s * (26.2 - 100), 0, Z), 100))
        crown = soft_cut(1.0, soft_cut(1.4, crown, put(0, 60, 33.6, 39.6, 0.3, 2.25, -4.0)), half((0, 0.12, 1), Z + 13))
        seam = put(5.0, 5.7, 50, 50, 0.1, 2.3)
        holes = union(*[cylinder((x + s * (9.0 + 2.4 * i), -60, Z + zz), (x + s * (9.0 + 2.4 * i), 0, Z + zz), 0.55, 0.05) for i in range(3) for zz in (-7.5, -5, -2.5, 0, 2.5, 5, 7.5)])
        text = _sided(s, both(word("BOSE", (0, 0), 6.0, width=27, weight=0.21, slant=0.25), FRONT), x, 0, Z - 9)
        parts.append((tilt(blend(0.4, cup, face)), satin, [("~", tilt(seam), hole), ("~", tilt(holes), hole), ("~", tilt(text), name)]))
        parts.append((tilt(crown), shine, []))
        neck = blend(3, strap([(s * 74.5, 0, -6), (s * 71.8, 0, 6), (s * 69.2, 0, 22)], 6.6, 2.4), capsule((s * 73.6, -5, -9), (s * 73.6, 5, -9), 3.6))
        parts.append((neck, shine, []))
        pad = soft_cut(4, put(-15, 1.6, 39, 46.5, 8, 2.3), put(-30, 0.5, 20, 28, 5, 2.4))
        parts.append((tilt(pad), soft, []))
        parts.append((tilt(put(-7, 0.4, 23, 31, 1, 2.3)), mat("#0d0e10" if dark else tone(c, 0.6), rough=0.9, grain=0.4, skin="fabric"), []))
    return parts


def modern_headset(m):
    """A light office headset: a slim flat band, small round cups on flat arms, and a broad flat microphone arm."""
    c = m["color"]
    X, Z = 53, -44
    matte, soft = mat(c, rough=0.44, grain=0.10), mat("#1a1b1d", rough=0.5, grain=0.13, skin="leather")
    hole = mat("#050506", rough=0.8)
    bow = _arch(64, 82, 10, 0.93)
    bow = np.vstack([bow[0] * (1, 1, 0) + (0, 0, -6), bow, bow[-1] * (1, 1, 0) + (0, 0, -6)])  # and straight down at both ends
    parts = [(strap(bow, 9.8, 2.7), matte, []), (strap(_arch(60.6, 78.6, 10, 0.93), 8.9, 2.9), soft, [])]
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 5, (x, 0, Z + 20))
        put = lambda a, b, g, edge: earcup((x + s * (a + b) / 2, 0, Z), (b - a) / 2, g, g, edge, 2.0)
        cup = blend(7, put(1, 13, 31.5, 3.0), put(8, 19.0, 23.5, 1.6))
        arm = blend(3, capsule((s * 63.9, 0, -5.5), (s * 64.0, 0, Z + 32), 2.0), tilt(box((x + s * 10, 0, Z + 31), (5, 6, 3.4), 2)))
        parts.append((tilt(cup), matte, [("~", tilt(put(4.4, 5.0, 60, 0.1)), hole)]))
        parts.append((arm, mat(tone(c, 0.9), rough=0.36, coat=0.15, grain=0.04), []))
        pad = soft_cut(4, put(-15, 1.6, 31.5, 8), put(-30, 0.5, 15, 5))
        parts.append((tilt(pad), soft, []))
        parts.append((tilt(put(-6, 0.4, 19, 1)), mat("#0d0e10", rough=0.9, grain=0.4, skin="fabric"), []))
        if s == -1:  # the microphone arm: turned down in front of the mouth, thicker where it hangs
            at, end = np.array((x + s * 20.0, 0, Z)), np.array((x + s * 11.0, -64, Z - 30))
            boom = blend(3, cylinder(at - (s * 3, 0, 0), at + (s * 2.2, 0, 0), 6.4, 1.6), capsule(at + (s * 1.0, -4, -2), end, 4.0, 4.6))
            slots = union(*[sphere(end + np.array((s * 4.0, 2.0 + 3.4 * i, 1.4 * i)), 0.75) for i in range(3)])
            parts.append((boom, mat(m.get("boom", c), rough=0.40, grain=0.07), [("~", slots, hole)]))
    return parts


def xm_headset(m):
    """Smooth cups with no fork: a thin stalk comes straight out of a slim soft band and lies down on the cup, with the name on it."""
    c = m["color"]
    dark = luminance(c) < 0.4
    c = tone(c, 1.15) if dark else c
    X, Z = 50, -50
    dull = mat(c, rough=0.46, grain=0.12)
    soft = mat(tone(m.get("pad") or c, 1.0), rough=0.5, grain=0.13, skin="leather")
    gold = mat("#c79a6b" if dark else "#a67c52", rough=0.3, metal=0.7)
    hole = mat("#050506" if dark else tone(c, 0.4), rough=0.8)
    bow = _arch(67, 78, 14, 0.90)
    bow = np.vstack([bow[0] + (0, 0, -9), bow, bow[-1] + (0, 0, -9)])
    broad = m.get("broad", 9.5)
    parts = [(strap(bow, broad, 4.6), dull, []), (strap(_arch(62.6, 73.6, 14, 0.90), broad - 0.9, 4.6), soft, [])]
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 5, (x, 0, Z + 24))
        put = lambda a, b, gy, gz, edge, n=2.2: earcup((x + s * (a + b) / 2, 0, Z), (b - a) / 2, gy, gz, edge, n)
        cup = blend(5, put(1, 9, 36.5, 43.5, 4), put(1, 22.5, 34, 40.5, 13))
        stalk = union(capsule((s * 66.4, 0, 16), (s * 69.4, 0, -6), 3.9), capsule((s * 69.4, 0, -6), (s * 71.4, 0, Z + 19), 3.9))
        stalk = blend(1.0, stalk, squash(capsule((s * 66.2, 0, 20), (s * 67.0, 0, 10), 5.6, 5.2), 1.0))
        name = _sided(s, both(word(m.get("name", "SONY").replace("none", "o"), (0, 0), 3.4, width=13.5, weight=0.19, down=True), half((0, 1, 0), -70)), x, 0, Z + 27)
        vents = tilt(union(*[sphere((x + s * 10, y, Z - 41), 1.2) for y in (-7, 7)]))
        parts.append((tilt(cup), dull, [("~", tilt(put(4.2, 4.7, 60, 60, 0.1)), hole), ("~", vents, gold)]))
        parts.append((stalk, mat(tone(m.get("armc") or c, 1.0), rough=0.40, coat=0.1, grain=0.05), [("~", name, gold)] if m.get("name") != "none" else []))
        pad = soft_cut(4, put(-15, 1.6, 37.5, 44.5, 8, 2.3), put(-30, 0.5, 18, 26, 5, 2.4))
        parts.append((tilt(pad), soft, []))
        parts.append((tilt(put(-7, 0.4, 21, 29, 1, 2.3)), mat("#0d0e10" if dark else tone(c, 0.6), rough=0.9, grain=0.4, skin="fabric"), []))
    return parts


def _cups(parts, s, tilt, put, soft, inner, gy, gz, n, fabric=None):
    """The soft ring a cup sits on the ear with, and the cloth inside it."""
    pad = soft_cut(4, put(-15, 1.6, gy + 1, gz + 1, 8, n), put(-30, 0.5, gy * 0.48, gz * 0.58, 5, n))
    parts.append((tilt(pad), fabric or soft, []))
    parts.append((tilt(put(-7, 0.4, gy * 0.56, gz * 0.64, 1, n)), inner, []))


def fork_headset(m):
    """Oval cups with a bevelled face, each hung from a broad shoulder that swells out of the band, with the name on the shoulder."""
    c = m["color"]
    dark = luminance(c) < 0.4
    c = tone(c, 1.15) if dark else c
    X, Z = 50, -50
    dull, soft = mat(c, rough=0.48, grain=0.14), mat(c, rough=0.5, grain=0.13, skin="leather")
    gold = mat("#c79a6b" if dark else "#a67c52", rough=0.3, metal=0.7)
    hole = mat("#050506" if dark else tone(c, 0.4), rough=0.8)
    inner = mat("#0d0e10" if dark else tone(c, 0.6), rough=0.9, grain=0.4, skin="fabric")
    bow = _arch(68, 77, 16, 0.94)
    parts = [(strap(bow, 11.5, 3.0), dull, []), (strap(_arch(63.8, 72.8, 16, 0.92), 11.0, 4.0), soft, [])]
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 5, (x, 0, Z + 24))
        put = lambda a, b, gy, gz, edge, n=2.15: earcup((x + s * (a + b) / 2, 0, Z), (b - a) / 2, gy, gz, edge, n)
        cup = blend(2.5, put(1, 12, 36, 43, 3.5), soft_both(3.5, put(1, 21, 33, 39.5, 1.5), sphere((x - s * 51.5, 0, Z), 77)))
        neck = blend(3, strap([(s * 68.6, 0, 22), (s * 70.0, 0, 4), (s * 70.2, 0, -10)], 10.8, 3.4), box((s * 68.4, 0, -9), (4.6, 12.5, 7.5), 3.4))
        name = _sided(s, both(word("SONY", (0, 0), 4.0, width=15.5, weight=0.19), half((0, 1, 0), -69.5)), 0, 0, -9)
        vent = tilt(union(*[box((x + s * 20, y, Z + 31), (9, 5.0, 1.6), 1.5) for y in (-3,)]))
        parts.append((tilt(cup), dull, [("~", tilt(put(3.6, 4.1, 60, 60, 0.1)), hole), ("+", vent, gold)]))
        parts.append((neck, dull, [("~", name, gold), ("~", box((s * 69, 0, 2.2), (20, 40, 0.28), 0.05), hole)]))
        _cups(parts, s, tilt, put, soft, inner, 36.5, 43.5, 2.2)
    return parts


def tongue_headset(m):
    """Small round cups that lie on the ear; the flat band runs down over each of them as a tongue with a round end, and the name stands on it."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.3) if dark else c
    ky, kz = m.get("cups", (1.0, 1.0))  # how much wider and taller than a round cup of 30 mm
    X, Z = 53, -46 - (kz - 1) * 26
    up = 19 + (kz - 1) * 30
    dull, soft = mat(c, rough=0.50, grain=0.16), mat(tone(c, 0.92), rough=0.5, grain=0.13, skin="leather")
    hole = mat("#050506" if dark else tone(c, 0.5), rough=0.8)
    inner = mat("#0d0e10" if dark else tone(c, 0.6), rough=0.9, grain=0.4, skin="fabric")
    white = mat("#e6e8ea" if luminance(c) < 0.75 else tone(c, 0.55), rough=0.45)
    bow = _arch(66, 80, 12, 0.95)
    parts = [(strap(_arch(62.6, 76.4, 12, 0.90), 8.6, 2.6), soft, [])]
    for s in (-1, 1):
        half_ = bow[bow[:, 0] * s >= 0]
        half_ = half_ if s < 0 else half_[::-1]
        down = np.vstack([half_[::-1], [(s * 67.0, 0, 4), (s * 68.0, 0, -12), (s * 68.6, 0, Z + up + 1)]])
        band = blend(0.3, strap(down, 9.6, 2.4), cylinder((s * 66.2, 0, Z + up), (s * 71.0, 0, Z + up), 9.6, 1.6))
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 4, (x, 0, Z + 20))
        put = lambda a, b, g, edge: earcup((x + s * (a + b) / 2, 0, Z), (b - a) / 2, g * ky, g * kz, edge, 2.0 + (kz - 1) * 0.4)
        cup = blend(0.8, put(1, 11, 30.5, 3.0), put(8, 15.6, 29.0, 2.0))
        cup = soft_cut(0.5, tilt(cup), cylinder((s * 64.6, 0, Z + up), (s * 90, 0, Z + up), 10.5, 0.3))
        name = _sided(s, both(word("SONY", (0, 0), 4.3, width=16.5, weight=0.17, down=True), half((0, 1, 0), -67.5)), 0, 0, Z + up + 7)
        parts.append((band, dull, [*([("~", name, white)] if m.get("name") != "none" else []), ("~", box((s * 64, 0, 30), (30, 30, 0.25), 0.05), hole)]))
        parts.append((cup, dull, [("~", tilt(put(4.0, 4.5, 60, 0.1)), hole)]))
        _cups(parts, s, tilt, put_oval(put), soft, inner, 29, 29, 2.0)
    return parts


def put_oval(put):
    return lambda a, b, gy, gz, edge, n=2.0: put(a, b, gy, edge)


def disc_headset(m):
    """A cup with a flat disc let into it, the maker's letters large on the disc, and a shoulder that reaches up from the cup's edge into the band."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.15) if dark else c
    gy, gz, n = m.get("cups", (33, 33, 2.0))
    X, Z = 52, -14 - gz
    dull, soft = mat(c, rough=0.46, grain=0.14), mat(tone(c, 0.92), rough=0.5, grain=0.13, skin="leather")
    hole = mat("#050506" if dark else tone(c, 0.5), rough=0.8)
    inner = mat("#0d0e10" if dark else tone(c, 0.6), rough=0.9, grain=0.4, skin="fabric")
    shine = mat("#9a9da2" if dark else tone(c, 0.62), rough=0.25, metal=0.7)
    parts = [(strap(_arch(67, 78, 14, 0.96), 9.6, 3.0), dull, []), (strap(_arch(63, 74, 14, 0.90), 9.2, 3.4), soft, [])]
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 4, (x, 0, Z + 20))
        put = lambda a, b, y, z, edge, n_=n: earcup((x + s * (a + b) / 2, 0, Z), (b - a) / 2, y, z, edge, n_)
        ring = soft_cut(0.6, put(1, 15.5, gy, gz, 3.6), put(13.4, 40, gy * 0.845, gz * 0.845, 0.3))
        shoulder = ellipsoid((x + s * 9.0, 0, Z + gz - 1.5), (5.8, 16.5, 12.0))
        body = soft_cut(0.6, blend(3, ring, shoulder), put(13.4, 40, gy * 0.845, gz * 0.845, 0.3))
        face = soft_both(0.9, put(8, 17.5, gy * 0.825, gz * 0.825, 1.2), sphere((x - s * 83.0, 0, Z), 100))
        arm = strap([(s * 67.0, 0, 20), (s * 66.4, 0, 4), (x + s * 11, 0, Z + gz + 3)], m.get("arm_", 7.0), 2.6)
        name = _sided(s, both(word(m.get("name", "JBL").replace("none", "o"), (0, 0), m.get("high", 12.5), width=m.get("wide", 24), weight=0.235), half((0, 1, 0), -62)), 0, 0, Z)
        parts.append((tilt(body), dull, [("~", tilt(put(4.0, 4.5, 90, 90, 0.1)), hole)]))
        parts.append((tilt(face), mat(tone(c, 1.06), rough=0.42, grain=0.10), [("~", tilt(name), shine)] if m.get("name", "JBL") != "none" else []))
        parts.append((arm, mat(tone(c, 0.9), rough=0.40, coat=0.1, grain=0.05), []))
        _cups(parts, s, tilt, put, soft, inner, gy - 1, gz - 1, n)
    return parts


def max_headset(m):
    """Tall metal cups with very round edges, hung on bright steel rods from a rubbery frame that opens into two rails with a net between them."""
    c = m["color"]
    dark = luminance(c) < 0.45
    X, Z = 52, -50
    metal = mat(tone(c, 1.35) if dark else c, rough=0.36, metal=0.45, grain=0.05)
    steel = mat("#e2e4e7", rough=0.28, metal=0.5)
    frame = mat(tone(m.get("pad") or c, 0.8) if dark else tone(c, 1.02), rough=0.5, grain=0.05)
    cloth = mat(m.get("pad") or tone(c, 0.9), rough=0.9, grain=0.55, skin="fabric")
    hole = mat("#050506", rough=0.8)
    parts = []
    t = np.linspace(-1, 1, 49)
    a = t * np.pi / 2 * 0.86
    for y in (-1, 1):
        wide = np.clip((1 - np.abs(t)) / 0.42, 0, 1)
        wide = wide * wide * (3 - 2 * wide)
        line = np.stack([np.sin(a) * 68, y * 17.0 * wide, 6 + np.cos(a) * 82 + 0 * t], 1)
        parts.append((path([tuple(q) for q in line], 3.3), frame, []))
    b = np.linspace(-1, 1, 49) * np.pi / 2 * 0.62
    parts.append((strap(np.stack([np.sin(b) * 67, 0 * b, 4 + np.cos(b) * 80], 1), 16.5, 1.1), cloth, []))
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 5, (x, 0, Z + 24))
        put = lambda a_, b_, gy, gz, edge, n=2.9: earcup((x + s * (a_ + b_) / 2, 0, Z), (b_ - a_) / 2, gy, gz, edge, n)
        parts.append((capsule((s * 66.2, 0, 25), (s * 66.0, 0, -5), 4.9, 4.6), frame, []))
        parts.append((union(capsule((s * 65.9, 0, 0), (x + s * 11, 0, Z + 42), 2.7), cylinder((s * 66.0, 0, -5), (s * 65.9, 0, -11), 4.7, 0.6)), steel, []))
        cup = put(0, 23, 37, 47, 10.5)
        places = [("~", tilt(box((x + s * 9, y, Z + 47), (1.0, 5.0, 4.0), 0.9)), hole) for y in (22,)]
        parts.append((tilt(cup), metal, places))
        if s == 1:
            crown = cylinder((x + s * 11, -17, Z + 42), (x + s * 11.0, -19, Z + 50), 4.4, 0.7)
            parts.append((tilt(crown), steel, []))
        _cups(parts, s, tilt, put, None, mat("#101113" if dark else tone(c, 0.6), rough=0.9, grain=0.4, skin="fabric"), 37, 46.5, 2.7, cloth)
    return parts


def plate_headset(m):
    """Square metal cups with round corners; a clear oval lies on each, with two grey discs, a red mark and fine dots under it."""
    c = m["color"]
    dark = luminance(c) < 0.4
    X, Z = 51, -50
    body = mat(tone(c, 1.3) if dark else tone(c, 0.94), rough=0.36, metal=0.35, grain=0.05)
    black, soft = mat("#1b1c1e", rough=0.45, grain=0.08), mat("#1d1e20", rough=0.5, grain=0.13, skin="leather")
    pane = mat("#26282b" if dark else "#eceef0", rough=0.16, coat=0.9)
    grey, red, ink_ = mat("#8f9499", rough=0.35, metal=0.3), mat("#d8262c", rough=0.4), mat("#8f9499" if dark else "#3a3c40", rough=0.5)
    dot = lambda y, z, q: cylinder((y, -90, z), (y, 40, z), q, 0.02)
    parts = [(strap(_arch(67, 77, 16, 0.95), 7.0, 2.8), body, []), (strap(_arch(65.0, 75.0, 16, 0.62), 8.4, 4.4), soft, [])]
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 5, (x, 0, Z + 24))
        put = lambda a, b, gy, gz, edge, n=4.0: earcup((x + s * (a + b) / 2, 0, Z), (b - a) / 2, gy, gz, edge, n)
        cup = soft_both(0.8, put(1, 15, 36.5, 42.0, 2.4), put(-4, 19, 42, 48, 9, 2.6))
        lens = put(12, 20.5, 27.0, 35.0, 3.2, 2.15)
        side = lambda f: tilt(_sided(s, both(f, half((0, 1, 0), -62)), 0, 0, Z))
        marks = [("~", side(union(dot(-3.0, 8.0, 6.4), dot(5.0, -9.0, 6.4))), grey), ("~", side(box((17.5, 0, 0), (2.4, 90, 2.0), 0.3)), red),
                 ("~", side(union(*[dot(a, b, 0.7) for a, b in ((-15, 12), (-13, 15), (-16, -6), (-13, -9), (13, 18), (15, 15), (-8, -22), (-5, -24), (9, -24))], ink([[(-18, 0), (-12, 0), (-12, 4)]], 0.5))), ink_)]
        parts.append((tilt(cup), body, [("~", tilt(put(5.0, 5.5, 60, 60, 0.1)), mat("#1b1c1e", rough=0.8))]))
        parts.append((tilt(lens), pane, marks))
        parts.append((blend(1.0, strap([(s * 66.6, 0, 24), (s * 66.4, 0, 4), (x + s * 10, 0, Z + 40)], 5.0, 2.6), box((s * 65.0, 0, Z + 43), (4.2, 8.0, 4.0), 1.5)), black, []))
        _cups(parts, s, tilt, lambda a, b, gy, gz, edge, n=2.6: put(a, b, gy, gz, edge, n), soft, mat("#0d0e10", rough=0.9, grain=0.4, skin="fabric"), 33, 39, 2.6)
    return parts


def puck_headset(m):
    """Thick round cups like pucks, smooth all over, with a roller let into the edge; bright rods lead up into a soft round band."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.25) if dark else c
    X, Z = 50, -50
    satin, soft = mat(c, rough=0.36, coat=0.2, grain=0.04), mat(tone(c, 0.82 if not dark else 1.1), rough=0.5, grain=0.10, skin="leather")
    steel, hole = mat("#dfe2e5", rough=0.26, metal=0.55), mat("#050506" if dark else tone(c, 0.5), rough=0.8)
    parts = [(strap(_arch(65.5, 76, 14, 0.94), 10.0, 5.4), mat(c, rough=0.46, grain=0.08), [])]
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 5, (x, 0, Z + 24))
        put = lambda a, b, gy, gz, edge, n=2.05: earcup((x + s * (a + b) / 2, 0, Z), (b - a) / 2, gy, gz, edge, n)
        cup = soft_both(3.0, put(1, 22, 38.5, 39.5, 7.5), sphere((x - s * 78, 0, Z), 99.5))
        wheel = cylinder((x + s * 8.5, -36.6, Z + 3), (x + s * 14.5, -36.6, Z + 3), 4.4, 0.8)
        parts.append((tilt(cup), satin, [("~", tilt(put(4.0, 4.6, 60, 60, 0.1)), hole)]))
        parts.append((tilt(ribs(wheel, (0, 0, 1), 1.0, 0.12, (x, -36, Z), 20)), mat(tone(c, 0.8), rough=0.4), []))
        parts.append((capsule((s * 65.2, 0, 22), (s * 65.9, 0, 9), 6.0, 5.4), mat(c, rough=0.46, grain=0.08), []))
        parts.append((capsule((s * 65.8, 0, 12), (x + s * 11, 0, Z + 36), 2.9), steel, []))
        _cups(parts, s, tilt, put, soft, mat(tone(c, 0.6) if not dark else "#0d0e10", rough=0.9, grain=0.4, skin="fabric"), 38.5, 39.5, 2.05)
    return parts


def amp_headset(m):
    """Square cups in leather like a guitar amplifier, hung in black wire loops that slide through a block on a stitched leather band."""
    c = m["color"]
    dark = luminance(c) < 0.3
    c = tone(c, 1.2) if dark else c
    gy, gz = m.get("cups", (29.5, 32.5))
    X, Z = 52, -18 - gz
    hide, soft = mat(c, rough=0.52, grain=0.5, skin="leather"), mat("#1c1c1e", rough=0.5, grain=0.13, skin="leather")
    black, hard = mat("#17181a", rough=0.35, metal=0.5), mat(c, rough=0.44, grain=0.08)
    name = mat("#e9e6de" if dark else "#1a1a1c", rough=0.4)
    parts = [(strap(_arch(66, 79, 12, 0.96), 12.5, 2.6), hide, []), (strap(_arch(62.8, 75.6, 12, 0.94), 11.8, 2.6), soft, [])]
    for s in (-1, 1):
        x = s * X
        put = lambda a, b, y, z, edge, n=4.2: earcup((x + s * (a + b) / 2, 0, Z), (b - a) / 2, y, z, edge, n)
        tilt = lambda f: turn(f, (0, 1, 0), s * 3, (x, 0, Z + 20))
        cup = put(1, 14.5, gy, gz, 3.2)
        text = _sided(s, both(word("Marshall", (0, 0), 7.0, width=gy * 1.25, weight=0.17), half((0, 1, 0), -60)), 0, 0, Z + 1)
        rim = put(13, 40, gy - 3.4, gz - 3.4, 0.2)
        parts.append((tilt(cup), hard, [("+", tilt(rim), hide), ("~", tilt(text), name), ("~", tilt(put(4.0, 4.5, 90, 90, 0.1)), mat("#08080a", rough=0.8))]))
        loop = [(x + s * 8, -gy - 2.2, Z + 2), (x + s * 9.5, -gy - 2.0, Z + 16), (x + s * 12, -gy * 0.52, Z + gz + 5), (s * 69.4, -7.0, Z + gz + 12), (s * 69.6, -6.4, 22)]
        wire = smooth_path(loop + [(s * 69.4, 0, 25.5)] + [(a, -b, d) for a, b, d in loop[::-1]])
        parts.append((path([tuple(q) for q in wire], 1.25), black, []))
        knobs = union(*[cylinder((x + s * 8, y * (gy - 1), Z + 2), (x + s * 8, y * (gy + 4.4), Z + 2), 3.2, 0.8) for y in (-1, 1)])
        parts.append((knobs, black, []))
        parts.append((box((s * 67.8, 0, 3.0), (4.6, 13.2, 5.6), 1.4), hard, []))
        _cups(parts, s, tilt, lambda a, b, y, z, edge, n=3.0: put(a, b, y, z, edge, n), soft, mat("#0d0e10", rough=0.9, grain=0.4, skin="fabric"), gy - 1, gz - 1, 3.0)
    return parts


BUD = {"paradox": paradox_bud, "quantum": quantum_bud, "cmf": cmf_bud, "nebula": nebula_bud, "realme": realme_bud,
       "airpro": airpro_bud, "airfour": airfour_bud, "blade": blade_bud, "egg": egg_bud, "xm": xm_bud, "slab": slab_bud, "leaf": leaf_bud, "disc": disc_bud, "oval": oval_bud, "bar": bar_bud, "button": button_bud, "window": window_bud, "tablet": tablet_bud, "bean": bean_bud, "ring": ring_bud, "clip": clip_bud, "pill": pill_bud}
CASE = {"paradox": paradox_case, "quantum": quantum_case, "cmf": cmf_case, "nebula": nebula_case, "realme": realme_case,
        "airpro": airpro_case, "airfour": airfour_case, "blade": blade_case, "egg": square_case, "xm": xm_case, "disc": xm_case, "slab": square_case, "leaf": square_case, "front": front_case, "oval": front_case, "bar": front_case, "button": xm_case, "window": square_case, "tablet": front_case, "bean": square_case, "ring": front_case, "clip": front_case, "pill": xm_case}
WORN = {"bose": bose_headset, "modern": modern_headset, "xm": xm_headset, "fork": fork_headset,
        "tongue": tongue_headset, "disc": disc_headset, "max": max_headset, "plate": plate_headset, "puck": puck_headset, "amp": amp_headset}
