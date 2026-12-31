"""Draws the pictures of the models that have no photo, and writes their names into the device files.

    python render.py                     every picture that is missing
    python render.py sony.wf-c510 ...    only of these (delete a picture to draw it again)
    python render.py --write-json        only write the picture lines of the device files

Needs Python 3.13 with bpy, scikit-image and pillow. See README.md.
"""
import argparse
import os
import re
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
DEVICES = HERE.parent.parent / "devices"

PIECE, WHOLE = 336, 512  # pixels of a piece and of the whole
PACKED = dict(quality=82, method=6, alpha_quality=85)

import shapes  # noqa: E402
from models import M, looks  # noqa: E402


def files():
    """id -> its json file."""
    out = {}
    for f in DEVICES.glob("*/*.json"):
        if f.name.startswith("_"):
            continue
        m = re.search(r'^\s*"id":\s*"([^"]+)"', f.read_text(encoding="utf-8"), re.M)
        if m:
            out[m.group(1)] = f
    return out


def names(id, stem):
    """The pictures a model has in one colour."""
    if M[id]["case"] is None:
        return {"whole": f"{stem}.webp"}
    return {"whole": f"{stem}.webp", "left": f"{stem}-left.webp", "right": f"{stem}-right.webp", "case": f"{stem}-case.webp"}


def can_open(case):
    return case.get("opening") not in ("none", "book")


BUD_VIEW, CASE_VIEW = dict(yaw=-20, pitch=9), dict(yaw=-24, pitch=20)


WORN = {  # what has no case, and how it is seen
    "headset": (lambda m: shapes.headset(m), dict(yaw=-32, pitch=10, fill=0.89)),
    "neckband": (lambda m: shapes.neckband(m), dict(yaw=0, pitch=8)),
    "bone": (lambda m: shapes.bone(m), dict(yaw=-38, pitch=24, fill=0.92)),
}


def draw(id, folder, stem, samples=16, masters=False):
    """Every colour of a model that isn't there yet. The shapes are worked out once; a colour is only other paint."""
    todo = [(m, stem + slug) for _, slug, m in looks(id) if not all((folder / n).exists() for n in names(id, stem + slug).values())]
    if not todo:
        return
    import studio
    case = M[id]["case"]
    if case is None:
        build, view = WORN[M[id]["kind"]]
        whole = studio.model(build(M[id]), 230, 0.4)
        for m, stem in todo:
            studio.new_studio(samples, shapes.luminance(m["color"]), bool(m.get("window")))
            shot(folder / f"{stem}.webp", studio.put(painted(whole, build(m))), WHOLE, masters, **view)
        return
    opens = can_open(case)
    left, boxes = studio.model(shapes.bud(M[id])), {}
    for m, stem in todo:
        light, case_light = shapes.luminance(m["color"]), shapes.luminance(m["case"]["color"])
        clear = bool(m.get("clear") or m["case"].get("clear"))
        n = {k: folder / v for k, v in names(id, stem).items()}
        pair = {"left": painted(left, shapes.bud(m)), "right": studio.mirrored(left, shapes.bud(m, True))}
        parts, clear_case = shapes.case_parts(m["case"], opens), m["case"].get("clear")
        if clear_case not in boxes:  # a see-through case has other parts than a solid one in another colour
            boxes[clear_case] = studio.model(parts, least=0.16)
        closed = painted(boxes[clear_case], parts)
        for side, sign in (("left", 1), ("right", -1)):
            studio.new_studio(samples, light, clear)
            shot(n[side], studio.put(pair[side]), PIECE, masters, **dict(BUD_VIEW, yaw=BUD_VIEW["yaw"] * sign))
        studio.new_studio(samples, case_light, clear)
        shot(n["case"], studio.put(closed), PIECE, masters, **CASE_VIEW)
        # The whole is drawn last, so a model with one has all its pictures
        shot(n["whole"], together(m, pair, closed, samples, (light + case_light) / 2, clear), WHOLE, masters, yaw=-20, pitch=14, fill=0.92)


def painted(meshes, parts):
    return [None if mesh is None else (*mesh[:3], m) for mesh, (_, m) in zip(meshes, parts)]


def shot(path, points, px, masters, **view):
    import studio
    from PIL import Image
    with tempfile.TemporaryDirectory() as tmp:
        exr = os.path.join(tmp, "x.exr")
        studio.shoot(exr, points, px, **view)
        # Masters keep every pixel; `--pack` makes the small files of the app from them
        Image.fromarray(standing(studio.developed(exr)), "RGBA").save(path, "WEBP", **(dict(lossless=True) if masters else PACKED))


def standing(picture, foot=0.055):
    """A wide, low shape leaves room under it in a square picture; it moves down, since the app stands pictures on the floor."""
    import numpy as np
    low = np.nonzero((picture[..., 3] > 60).any(axis=1))[0].max()
    down = round(len(picture) * (1 - foot)) - 1 - low
    return np.roll(picture, down, axis=0) if down > len(picture) * 0.03 else picture


