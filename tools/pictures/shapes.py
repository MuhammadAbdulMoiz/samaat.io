"""Samaat's own earbuds, cases, headsets and neckbands, described by a few words and measures per model.

These are drawings of a kind of earbud, not copies of a product: no logos, no lettering, no traced outlines.
The models that were measured one by one, with the maker's name on them, are in seven.py.
Every function returns a list of parts: (shape, material). The left piece is modelled; the right one is its mirror image.
"""
import numpy as np
from sdf import *

DARK = "#0b0c0e"


def mat(color, rough=0.32, metal=0.0, coat=0.0, soft=0.0, clear=0.0, grain=0.0, skin="plastic", axis=None):
    """skin is what the surface is made of (see studio.py): plastic, metal, rubber, leather, or mesh (its holes face along axis)."""
    return dict(color=color, rough=rough, metal=metal, coat=coat, soft=soft, clear=clear, grain=grain, skin=skin, axis=axis)


FINISH = {  # grain is how steep the fine texture is: moulded plastic has some, lacquer almost none
    "gloss": dict(rough=0.30, coat=1.0, grain=0.012),
    "satin": dict(rough=0.40, coat=0.14, grain=0.13),
    "matte": dict(rough=0.52, grain=0.24),
    "metal": dict(rough=0.30, metal=1.0, grain=0.05, skin="metal"),
    "pearl": dict(rough=0.34, coat=0.7, metal=0.35, grain=0.03),
    "clear": dict(rough=0.02, clear=1.0),
    "leather": dict(rough=0.50, grain=0.13, skin="leather"),
    "fabric": dict(rough=0.75, grain=0.45, skin="fabric"),
}


def silicone(color):
    return mat(color, rough=0.46, soft=0.55 if luminance(color) > 0.35 else 0.2, grain=0.05, skin="rubber")


def grille_of(axis, color="#3a3e43"):
    """A fine metal mesh over a sound opening."""
    return mat(color, rough=0.42, metal=0.8, grain=0.1, skin="mesh", axis=tuple(float(v) for v in unit(axis)))


def paint(color, finish="satin"):
    return mat(color, **FINISH[finish])


def luminance(color):
    r, g, b = (int(color[i:i + 2], 16) / 255 for i in (1, 3, 5))
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def eartip(at, axis, color, size=1.0, oval=1.0):
    """A silicone tip: a dome with a skirt, and the sound opening in its nose."""
    a = unit(axis)
    at = np.asarray(at, float)
    f = dome(at, a, size, oval)
    hole = cylinder(at + a * 4.4 * size, at + a * 9 * size, 2.3 * size, 0.3)
    mouth = cylinder(at + a * 3.4 * size, at + a * 4.9 * size, 2.25 * size, 0.2)
    return [(soft_cut(0.8, f, hole), silicone(color)), (mouth, grille_of(a))]


def decal(body, region, material, lift=0.0):
    """A piece let into the body: its own part, with a soft edge and a fine gap around it (joined cuts the gap)."""
    f = soft_both(0.35, grow(body, lift), region)
    f.into = (body, region)
    return (f, material)


def recess(body, region, material, depth=0.35):
    """A small opening: the same, but sunk."""
    return decal(body, region, material, -depth)


def joined(parts, gap=0.09, deep=0.5):
    """Cuts the bed for every piece that is let in, out of the body and out of the pieces it crosses."""
    out = []
    for i, (f, m) in enumerate(parts):
        body = getattr(f, "into", (f,))[0]
        beds = [both(grow(r, gap), outside(b, deep)) for b, r in (g.into for g, _ in parts[i + 1:] if hasattr(g, "into")) if b is body]
        plain, seam = getattr(f, "plain", f), getattr(f, "seam", None)
        made = f
        for bed in beds:
            f = soft_cut(0.22, f, bed)
        # Without the beds, and as it was called when pieces were let into it: recipes.py paints them on instead
        f.plain, f.seam, f.known = plain, seam, made
        f.one = getattr(made, "one", None)
        out.append((f, m))
    return out


# ---- earbuds -------------------------------------------------------------------------------------------------------

HEADS = {  # radii of the part in the ear, and where it sits
    "plain": ((8.4, 7.4, 8.8), (-0.6, 0.6, 0.0)),
    "round": ((8.0, 7.6, 8.0), (-0.8, 0.6, 0.2)),
    "tall": ((7.8, 7.2, 10.0), (-0.4, 0.6, -0.8)),
    "long": ((9.8, 7.4, 7.8), (-1.6, 0.6, 0.6)),
    "slim": ((7.4, 6.8, 8.6), (-0.2, 0.5, 0.4)),
    "full": ((9.6, 8.4, 9.6), (-0.8, 0.8, -0.6)),
}


def stem_shape(style, sx, top, L, W):
    """The stem from top down to -L, W half as wide."""
    mid, tall = (top + 3 - L) / 2, (L + top + 3) / 2
    if style == "round":
        return capsule((sx, -0.5, top), (sx, -0.5, -L), W)
    if style == "taper":  # wide at the head, narrow at the end
        return capsule((sx, -0.5, top), (sx + 0.4, -0.5, -L), W + 0.7, W - 0.6)
    if style == "drop":  # the other way round: it swells towards the end
        return capsule((sx, -0.5, top), (sx + 0.2, -0.5, -L + 0.6), W - 0.5, W + 0.5)
    if style == "rod":  # a slim oval bar
        return ellipsoid_bar((sx, -0.5, top), (sx, -0.5, -L), W * 0.86, 0.8)
    if style == "blade":  # a thin plate with small round corners
        return plate((sx, -0.8, mid), (W + 0.6, 0, tall), W * 0.76, 2.2, 1.6)
    if style == "paddle":  # a plate with a round top and bottom
        return plate((sx, -0.8, mid), (W + 0.9, 0, tall + 0.4), W * 0.68, W + 0.9, 1.5)
    if style == "facet":  # wide at the top, narrow at the end, with a flat outer side between bevels
        body = capsule((sx, 0, top - W - 1.4), (sx, 0, -L + W - 1.6), W + 1.4, W - 1.6)
        for x, y, deep in ((0, -1, 0.62), (1, -0.9, 0.80), (-1, -0.9, 0.80), (0, 1, 0.7)):
            n = unit((x, y, -0.10))
            body = soft_both(1.4, body, half(n, float(np.dot(n, (sx, 0, mid))) + W * deep))
        return body
    if style == "bar":  # a flat bar of its own, with sharp ends
        return box((sx, -0.6, (top - L) / 2), (W, W * 0.62, (top + L) / 2), 1.1)
    if style == "prism":  # three flat sides, one edge to the front
        c = np.array((sx, -0.4, 0.0))
        sides = [half(n, float(np.dot(n, c)) + W * 0.86) for n in ((0.84, -0.54, 0), (-0.84, -0.54, 0), (0, 1, 0))]
        body = both(*[grow(f, -0.7) for f in sides], half((0, 0, 1), top - 0.8), half((0, 0, -1), L - 0.4))
        return grow(body, 0.7)
    if style == "square":
        return box((sx, -0.8, mid), (W + 0.5, W * 0.85, tall), 1.5)
    return box((sx, -0.6, mid), (W + 0.2, W * 0.86, tall), 2.7)


