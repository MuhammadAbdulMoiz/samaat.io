"""Writes down how each model is made, so that the app can build it, draw it from any side, and turn it.

    python recipes.py                 every model
    python recipes.py sony.wf-c510    only these

One small file per model, `devices/<maker>/<model>.shape`, next to its pictures. It holds the shapes of shapes.py as the
steps that make them (sdf.py), what each part is made of in every colour, and how the pieces stand together. It needs
only numpy: no Blender. Run it after a change to models.py, shapes.py or sdf.py.

A line is one step, numbered from 0:  name numbers… #steps…
Then the materials, a line each, numbered from 0 as well:  colour finish numbers (see `material`)
Then the pieces of every colour:  piece part part …, where a part is step/material, and +step/material for each place on
its surface that is something else: + for a piece let in (a face plate, a slot, a dot), ~ for a skin that lies on it. For a picture, those
are bodies of their own, let into the first with a fine gap. The app paints them, with a line for the gap: sharp at any size, and less to build.
The lining of a case is painted in the same way (`one` in shapes.py).
"""
import argparse
import re
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import shapes  # noqa: E402
from models import M, looks  # noqa: E402
from render import BUD_VIEW, CASE_VIEW, STANDS, WORN, can_open, files, seat, standing_place  # noqa: E402

VERSION = 1


def number(v):
    return f"{float(v):.3f}".rstrip("0").rstrip(".").replace("-0.", "-.").removeprefix("0") or "0"


class Steps:
    """The steps of a model, each written once however often it's used."""

    def __init__(self):
        self.lines, self.known = [], {}

    def add(self, f):
        name, args = f.tree
        if name in ("union", "both", "blend") and len([a for a in args if callable(a)]) == 1:
            return self.add(next(a for a in args if callable(a)))
        if name == "capsule" and args[3] is None:  # as thick at both ends
            args = [*args[:3], args[2]]
        numbers, steps = [], []
        if name in ("path", "strap"):
            numbers.append(len(args[0]))
        for a in args:
            if callable(a):
                steps.append(f"#{self.add(a)}")
            elif a is not None and name != "ink":
                numbers += np.asarray(a, float).ravel().tolist()
        if name == "path":  # a radius for every point; `flat` isn't used by any shape
            points, radius, radii, flat = args
            assert flat is None
            numbers = [len(points), *np.asarray(points, float).ravel(), *(radii if radii is not None else [radius])]
        if name == "ink":  # half a line's width, the box around them all, then every line with how many points it has
            lines, width = args
            every = np.concatenate([np.asarray(a, float) for a in lines])
            numbers = [width / 2, *every.min(0), *every.max(0)]
            for a in lines:
                numbers += [len(a), *np.asarray(a, float).ravel()]
        line = " ".join([name, *map(number, numbers), *steps])
        if line not in self.known:
            self.known[line] = len(self.lines)
            self.lines.append(line)
        return self.known[line]


def material(m):
    """colour skin rough metal coat soft clear grain glow, and the axis of a mesh's holes."""
    return " ".join([m["color"], m["skin"], *(number(m.get(k) or 0) for k in ("rough", "metal", "coat", "soft", "clear", "grain", "glow")), *map(number, m["axis"] or ())])


def painted(parts):
    """[(shape, material, [(how, place, material), …])]: what is let into a body, or lies on it like a skin, is only painted on it."""
    if all(len(p) == 3 for p in parts):  # seven.py says itself what is painted on what
        return parts
    out = []
    linings = {}  # what lines another part, by its shape: that part's list
    for f, m in parts:
        one = getattr(f, "one", None)
        f, seam, known = getattr(f, "plain", f), getattr(f, "seam", None), getattr(f, "known", f)
        if known in linings:
            linings.pop(known).append(m)
            continue
        name, args = f.tree
        body = place = None
        if hasattr(f, "into"):
            body, place = f.into
        elif name == "both" and args[0].tree[0] == "grow" and args[0].tree[1][1] <= 0.35:
            body, place = args[0].tree[1][0], args[1]
        under = next((p for p in out if body is not None and (p[3] is body or p[3].tree[0] in ("cut", "soft_cut") and body in p[3].tree[1][:2])), None)
        if under and (not hasattr(f, "into") or f.tree[0] == "cut" or -0.7 < f.tree[1][1].tree[1][1] <= 0.36):
            under[2].append(("+" if hasattr(f, "into") else "~", place, m))
        else:
            lining = []
            if one:
                f, *how, its = one
                linings[its] = lining = how
            out.append((f, m, [("~", *seam)] if seam else [], known, lining))
    return [(f, m, on + ([tuple(lining)] if lining else [])) for f, m, on, _, lining in out]


def recipe(id):
    steps, materials, pieces = Steps(), {}, []

    def piece(name, parts):
        def one(f, m):
            return f"{steps.add(f)}/{materials.setdefault(material(m), len(materials))}"
        made = ["".join([one(f, m), *(how + one(*p) for how, *p in on)]) for f, m, on in painted(parts)]
        pieces.append(" ".join([name, *made]))

    seen = M[id]
    views = []
    for i, (name, _, m) in enumerate(looks(id)):
        key = re.sub("[^a-z0-9]", "-", name.lower()) if i else "-"  # as DeviceProfileDb makes it from the colour's name
        pieces.append(f"look {key} {number(shapes.luminance(m['color']))} {number(shapes.luminance((m['case'] or m)['color']))}")
        if m["case"] is None:
            piece("whole", WORN[m["kind"]][0](m))
        else:
            piece("left", shapes.bud(m))
            right = shapes.bud(m, True)
            if m.get("made") or [material(p[1]) for p in right] != [material(p[1]) for p in shapes.bud(m)]:
                piece("right", right)
            piece("case", shapes.case_parts(m["case"], can_open(m["case"])))
    if seen["case"] is None:
        view = WORN[seen["kind"]][1]
        views.append(f"view whole {number(view['yaw'])} {number(view['pitch'])} {number(view.get('fill', 0.94))}")
    else:
        views += [f"view bud {BUD_VIEW['yaw']} {BUD_VIEW['pitch']} .94", f"view case {CASE_VIEW['yaw']} {CASE_VIEW['pitch']} .94", "view whole -20 14 .92"]
        x, up = standing_place(seen)
        views.append(f"stand {number(x)} -1 {number(up)} 7 -9")
        if seat(seen) is not None:  # and where it sits while it isn't in use
            views.append(f"seat {number(seat(seen))}")
    if seen.get("made"):  # its own measures of how it stands, a finer cut, and its studio
        views = [v if not v.startswith("stand") or "stand" not in seen else "stand " + " ".join(map(number, seen["stand"])) for v in views]
        views = [v if not v.startswith("seat") or "seat" not in seen else f"seat {number(seen['seat'])}" for v in views]
        if "yaw" in seen:
            views[0] = f"view whole {number(seen['yaw'])} 10 {number(seen.get('fill', .92))}"
        views += [f"studio {seen.get('studio', 2)}", f"cells {seen.get('cells', 100)}"]
    return "\n".join([f"samaat-shape {VERSION}", *views, *steps.lines, "materials", *materials, "pieces", *pieces]) + "\n"


if __name__ == "__main__":
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("ids", nargs="*")
    o = a.parse_args()
    known = files()
    for id in o.ids or M:
        known[id].with_suffix(".shape").write_text(recipe(id), encoding="utf-8", newline="\n")