def together(m, pair, case, samples, light, clear):
    """The buds just out of their case; returns the points, for framing."""
    import numpy as np
    import studio
    from mathutils import Matrix
    studio.new_studio(samples, light, clear)
    pts = [studio.put(case)]
    x, up = standing_place(m)
    for side, s in (("left", -1), ("right", 1)):
        place = Matrix.Translation((s * x, -1, up)) @ Matrix.Rotation(np.radians(s * 7), 4, "Y") @ Matrix.Rotation(np.radians(s * -9), 4, "Z")
        pts.append(studio.put(pair[side], place))
    return np.vstack(pts)


def standing_place(m):
    """Where a bud stands out of its case: how far to the side, and how high."""
    w, h, _ = shapes.case_size(m["case"])
    apart, up = STANDS.get(m["kind"], (14, 14))
    if m["case"].get("opening") == "book":  # nothing to stand in: just above it
        return w * 0.52, h + m.get("length", 24) + 6
    if m["kind"] == "stem":
        up = m.get("length", 24) - 7  # the end of the stem is still in the case
    return max(apart, w * 0.42), h * m["case"].get("split", 0.32) + up


def seat(m):
    """How high a bud sits in its open case; None in one that hides it."""
    if m["case"].get("opening") == "book":
        return None
    return case_rim(m) + {"stem": 2.0, "pebble": 3.5, "clip": 5.5, "hook": 5.0, "live": 4.5, "loop": 5.0}.get(m["kind"], 4.0)


def case_rim(m):
    return shapes.case_size(m["case"])[1] * m["case"].get("split", 0.32)


# How far from the middle a bud stands, and how far above the rim, by kind
STANDS = {"pebble": (14, 13), "clip": (15, 16), "hook": (23, 12), "live": (12, 16), "loop": (14, 15)}


def write_json(id, path):
    """Puts the picture lines after "verifiedFirmware", keeping the file's comments and layout."""
    def files_of(slug):
        n = names(id, path.stem + slug)
        out = f'"image": "{n["whole"]}"'
        pieces = f'"images": {{ "left": "{n["left"]}", "right": "{n["right"]}", "case": "{n["case"]}" }}' if "left" in n else None
        return out, pieces

    whole, pieces = files_of("")
    lines = [MARK, f"  {whole},"] + ([f"  {pieces},"] if pieces else [])
    named = [(name, slug, m) for name, slug, m in looks(id) if name]
    if named:
        lines.append('  "colours": [')
        for i, (name, slug, m) in enumerate(named):
            more = "" if not slug else ", " + ", ".join(filter(None, files_of(slug)))
            lines.append(f'    {{ "name": "{name}", "swatch": "{m["color"]}"{more} }}{"," if i < len(named) - 1 else ""}')
        lines.append("  ],")
    text = path.read_text(encoding="utf-8")
    text = re.sub(re.escape(MARK) + r'\n  "image".*\n(  "images".*\n)?(  "colours": \[\n(    .*\n)+  \],\n)?', "", text)
    new, count = re.subn(r'(^  "verifiedFirmware":.*\n)', lambda m: m.group(1) + "\n".join(lines) + "\n", text, count=1, flags=re.M)
    if count != 1:
        raise SystemExit(f"{path}: no verifiedFirmware line to put the pictures after")
    path.write_text(new, encoding="utf-8")


MARK = "  // Samaat's own drawing, made by tools/pictures; not a photo."


def pack(masters, path, id):
    """The app's small files from the masters."""
    from PIL import Image
    for _, slug, _ in looks(id):
        for a, b in zip(names(id, id + slug).values(), names(id, path.stem + slug).values()):
            Image.open(masters / a).save(path.parent / b, "WEBP", **PACKED)


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("ids", nargs="*")
    a.add_argument("--write-json", action="store_true", help='write the "image", "images" and "colours" lines')
    a.add_argument("--out", type=Path, help="draw masters here (named by id, nothing lost) instead of the app's files in devices/")
    a.add_argument("--pack", type=Path, help="make the app's files from the masters in this folder")
    a.add_argument("--part", default="0/1", help="n/of: draw only this share, to run several at once")
    o = a.parse_args()
    known = files()
    share, of = map(int, o.part.split("/"))
    for id in (o.ids or list(M))[share::of]:
        f = known.get(id)
        if o.write_json:
            write_json(id, f)
        if o.pack:
            pack(o.pack, f, id)
        if o.write_json or o.pack:
            continue
        folder = o.out or f.parent
        folder.mkdir(parents=True, exist_ok=True)
        try:
            draw(id, folder, f.stem if o.out is None else id, masters=o.out is not None)
            print("drew", id, flush=True)
        except Exception as e:  # one bad line in models.py doesn't stop the rest
            print("FAILED", id, repr(e), flush=True)


if __name__ == "__main__":
    main()