def ellipsoid_bar(a, b, r, flat):
    """A bar whose section is an oval, thinner from front to back."""
    f = capsule(np.array(a) * (1, 1 / flat, 1), np.array(b) * (1, 1 / flat, 1), r)
    return squash(f, flat)


def bud_stem(m, right=False):
    """A head with a stem. Options: stem (see stem_shape), length, width, head (see HEADS), neck, tip (None: half open, no tip)."""
    c, fin = m["color"], m.get("finish", "gloss")
    L, W, style = m.get("length", 24), m.get("width", 3.5), m.get("stem", "flat")
    radii, at = HEADS[m.get("head", "plain")] if isinstance(m.get("head", "plain"), str) else m["head"]
    neck = m.get("neck", 4)  # how much the head flows into the stem
    sx = m.get("offset", 4.2)
    top = m.get("top", 3.5)
    # Many stems lie on the outside of the head (out), and lean
    put = (lambda f: turn(move(f, (0, -m["out"], 0)), (0, 1, 0), -m.get("lean", 0), (sx, 0, 0))) if "out" in m else (lambda f: f)
    stem = stem_shape(style, sx, top, L, W)
    if m.get("ribs"):  # slanted ribs over the outer face
        stem = ribs(stem, unit((0.42, 0, 0.91)), 3.6, 0.32 if m["ribs"] is True else m["ribs"], (sx, -W, -L * 0.45), L * 0.74)
    if m.get("disc_at"):  # the touch spot is a flat knob of its own
        r, z = m["disc_at"]
        stem = blend(2.5, stem, cylinder((sx - 0.8, -W - 1.2, z), (sx - 0.8, 3, z), r + 0.8, 1.2))
    stem = put(stem)
    ball = ellipsoid(at, radii)
    parts = []
    axis = unit((-0.86, -0.42, 0.22))
    if m.get("tip", True) is None:  # half open: the head narrows into the ear, with a grille instead of a tip
        nose = ellipsoid((-6.2, -1.6, 1.0), (6.4, 5.8, 6.2))
        body = blend(neck + 1, ball, nose, stem)
        grille = both(ellipsoid(np.array((-10.4, -3.4, 2.2)), (4.4, 3.6, 3.9)), grow(body, 0.35))
        parts.append((grille, grille_of((-0.84, -0.45, 0.28))))
    else:
        nozzle = capsule((-4, -0.8, 0.8), np.array((-4, -0.8, 0.8)) + axis * 6.0, 4.6, 3.5)
        body = blend(neck, ball, nozzle, stem)
        parts += eartip(np.array((-4, -0.8, 0.8)) + axis * 5.6, axis, m.get("tip", None) or ("#f1f1ee" if luminance(c) > 0.45 else "#17181a"))
    clear = m.get("clear")
    if clear:  # a see-through stem with the works inside
        upper = cut(body, half((0, 0, 1), -4.0))
        parts.append((upper, paint(c, fin)))
        lower = both(body, half((0, 0, 1), -4.2))
        parts.append((shell(lower, 1.0), paint(m.get("tint", "#f4f6f7"), "clear")))
        inner, low = m.get("inner", "#e9eaea"), -L + 2.6
        parts.append((box((sx, 0.1, (low - 5) / 2), (W * 0.56, W * 0.34, (-5 - low) / 2), 0.8), paint(inner, "satin")))  # the holder
        parts.append((box((sx, -W * 0.40, -12), (W * 0.40, 0.35, 5.2), 0.2), mat("#1f4a3a", rough=0.35, coat=0.5)))  # its circuit board
        parts.append((cylinder((sx, -W * 0.40 - 1.1, -8.6), (sx, -W * 0.40, -8.6), 1.25, 0.25), paint(m.get("mark", "#8b9096"), "gloss")))
        for i, wide in enumerate((0.9, 0.6, 0.9)):  # and what is on it
            parts.append((box((sx, -W * 0.40 - 0.4, -11.2 - i * 1.9), (wide, 0.4, 0.55), 0.12), mat("#17181b" if i != 1 else "#c9a869", rough=0.35, metal=float(i == 1))))
        parts.append((cylinder((sx, -W * 0.3, low + 0.6), (sx, 0.6, low + 0.6), 1.0, 0.2), grille_of((0, -1, 0), "#6f747a")))
        for x in (-W * 0.36, W * 0.36):
            parts.append((cylinder((sx + x, 0, low + 2.4), (sx + x, 0, low + 5.4), 0.32, 0.1), paint("#c9a869", "metal")))
    else:
        parts.append((body, paint(c, fin)))
        if m.get("face"):  # the outer face of the stem in its own colour or finish
            f, ff = m["face"] if isinstance(m["face"], tuple) else (m["face"], "gloss")
            region = box((sx, -6, (top + 2.2 - L) / 2), (W - 0.55, 5.2, (L + top + 1.2) / 2 - 0.9), 1.9)
            if m.get("half"):  # the lower part of the stem, all the way round
                region = half((0, 0, 1), -L * 0.34)
            parts.append(decal(body, put(region), paint(f, ff)))
        if m.get("cap"):  # a metal end
            parts.append(decal(body, half((0, 0, 1), -L - W + 3.2 if style in ("round", "taper", "drop", "rod") else -L + 2.2) if "out" not in m else put(half((0, 0, 1), -L - W + 2.4)), paint(m["cap"], "metal")))
    slot = grille_of((0, -1, 0), "#34383d" if luminance(c) < 0.6 else "#5b6066")
    if not clear and m.get("slot", True):
        up = 5.2 if m.get("disc") else 3.8
        parts.append(recess(body, box((sx, -6, up), (0.7, 6, 1.0 if m.get("disc") else 2.0), 0.65), slot))
    if m.get("disc"):  # a round touch spot at the top of the stem
        r, z = m.get("disc_at", (W * 0.92, 0.2))
        parts.append(decal(body, put(cylinder((sx - 0.8 * ("disc_at" in m), -12, z), (sx - 0.8 * ("disc_at" in m), 0, z), r, 0.2)), paint(*(m["disc"] if isinstance(m["disc"], tuple) else (m["disc"], "satin")))))
    if m.get("dot"):
        parts.append(decal(body, put(box((sx, -6, -L + 5.5), (0.75, 6, 0.75), 0.7)), paint(m["dot"], "gloss")))
    if m.get("mark"):  # a plain ring where the touch spot is
        r, z, x = *m.get("mark_at", (2.4, 0.0)), sx + m.get("aside", 0)
        parts.append(decal(body, put(cut(cylinder((x, -12, z), (x, 0, z), r, 0.1), cylinder((x, -13, z), (x, 1, z), r - 0.45, 0.1))), paint(m["mark"], "satin")))
    if m.get("light"):  # a small light at the top of the stem
        parts.append(decal(body, put(box((sx, -6, top - 3.6), (1.5, 6, 0.62), 0.6)), mat(m["light"], rough=0.3) | {"glow": 0.8}))
    if m.get("mic"):  # a small hole in the outer face
        parts.append(recess(body, put(cylinder((sx + m.get("aside", 0), -12, m["mic"]), (sx + m.get("aside", 0), 0, m["mic"]), 0.62, 0.1)), mat("#050506", rough=0.8)))
    if m.get("ring"):
        parts.append(decal(body, box((sx, 0, -L + 2.4), (9, 9, 0.45), 0.2), paint(m["ring"], "metal")))
    return parts


