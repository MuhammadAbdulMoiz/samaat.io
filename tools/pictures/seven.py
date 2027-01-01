"""Models measured one by one from pictures of the real thing: their proportions, how the parts meet, the colours, and the name on them.

A part is (shape, material, [(how, place, material), …]): what is painted on it says so itself, "~" for a skin and "+" for a
piece let in with a fine gap (see recipes.py). The maker's name is set in plain strokes of our own (`word`), where the real
one has it; no logo and no maker's lettering is traced. Only the app draws these: studio.py has no part in them.
"""
import numpy as np
from sdf import *
from shapes import eartip, grille_of, luminance, mat, paint, silicone, unit


# ---- lettering -----------------------------------------------------------------------------------------------------

def _arc(x, z, r, a, b, n=9, tall=None):
    t = np.radians(np.linspace(a, b, n))
    return [(x + r * np.cos(v), z + (tall or r) * np.sin(v)) for v in t]


LETTERS = {  # how wide, and its strokes: 1 is the height of a capital
    "A": (0.74, [[(0, 0), (0.37, 1), (0.74, 0)], [(0.14, 0.32), (0.60, 0.32)]]),
    "B": (0.66, [[(0, 0), (0, 1), (0.36, 1), *_arc(0.36, 0.765, 0.235, 90, -90, 7), (0, 0.53)], [(0.36, 0.53), *_arc(0.38, 0.265, 0.265, 90, -90, 7), (0, 0)]]),
    "E": (0.62, [[(0.62, 1), (0, 1), (0, 0), (0.62, 0)], [(0, 0.5), (0.54, 0.5)]]),
    "O": (0.88, [[*_arc(0.44, 0.5, 0.44, 0, 360, 25, 0.5)]]),
    "R": (0.66, [[(0, 0), (0, 1), (0.38, 1), *_arc(0.38, 0.74, 0.26, 90, -90, 7), (0, 0.48)], [(0.36, 0.48), (0.66, 0)]]),
    "S": (0.58, [[*_arc(0.30, 0.755, 0.245, 35, 270, 9), *_arc(0.28, 0.255, 0.255, 90, -145, 9)]]),
    "Z": (0.68, [[(0, 1), (0.66, 1), (0, 0), (0.68, 0)]]),
    "a": (0.50, [[*_arc(0.25, 0.33, 0.25, 0, 360, 17, 0.33)], [(0.50, 0.66), (0.50, 0)]]),
    "c": (0.50, [[*_arc(0.29, 0.33, 0.29, 48, 312, 13, 0.33)]]),
    "d": (0.54, [[*_arc(0.27, 0.33, 0.27, 0, 360, 17, 0.33)], [(0.54, 1), (0.54, 0)]]),
    "e": (0.54, [[(0.02, 0.35), (0.54, 0.35), *_arc(0.28, 0.33, 0.27, 5, 315, 15, 0.33)]]),
    "i": (0.0, [[(0, 0), (0, 0.66)], [(0, 0.90), (0, 0.93)]]),
    "l": (0.0, [[(0, 0), (0, 1)]]),
    "m": (0.80, [[(0, 0), (0, 0.66)], [(0, 0.44), *_arc(0.20, 0.46, 0.20, 170, 0, 7), (0.40, 0)], [(0.40, 0.44), *_arc(0.60, 0.46, 0.20, 170, 0, 7), (0.80, 0)]]),
    "n": (0.46, [[(0, 0), (0, 0.66)], [(0, 0.40), *_arc(0.23, 0.43, 0.23, 170, 0, 8), (0.46, 0)]]),
    "o": (0.56, [[*_arc(0.28, 0.33, 0.28, 0, 360, 17, 0.33)]]),
    "r": (0.28, [[(0, 0), (0, 0.66)], [(0, 0.38), *_arc(0.26, 0.38, 0.26, 170, 80, 5)]]),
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

def quantum_bud(m, right=False):
    """A broad drop that narrows to its end, flat in front, standing before a large round head."""
    c = m["color"]
    pin = capsule((4.4, 0, 3.4), (6.1, 0, -20.8), 5.3, 3.0)
    pin = squash(pin, 0.86)
    for n, deep in (((0, -1, -0.03), 2.5), ((0, 1, 0), 2.7)):
        n = unit(n)
        pin = soft_both(1.7, pin, half(n, deep))
    pin = move(pin, (0, -5.2, 0))
    head = ellipsoid((0.0, 2.0, -1.0), (8.1, 7.0, 8.3))
    axis = unit((-0.88, 0.36, -0.26))
    at = np.array((-3.0, 2.8, -2.0))
    body = blend(1.8, head, capsule(at, at + axis * 6.4, 5.6, 4.1), pin)
    mark = mat("#b4b8bd" if luminance(c) < 0.5 else "#3b3d41", rough=0.35, metal=0.6)
    ring = cut(rod(4.9, -2.7, 2.0), rod(4.9, -2.7, 1.66))
    hole = mat("#020203", rough=0.9)
    return [(body, mat(c, rough=0.25, coat=0.75, grain=0.0), [
        on("~", ring, mark, -5.2), on("+", rod(5.9, -14.6, 0.55), hole, -5.2), on("~", rod(5.6, 5.0, 0.28), hole, -5.2),
    ])] + tip(at + axis * 5.6, axis, m.get("tip") or (tone(c, 0.9) if luminance(c) > 0.1 else "#101113"), 1.06)


def quantum_case(k):
    """A broad box, round below. Its front is a shield as wide as the rim at the top, that draws in over two lower flanks."""
    c = k["color"]
    w, h, d, zs = 30.5, 24, 12.6, 14.2
    outline = lambda deep, edge: soft_both(6, slab2((0, 0, 0), (w, 0, h), deep, 5.0, edge), slab2((0, 0, 9.5), (w + 0.9, 0, 33.5), deep + 1, 2.7, edge))
    core, full = outline(d - 3.6, 5.0), outline(d, 4.2)
    shield = slab2((0, -d, 14.5), (23.4, 0, 33.6), d * 1.5, 3.2, 0.4)
    shield = blend(15, shield, box((0, -d, zs + 3.2), (w + 2, d * 1.5, 4.2), 2.4))
    low = half((0, 0, 1), zs)
    body = blend(0.7, soft_both(0.9, core, low), soft_both(0.9, soft_both(3.6, full, shield), low))
    wells = union(*[ellipsoid((x * 11.6, -0.3, zs + 0.6), (10.2, 8.6, 12.0)) for x in (-1, 1)])
    body = soft_cut(0.6, body, soft_both(1.5, grow(full, -2.6), half((0, 0, -1), -(zs - 0.9))))
    body = soft_cut(0.8, body, wells)
    gloss = mat(c, rough=0.20, coat=1.0, grain=0.0)
    inside = mat(tone(c, 0.8), rough=0.30, coat=0.5)
    name = mat("#dfe2e5" if luminance(c) < 0.5 else "#3b3d41", rough=0.4, metal=0.1)
    parts = [(body, gloss, [("~", both(grow(full, -2.4), half((0, 0, -1), -(zs - 8))), inside), on("~", word("ZERO", (0, zs - 20.5), 3.4, width=17.0, weight=0.21), name)])]
    lw = 25.8
    lid = soft_both(0.8, slab2((0, 0, 4), (lw, 0, h - 3.0), d - 0.6, 4.6, 5.4), half((0, 0, -1), -(zs + 0.3)))
    hollow = soft_cut(0.8, lid, soft_both(2, slab2((0, 0, 4), (lw - 1.8, 0, h - 4.8), d - 2.5, 4.6, 4.4), half((0, 0, 1), h - 1.2)))
    bed = union(*[ellipsoid((x * 11.3, -1.2, h - 1.4), (11.4, 8.0, 4.8)) for x in (-1, 1)])
    hollow = blend(0.5, hollow, soft_cut(1.2, soft_both(0.5, grow(lid, -1.2), half((0, 0, -1), -(h - 3.4))), bed))  # where the heads lie
    parts.append((hinge_lid(hollow, zs, d, 92), gloss, [("~", hinge_lid(slab2((0, 0, 4), (lw - 1.6, 0, h - 4.6), d - 2.3, 4.6, 4.4), zs, d, 92), inside)]))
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
            (dial, mat(k["dial"], rough=0.40, metal=0.8, skin="spun", axis=tuple(float(v) for v in at)), [])]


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
        on("+", rod(x, z, 4.5), face, -4.0), on("~", ink([[(x + 1.1, -8.2), (x + 1.25, -9.9)]], 0.85), hole, -4.0),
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
    shine = mat(tone(c, 2.1) if dark else tone(c, 0.92), rough=0.32, metal=0.7, coat=0.2)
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


BUD = {"paradox": paradox_bud, "quantum": quantum_bud, "cmf": cmf_bud, "nebula": nebula_bud, "realme": realme_bud}
CASE = {"paradox": paradox_case, "quantum": quantum_case, "cmf": cmf_case, "nebula": nebula_case, "realme": realme_case}
WORN = {"bose": bose_headset, "modern": modern_headset}