def bud_pebble(m, right=False):
    """An in-ear without a stem: a body with a touch face and a tip. shape: round, oval, tall, bean, square."""
    c, fin = m["color"], m.get("finish", "satin")
    size = m.get("size", 1.0)
    shape = m.get("shape", "round")
    r = {"round": (10.2, 7.6, 10.2), "oval": (11.8, 7.4, 9.0), "tall": (8.8, 7.4, 11.6), "bean": (12.6, 7.2, 8.6), "square": (9.6, 7.0, 9.6)}[shape]
    r = np.array(r) * size
    body = superbox((0, 0, 0), r, 3.6) if shape == "square" else ellipsoid((0, 0, 0), r)
    if shape == "bean":
        body = blend(6, ellipsoid((3.4, 0, 1.0), (8.6 * size, 7 * size, 8.6 * size)), ellipsoid((-5, 0.4, -1.6), (6.6 * size, 6 * size, 6.4 * size)))
    if m.get("lean"):
        body = turn(body, (0, 1, 0), m["lean"])
    axis = unit((-0.80, 0.30, -0.42))
    start = np.array((-4.4, 1.6, -2.4)) * size
    nozzle = capsule(start, start + axis * 7.0, 5.0 * size, 3.6)
    whole = blend(3.5, body, nozzle)
    parts = [(whole, paint(c, fin))]
    tipc = m.get("tip") or ("#f1f1ee" if luminance(c) > 0.45 else "#17181a")
    parts += eartip(start + axis * 6.6, axis, tipc, 1.04)
    fa = unit(m.get("aim", (0.10, -1, 0.10)))
    disc = m.get("disc", 0.66)
    face_r = min(r[0], r[2]) * disc
    off = np.array((0.8, 0, 0.8)) * size if shape != "bean" else np.array((3.4, 0, 1.0))
    if m.get("face"):
        f, ff = m["face"] if isinstance(m["face"], tuple) else (m["face"], "gloss")
        parts.append(decal(whole, cylinder(off, off + fa * 14, face_r, 0.4), paint(f, ff)))
    if m.get("ring"):
        parts.append((both(grow(whole, 0.34), cut(cylinder(off, off + fa * 14, face_r + 0.75, 0.2), cylinder(off - fa, off + fa * 15, face_r - 0.05, 0.1))),
                      paint(m["ring"], "metal")))
    elif not m.get("face"):
        parts.append((both(grow(whole, 0.05), cut(cylinder(off, off + fa * 14, face_r + 0.16, 0.05), cylinder(off - fa, off + fa * 15, face_r - 0.16, 0.05))),
                      mat("#0a0b0c" if luminance(c) < 0.5 else "#8d9298", rough=0.6)))
    if m.get("mic"):  # a small metal microphone bar at the edge
        at = np.array((r[0] * 0.52, -6, r[2] * 0.62))
        bar = turn(box(at, (2.4, 7, 0.95), 0.9), (0, 1, 0), 42, at)
        parts.append(decal(whole, bar, paint(m["mic"], "metal")))
    else:
        out = max(0.0, face_r * 1.12 + 2.1 - np.hypot(r[0] * 0.50 - off[0], r[2] * 0.60 - off[2])) if m.get("face") or m.get("ring") else 0.0
        at = np.array((r[0] * 0.50 + out * 0.64, -6, r[2] * 0.60 + out * 0.77))
        parts.append(recess(whole, turn(box(at, (1.4, 7, 0.6), 0.55), (0, 1, 0), 42, at), grille_of(fa, "#34383d" if luminance(c) < 0.6 else "#5b6066")))
    if m.get("wing"):  # a soft fin that holds it in the ear
        pts = smooth_path([(-3.5, 3.5, 5.5), (0.2, 3.6, 10.6 * size), (5.6, 3.4, 11.4 * size), (8.6, 3, 6.0)])
        parts.append((path(pts, 1.35), mat(m["wing"], rough=0.5, soft=0.1)))
    if m.get("dot"):
        parts.append(decal(whole, cylinder(off, off + fa * 14, 1.0, 0.2), paint(m["dot"], "gloss")))
    return parts


def bud_live(m, right=False):
    """An open bean that sits in the bowl of the ear."""
    c = m["color"]
    a = ellipsoid((-1, 0, 6.2), (8.2, 6.2, 8.0))
    b = ellipsoid((1, 0, -6.4), (7.4, 5.8, 7.4))
    body = blend(9, a, b)
    p = [(body, paint(c, "pearl"))]
    dark = mat("#15110f", rough=0.5)
    p.append(recess(body, box((-1.4, -6, 9.2), (2.6, 6, 0.6), 0.55), dark))
    p.append(recess(body, box((1.4, -6, -9.6), (1.2, 6, 0.55), 0.5), dark))
    p.append((torus((-7.8, 0.5, 2.0), (1, 0, 0.35), 3.6, 0.9), mat("#2a2422", rough=0.5)))
    return p


def bud_clip(m, right=False):
    """An ear clip: a ball for the ear, a bean behind it, and a springy bridge over the edge."""
    c, fin = m["color"], m.get("finish", "satin")
    ball_r = m.get("ball", 5.6)
    pts = smooth_path([(-7.5, -1, -3), (-9.0, -0.5, 4.5), (-4.5, 0, 11.2), (3.2, 0, 11.4), (8.2, 0.4, 5.0), (7.4, 0.4, -3)])
    bridge = path(pts, m.get("bridge", 2.1))
    ball = m.get("ball_shape", "sphere")
    front = sphere((-7.2, -1.2, -5.4), ball_r) if ball == "sphere" else superbox((-7.0, -1.2, -5.6), (ball_r * 0.95, ball_r * 0.85, ball_r * 1.15), 3)
    back = m.get("back", "bean")
    rear = {"bean": superbox((7.4, 0.6, -5.2), (5.0, 5.6, 7.8), 2.7),
            "bar": capsule((7.4, 0.6, -0.5), (7.4, 0.6, -10.5), 4.6),
            "ball": sphere((7.2, 0.6, -5.4), 6.2),
            "block": box((7.4, 0.6, -5.4), (4.7, 5.2, 7.4), 3.0)}[back]
    p = [(bridge, paint(m.get("arm", c), m.get("arm_finish", "satin"))), (front, paint(m.get("front", c), fin)), (rear, paint(m.get("rear", c), fin))]
    p.append(recess(front, cylinder((-7.2, -1.2, -5.4), np.array((-7.2, -1.2, -5.4)) + unit((0.9, -0.35, -0.1)) * 9, 2.5, 0.2), grille_of((0.9, -0.35, -0.1)), 0.2))
    if m.get("ring"):
        p.append((torus((-7.35, -1.1, -1.0), (0.05, 0, 1), 2.4, 0.75), paint(m["ring"], "metal")))
        p.append((torus((7.5, 0.5, 1.6), (0.05, 0, 1), 2.7, 0.75), paint(m["ring"], "metal")))
    p.append(recess(rear, box((7.6, -6, -1.2), (0.55, 6, 1.2), 0.5), grille_of((0, -1, 0), "#34383d" if luminance(c) < 0.6 else "#5b6066")))
    return p


def bud_hook(m, right=False):
    """A bud with an ear hook. open: a speaker pod without a tip; otherwise a tip."""
    c, fin = m["color"], m.get("finish", "matte")
    pts = smooth_path([(4.5, 0.6, 4.0), (2.2, 1.6, 13.5), (7.5, 2.2, 20.5), (15.2, 2.4, 18.5), (19.0, 2.4, 9.5), (18.6, 2.4, -2.0), (16.4, 2.4, -9.0)])
    n = len(pts)
    thin = m.get("wire", 1.35)
    end = m.get("pod", 2.7)
    radii = [2.6 + (thin - 2.6) * min(1, i / (n * 0.22)) if i < n * 0.55 else thin + (end - thin) * min(1, max(0, (i / n - 0.62) / 0.2)) for i in range(n)]
    hook = path(pts, thin, radii)
    if m.get("open"):
        body = superbox((-1.0, 0, -1.8), m.get("body", (9.4, 5.6, 6.6)), 2.8)
        whole = blend(4, body, hook)
        p = [(whole, paint(c, fin))]
        p.append(recess(whole, box((-9.2, -1.0, -2.6), (3.4, 5.0, 3.0), 1.6), grille_of((-0.7, -0.7, 0)), 0.25))
    else:
        body = ellipsoid((-0.5, 0, -1.5), m.get("body", (8.6, 6.6, 8.4)))
        axis = unit((-0.86, -0.30, -0.18))
        s = np.array((-4.5, -0.6, -1.8))
        whole = blend(3.6, body, capsule(s, s + axis * 6.0, 4.6, 3.5), hook)
        p = [(whole, paint(c, fin))]
        p += eartip(s + axis * 5.6, axis, m.get("tip") or ("#f1f1ee" if luminance(c) > 0.45 else "#17181a"))
    if m.get("face"):
        f, ff = m["face"] if isinstance(m["face"], tuple) else (m["face"], "gloss")
        p.append(decal(whole, cylinder((-0.4, 0, -1.6), (-0.4, -12, -1.6), m.get("disc", 4.6), 0.4), paint(f, ff)))
    if m.get("ring"):
        p.append((both(grow(whole, 0.3), cut(cylinder((-0.4, 0, -1.6), (-0.4, -12, -1.6), 5.4, 0.2), cylinder((-0.4, 1, -1.6), (-0.4, -13, -1.6), 4.6, 0.1))), paint(m["ring"], "metal")))
    p.append(recess(whole, box((5.7, -6, 3.0), (1.1, 6, 0.55), 0.5), grille_of((0, -1, 0), "#34383d")))
    return p


def bud_loop(m, right=False):
    """An open ring with a hole through it, on a round body, and a soft arc above."""
    c = m["color"]
    body = ellipsoid((3.2, 0.8, 1.2), (7.6, 6.4, 7.6))
    ring = torus((-5.2, -1.6, -4.2), (-0.35, -0.94, 0.05), 4.0, 1.9)
    p = [(blend(3, body, ring), paint(c, "matte")), (torus((-5.2, -2.6, -4.2), (-0.35, -0.94, 0.05), 3.4, 1.0), mat("#1a1c1f", rough=0.4, metal=0.3))]
    p.append((path(smooth_path([(-1.5, 1.4, 6.6), (2.8, 1.4, 12.2), (8.4, 1.2, 9.6), (10.2, 1.0, 5.2)]), 1.0), mat(c, rough=0.55)))
    p.append(decal(body, turn(box((6, -6, 4.2), (1.5, 7, 0.6), 0.55), (0, 1, 0), 40, (6, 0, 4.2)), paint("#8c8f93", "metal")))
    return p


BUDS = {"stem": bud_stem, "pebble": bud_pebble, "live": bud_live, "clip": bud_clip, "hook": bud_hook, "loop": bud_loop}


# ---- cases ---------------------------------------------------------------------------------------------------------

def case_size(k):
    form = k.get("form", "pebble")
    return k.get("size", {"pebble": (31, 23, 12.5), "box": (27, 27, 12), "tall": (23, 27, 12), "disc": (28, 28, 11), "tube": (42, 15, 15)}[form])


def wells_of(w, h, d, z):
    """The two hollows the buds lie in."""
    return union(*[ellipsoid((x * w * 0.42, 0, z + 1.0), (w * 0.33, d * 0.62, h * 0.42)) for x in (-1, 1)])


def case_parts(k, opened=False):
    """A charging case, closed or with its lid up. form: pebble, box, tall, disc, tube."""
    if k.get("made"):
        import seven
        return seven.CASE[k["made"]](k)
    if k.get("opening") == "book":
        return book_case(k)
    form, c, fin = k.get("form", "pebble"), k["color"], k.get("finish", "satin")
    w, h, d = case_size(k)
    if form == "box":
        s = slab2((0, 0, 0), (w, 0, h), d, k.get("power", 4.6), k.get("edge", 4.2))
    elif form == "disc":
        s = slab2((0, 0, 0), (w, 0, h), d, 2.0, k.get("edge", 7))
    elif form == "tube":
        s = cylinder((-w, 0, 0), (w, 0, 0), h, 3.0)
    else:
        s = superbox((0, 0, 0), (w, d, h), k.get("power", 3.0))
    if k.get("jaw"):  # square on top, round below
        s = soft_both(4, s, slab2((0, 0, h * k["jaw"]), (w + 0.4, 0, h * (1 + k["jaw"])), d + 1, 3.6, k.get("edge", 4.2)))
    if k.get("ribs"):  # slanted ribs that run out over the front
        s = ribs(s, unit((0.95, 0, -0.32)), 6.2, 0.75, (-w * 0.62, -d * 0.6, -h * 0.2), w * 0.95)
    zs = h * k.get("split", 0.32)
    lidc = k.get("lid", c)
    p = []
    gap = 0.28
    lower, upper = half((0, 0, 1), zs - gap), half((0, 0, -1), -(zs + gap))
    white = luminance(c) > 0.45
    if k.get("hump"):  # the front rises in a wave
        x, wide, tall = k["hump"]
        lower = blend(5, lower, ellipsoid((x, -d * 1.1, zs), (wide, d * 0.9, tall)))
    base = soft_both(0.9, s, lower)
    if k.get("bib"):  # a broad raised panel, open at the top, between two lower shoulders
        bib = slab2((0, -d, h * 0.5), (w * k["bib"], 0, h * 1.36), d * 1.6, 3.4, 0.6)
        bib = blend(9, bib, box((0, -d, zs + 3), (w, d * 1.6, 3.5), 0.5))  # it widens to the corners at the top
        base = blend(1.2, base, soft_both(1.4, both(grow(s, 1.5), lower), bib))
    outer = s
    if k.get("lid_in"):  # the lid is smaller than what it closes
        s = slab2((0, 0, 0), (w * k["lid_in"], 0, h), d * 0.94, 7, k.get("edge", 4.2))
    lid = soft_both(0.9, s, upper)
    top_, s = s, outer
    clear = k.get("clear")
    seam = mat("#0c0d0f" if not white else "#6c7177", rough=0.6)
    core = both(grow(s, -1.1), box((0, 0, zs), (w, d, 1.2), 0.1))
    inner = paint(k.get("inside", "#e6e7e4" if white else "#1c1e21"), "satin")
    shell_paint, lid_paint = paint(c, fin), paint(lidc, k.get("lid_finish", fin))
    if clear:
        lid_paint = paint("#f3f5f6", "clear")
        if not opened:  # what shows through the lid: the tray
            p.append((soft_cut(0.8, both(grow(s, -2.4), half((0, 0, 1), zs + 1.5)), wells_of(w, h, d, zs + 1.5)), paint(k.get("inner", "#f2f3f2"), "satin")))
    if clear == "all":  # the whole outside is clear, over a solid middle
        block = both(grow(s, -3.0), half((0, 0, 1), zs - (1.0 if opened else 0.4)))
        p.append((soft_cut(0.8, block, wells_of(w, h, d, zs)) if opened else block, paint(k.get("inner", "#f2f3f2"), "satin")))
        p.append((shell(base, 1.5) if not opened else cut(base, grow(s, -1.5)), lid_paint))
        base = both(grow(s, -2.95), lower)
    if k.get("lidless"):  # a dock: the buds stand in it, there is nothing to open
        wells = union(ellipsoid((-w * 0.42, 0, zs + 1.0), (w * 0.33, d * 0.62, h * 0.55)), ellipsoid((w * 0.42, 0, zs + 1.0), (w * 0.33, d * 0.62, h * 0.55)))
        p.append((soft_cut(1.2, base, wells), shell_paint))
    elif not opened:
        p += [(shell(lid, 1.3) if clear else lid, lid_paint)] + ([] if clear == "all" else [(base, shell_paint)])
        if not clear:
            p.append((core, seam))
    elif k.get("opening") == "slide":  # the front stays, the top glides up and back
        well = grow(s, -2.0)
        wells = wells_of(w, h, d, zs)
        p.append((cut(base, both(well, half((0, 0, -1), -(zs - 1.2)))), shell_paint))
        p.append((soft_cut(0.8, both(well, half((0, 0, 1), zs - 1.0)), wells), inner))
        up = (0, d * 0.75, (h - zs) * 0.62)
        p.append((move(cut(lid, both(grow(s, -1.9), half((0, 0, 1), h - 4))), up), lid_paint))
        p.append((move(both(grow(s, -1.0), box((0, d * 0.3, zs + 1), (w * 0.86, d * 0.4, h * 0.30), 1)), (0, d * 0.75, 0)), inner))
    else:
        well = grow(s, -2.0)
        wells = wells_of(w, h, d, zs)
        tray = soft_both(0.6, well, half((0, 0, 1), zs - 1.0))
        if clear != "all":
            p.append((soft_cut(0.4, base, well), shell_paint))
            p.append((soft_cut(0.8, tray, wells), inner))
            # In the app the tray is one body with the case, and painted: two that touch along a line would flicker there
            p[-2][0].one = (soft_cut(0.8, soft_cut(0.5, base, both(well, half((0, 0, -1), -(zs - 1.0)))), wells), "~", grow(s, -2.15), p[-1][0])
        hinge = (0, d * k.get("hinge", 0.86), zs)
        hollow = shell(lid, 1.3) if clear else cut(lid, both(grow(top_, -1.9), half((0, 0, 1), h - 4)))
        if clear:  # open at the bottom
            hollow = cut(hollow, both(grow(top_, -1.3), half((0, 0, 1), zs + 2)))
        ang = -k.get("angle", 78)
        p.append((turn(hollow, (1, 0, 0), ang, hinge), lid_paint))
        if not clear:
            p.append((turn(cut(soft_both(0.6, grow(top_, -1.85), upper), both(grow(top_, -2.9), half((0, 0, 1), h - 5))), (1, 0, 0), ang, hinge), inner))
            p[-2][0].one = (turn(soft_cut(0.5, lid, soft_both(3, grow(top_, -2.9), half((0, 0, 1), h - 5))), (1, 0, 0), ang, hinge), "~", turn(grow(top_, -1.85), (1, 0, 0), ang, hinge), p[-1][0])
        for x in (-w * 0.42, w * 0.42):
            p.append((cylinder((x - 1.6, 0, zs - h * 0.40), (x - 1.6, 0, zs - h * 0.34), 0.7, 0.1), paint("#c9a869", "metal")))
            p.append((cylinder((x + 1.6, 0, zs - h * 0.40), (x + 1.6, 0, zs - h * 0.34), 0.7, 0.1), paint("#c9a869", "metal")))
    if k.get("lip"):  # the lining comes over the rim, and dips at the front
        rim = blend(5, half((0, 0, -1), -(zs - h * 0.10)), ellipsoid((-w * 0.16, -d, zs - h * 0.06), (w * 0.46, d * 1.5, h * 0.40)))
        over = cut(soft_both(0.35, grow(base, 0.15), rim), grow(s, -1.9))
        over.into = (base, rim)
        p.append((over, paint(k["lip"], "satin")))
    if k.get("rise") and opened:  # the lining stands a little above the rim
        rim = soft_both(0.5, grow(s, -1.0), both(half((0, 0, 1), zs + k["rise"]), half((0, 0, -1), -(zs - 2))))
        p.append((soft_cut(0.4, rim, grow(s, -2.4)), inner))
    led = k.get("led", "#dfe8d8")
    if led:
        p.append(decal(base, box((k.get("led_x", 0), -d, zs - h * k.get("led_z", 0.30)), (1.3, d, 0.42), 0.4), mat(led, rough=0.3) | {"glow": 1.0}, 0.12 if opened else 0.0))
    if k.get("band"):  # a strip in another colour along the opening
        strip = box((0, 0, zs - 1.7), (w + 2, d + 2, 0.9), 0.2)
        over = cut(both(grow(base, 0.14), strip), grow(s, -1.9))
        over.into = (base, strip)
        p.append((over, paint(k["band"], "metal")))
    if k.get("panel"):  # the front face in its own colour
        f, ff = k["panel"] if isinstance(k["panel"], tuple) else (k["panel"], "gloss")
        p.append((both(grow(s, 0.12), slab2((0, -d, (zs - h) / 2 + 0.6), (w * 0.8, 0, (zs + h) / 2 - 3.2), d * 0.9, 3.6, 0.6)), paint(f, ff)))
    if k.get("screen"):
        p.append((both(grow(s, 0.12), slab2((0, -d, (zs - h) / 2 + 1), (w * 0.52, 0, h * 0.34), d * 0.9, 5, 0.6)), mat("#07080a", rough=0.08, coat=0.8)))
        p.append((both(grow(s, 0.17), box((0, -d, (zs - h) / 2 + 1), (w * 0.24, d, 0.6), 0.5)), mat("#9fe870", rough=0.4) | {"glow": 1.2}))
    if k.get("dot"):
        p.append(decal(base, cylinder((w * 0.55, -d - 2, -h * 0.45), (w * 0.55, 0, -h * 0.45), 1.7, 0.2), paint(k["dot"], "gloss")))
    return joined(p)


def book_case(k):
    """A flat square case whose lid is its whole front, with a round metal dial let into one corner. Drawn closed."""
    c, fin = k["color"], k.get("finish", "matte")
    w, h, d = case_size(k)
    dial, at = w * 0.40, np.array((-w * 0.60, 0, h * 0.60))
    s = slab2((0, 0, 0), (w, 0, h), d, k.get("power", 7), k.get("edge", 3.0))
    s = soft_cut(0.4, s, cylinder(at - (0, d * 0.45, 0), at - (0, d + 9, 0), dial + 0.35, 0.1))  # where the dial sits
    front, back = soft_both(0.7, s, half((0, 1, 0), d * 0.30)), soft_both(0.7, s, half((0, -1, 0), -d * 0.30 - 0.5))
    ring = lambda r0, r1, x: cut(cylinder((x, -d - 4, -h * 0.66), (x, 0, -h * 0.66), r1, 0.1), cylinder((x, -d - 5, -h * 0.66), (x, 1, -h * 0.66), r0, 0.1))
    shade = "#0c0d0f" if luminance(c) < 0.45 else "#6c7177"
    p = [(front, paint(c, fin)), (back, paint(c, fin)), (grow(s, -1.0), mat(shade, rough=0.6))]
    p.append((soft_cut(0.5, cylinder(at - (0, d + 0.5, 0), at - (0, d * 0.46, 0), dial, 0.7), ellipsoid(at - (0, d + 4.4, 0), (dial * 0.86, 4.6, dial * 0.86))), paint(k["dial"], "metal")))
    p.append(recess(front, ring(2.5, 2.9, w * 0.24), mat(shade, rough=0.5)))
    p.append(recess(front, box((w * 0.50, -d, -h * 0.66), (2.6, d * 0.5, 2.6), 0.4), grille_of((0, -1, 0))))
    p.append(decal(front, cylinder((w * 0.76, -d - 4, -h * 0.66), (w * 0.76, 0, -h * 0.66), 2.9, 0.2), paint(k.get("mark", k["dial"]), "satin")))
    return joined(p)


# ---- headsets and neckbands ----------------------------------------------------------------------------------------

def headset(m):
    """Over the ears. cup: oval, round, tall, square; band: slim, wide, frame."""
    if m.get("made"):
        import seven
        return seven.WORN[m["made"]](m)
    c, fin = m["color"], m.get("finish", "matte")
    cup = m.get("cup", "oval")
    ry, rz, n = {"oval": (32, 39, 2.3), "round": (36, 36, 2.0), "tall": (29, 42, 2.8), "square": (32, 38, 3.8), "small": (27, 27, 2.0), "smalloval": (26, 31, 2.4)}[cup]
    pad = m.get("pad", "#1b1c1e" if luminance(c) < 0.6 else c)
    X, Z = 66, m.get("cups", -52)  # where the cups sit
    top = 78
    bw = {"slim": (7.5, 2.6), "wide": (14, 5.0), "frame": (9.5, 3.4)}[m.get("band", "slim")]
    ang = np.linspace(-np.pi * 0.5, np.pi * 0.5, 41)
    def arc(rx, rz_, z0, spread=1.0, lim=1.0):
        a = ang * lim
        return np.stack([np.sin(a) * rx, np.zeros_like(a), z0 + np.cos(a) * rz_], 1)
    parts = []
    outer = arc(70, top + 10, -12, lim=0.89)
    band = strap(outer, bw[0], bw[1])
    parts.append((band, paint(m.get("bandc", c), m.get("band_finish", fin))))
    for s in (-1, 1):  # the sleeve at each end, that the arm slides into
        a = np.linspace(0.76, 0.905, 6) * np.pi / 2
        sleeve = strap(np.stack([np.sin(a) * 70 * s, np.zeros_like(a), -12 + np.cos(a) * (top + 10)], 1), bw[0] + 0.7, bw[1] + 0.9)
        parts.append((sleeve, paint(m.get("bandc", c), "satin")))
    cushion = arc(70 - bw[1] - 2.6, top + 10 - bw[1] - 2.6, -12, lim=m.get("cushion", 0.46))
    parts.append((strap(cushion, bw[0] * 0.92, 4.2 if m.get("band") != "slim" else 3.4), mat(pad, rough=0.55, soft=0.05, grain=0.12, skin="leather")))
    for s in (-1, 1):
        x = s * X
        tilt = lambda f: turn(f, (0, 1, 0), s * 7, (x, 0, Z + 20))
        def outline(depth0, depth1, gy, gz, edge, power=n):
            return earcup((x + s * (depth0 + depth1) / 2, 0, Z), abs(depth1 - depth0) / 2, gy, gz, edge, power)
        deep = m.get("deep", 17)  # the outer face is a little domed, so the light runs over it
        shell_ = soft_both(5, outline(2, deep + 2.5, ry, rz, m.get("round", 8)), sphere((x + s * (deep + 1.5 - 105), 0, Z), 105))
        shell_f = tilt(shell_)
        # where its two halves meet
        line = tilt(both(outline(4.4, 5.1, ry + 4, rz + 4, 0.2), outside(shell_, 0.8)))
        def at_edge(deg, size, cx=x + s * 9.5, gy=ry, gz=rz, t=tilt):
            a = np.radians(deg)
            at = (cx, -np.sin(a) * gy, Z + np.cos(a) * gz)
            return t(turn(box(at, size, 0.8), (1, 0, 0), deg, at))
        parts.append((shell_f if m.get("ring") else soft_cut(0.5, shell_f, line), paint(c, fin)))
        body = parts[-1][0]
        body.plain = shell_f
        if not m.get("ring"):
            body.seam = tilt(outline(4.4, 5.1, ry + 4, rz + 4, 0.2)), mat("#08090a", rough=0.7)
        hole = grille_of((s, -0.3, 0), "#34383d" if luminance(c) < 0.6 else "#5b6066")
        parts.append(recess(body, at_edge(58, (0.9, 3.2, 5)), hole, 0.6))
        parts.append(recess(body, at_edge(128, (0.9, 1.6, 5)), hole, 0.6))
        parts.append(decal(body, at_edge(98, (1.7, 4.4, 5)), paint(c, "satin"), 0.35))
        cush = soft_cut(3, outline(-17, 2, ry + 0.5, rz + 0.5, 8), outline(-30, 1, ry * 0.56, rz * 0.62, 5))
        parts.append((tilt(cush), mat(pad, rough=0.55, soft=0.05, grain=0.12, skin="leather")))
        parts.append((tilt(outline(-8, 0, ry * 0.62, rz * 0.68, 1)), mat("#141517", rough=0.9)))
        depth = m.get("deep", 17)
        if m.get("ring"):
            parts.append((tilt(both(grow(shell_, 0.5), outline(4.2, 6.0, ry + 4, rz + 4, 0.3))), paint(m["ring"], "metal")))
        if m.get("face"):
            f, ff = m["face"] if isinstance(m["face"], tuple) else (m["face"], "satin")
            q = m.get("disc", 0.72)
            parts.append((tilt(both(grow(shell_, 0.6), outline(6, depth + 6, ry * q, rz * q, 1.0))), paint(f, ff)))
        if m.get("window"):  # a see-through round window over the works
            parts.append((tilt(outline(depth - 6, depth + 3.2, ry * 0.8, rz * 0.62, 2.4, 4.5)), paint("#eef1f2", "clear")))
            parts.append((tilt(outline(depth - 6, depth + 0.6, ry * 0.66, rz * 0.5, 0.8, 4.5)), paint(m["window"], "satin")))
            parts.append((tilt(outline(depth - 6, depth + 1.4, ry * 0.3, ry * 0.3, 0.6, 2.0)), paint("#2a2d31", "metal")))
        # the arm from the band to the cup
        arm = m.get("arm", "yoke")
        ac = paint(m.get("armc", c), m.get("arm_finish", fin))
        if arm == "yoke":
            yk = [(x + s * 6, y, Z + z) for y, z in ((-ry - 2.5, -2), (-ry * 0.96, rz * 0.45), (-ry * 0.62, rz * 0.98), (0, rz + 6.5), (ry * 0.62, rz * 0.98), (ry * 0.96, rz * 0.45), (ry + 2.5, -2))]
            parts.append((tilt(path(smooth_path(yk, 8), 2.6)), ac))
            parts.append((blend(3, capsule((x + s * 5, 0, Z + rz + 5), (s * 70, 0, -10), 3.0), capsule((s * 70, 0, -12), (s * 70, 0, 2), 4.4)), ac))
        elif arm == "stick":  # one slim bar into the middle of the cup
            line = np.array([(s * 69.2, 0, 6), (s * 70.2, 0, -6), (x + s * 7.5, 0, Z + rz + 2), (x + s * 9, 0, Z + rz * 0.72)])
            slider = m.get("armc") and ac or paint("#6f747a" if luminance(c) < 0.4 else "#a9adb1", "metal")
            parts.append((path(line, 2.5), slider))
            parts.append((tilt(capsule((x + s * 8.6, -3.4, Z + rz + 0.5), (x + s * 8.6, 3.4, Z + rz + 0.5), 3.9)), ac))
        else:  # a broad arm that runs into the cup
            parts.append((blend(8, box((s * 69.5, 0, -16), (4.6, 10.5, 20), 4), tilt(outline(3, depth - 3, ry * 0.5, rz * 0.9, 5))), ac))
        if m.get("boom") and s == 1:  # a microphone on an arm, turned down in front of the mouth
            pivot = np.array((x + s * (depth + 0.6), 0, Z))
            tip = pivot + (-9, -86, -30)
            parts.append((tilt(cylinder(pivot - (s * 3, 0, 0), pivot + (s * 2.6, 0, 0), 9.5, 1.0)), paint(m["boom"], "satin")))
            parts.append((tilt(capsule(pivot + (s * 2.5, 0, 0), tip, 5.0, 4.2)), paint(m["boom"], fin)))
        if m.get("dot") and s == 1:
            parts.append((tilt(cylinder((x + s * (depth - 2), 0, Z), (x + s * (depth + 0.9), 0, Z), 3.2, 0.3)), paint(m["dot"], "gloss")))
    return joined(parts, 0.3, 1.2)


def neckband(m):
    """A band round the neck with a bar at each end, and two buds on cords. slim: a cord with a small remote."""
    c, fin = m["color"], m.get("finish", "matte")
    p = []
    slim = m.get("slim")
    cable = 1.25
    arc = smooth_path([(-46, 0, -30), (-55, 2, 2), (-52, 5, 30), (-34, 8, 53), (0, 9, 62), (34, 8, 53), (52, 5, 30), (55, 2, 2), (46, 0, -30)], 12)
    p.append((path(arc, cable if slim else m.get("neck", 2.3)), mat(c, rough=0.55)))
    for s in (-1, 1):
        if slim:
            if s == 1:
                p.append((capsule((54.5, 1, -8), (50.5, 1, -24), 4.0), paint(c, fin)))
            else:
                p.append((capsule((-54.5, 1, -8), (-50.5, 1, -24), 4.0), paint(c, fin)))
        else:
            bar = turn(box((s * 47.5, 0, -34), (5.2, 3.8, 19), 3.6), (0, 1, 0), s * 10, (s * 47.5, 0, -34))
            p.append((bar, paint(m.get("bar", c), fin)))
            p.append((both(grow(bar, 0.3), box((s * 47, 0, -47), (12, 8, 0.8), 0.2)), paint(m.get("ring", "#7d8288"), "metal")))
            if s == 1:
                for i in range(3):
                    p.append((both(grow(bar, 0.5), box((s * 49, 0, -26 - i * 6), (12, 1.5, 1.9), 0.8)), mat("#2b2e33" if luminance(c) < 0.5 else "#c9cccf", rough=0.5)))
        end = (s * 45.0, 0, -51) if not slim else (s * 46, 0, -30)
        cord = smooth_path([end, (s * 39, -2, -66), (s * 22, -5, -62), (s * 13, -7, -38), (s * 13.5, -8, -16)], 12)
        p.append((path(cord, 0.95), mat(m.get("cord", c), rough=0.55)))
        at = np.array((s * 13.5, -8.0, -9.0))
        body = ellipsoid(at, (6.2, 6.6, 7.4))
        ax = unit((s * -0.62, -0.62, 0.48))
        whole = blend(3, body, capsule(at, at + ax * 7, 5.0, 3.6), capsule(at, at + np.array((0, 0, -9)), 3.4, 2.0))
        p.append((whole, paint(m.get("bud", c), m.get("bud_finish", "satin"))))
        p.append((both(grow(whole, 0.3), cylinder(at + ax * 3.6, at + ax * 4.8, 9, 0.1)), paint(m.get("ring", "#7d8288"), "metal")))
        p += eartip(at + ax * 6.6, ax, m.get("tip") or ("#f1f1ee" if luminance(c) > 0.45 else "#17181a"), 1.0)
    return p


def bone(m):
    """Sits on the cheekbones: a pad before each ear, a hook over it, a thicker part behind, and a wire round the back of the head."""
    c, fin = m["color"], m.get("finish", "matte")
    p = []
    wire = smooth_path([(-57, 30, -2), (-60, 58, -4), (-44, 92, -5), (0, 108, -5), (44, 92, -5), (60, 58, -4), (57, 30, -2)], 12)
    p.append((path(wire, 1.5), mat(c, rough=0.5, grain=0.1, skin="rubber")))
    for s in (-1, 1):
        x = s * 57
        pts = smooth_path([(x, 30, -4), (x, 24, 8), (x, 12, 15), (x - s * 1, -2, 14), (x - s * 3, -13, 4), (x - s * 5, -20, -7)], 10)
        n = len(pts)
        hook = path(pts, 2.2, [3.9 - 1.9 * min(1, i / (n * 0.45)) for i in range(n)])
        behind = capsule((x, 31, 3), (x, 33, -17), 5.4, 4.6)
        pad = turn(superbox((x - s * 7, -23, -11), (4.6, 7.6, 10), 3.2), (0, 0, 1), s * 24, (x - s * 7, -23, -11))
        body = blend(5, hook, behind, pad)
        p.append((body, paint(c, fin)))
        p.append(decal(body, turn(box((x + s * 6, -23, -11), (10, 4.2, 6.2), 3), (0, 0, 1), s * 24, (x - s * 7, -23, -11)), paint(m.get("face", c), "satin")))
        p.append(recess(body, box((x + s * 2, 33, -16), (9, 1.8, 0.9), 0.7), grille_of((s, 0, 0))))
    return joined(p, 0.2, 0.8)


def bud(m, right=False):
    """The parts of the left bud; with right, the same shapes with the right one's marks (the studio mirrors them)."""
    if m.get("made"):
        import seven
        return seven.BUD[m["made"]](m, right)
    return joined(BUDS[m["kind"]](m, right))
