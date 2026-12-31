"""Contact sheets of the pictures, every colour, on a dark and a light ground.

    python sheet.py out.png                every model
    python sheet.py out.png sony. bose.    only ids that start like this
    python sheet.py out.png --from DIR …   the masters in this folder instead of the app's files
"""
import argparse
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
from render import files, names  # noqa: E402
from models import M, looks  # noqa: E402

GROUND = {"dark": "#1b1d22", "light": "#ececec"}
ACROSS, WIDE, HIGH = 8, 300, 250


def sheet(out, sets, ground):
    im = Image.new("RGB", (ACROSS * WIDE, -(-len(sets) // ACROSS) * HIGH), ground)
    d, font = ImageDraw.Draw(im), ImageFont.load_default(14)
    for i, (label, folder, n) in enumerate(sets):
        x, y = i % ACROSS * WIDE, i // ACROSS * HIGH
        places = {"whole": (200, 0, 15), "left": (100, 195, 10), "case": (100, 195, 115)} if "left" in n else {"whole": (220, 40, 5)}
        for piece, (px, dx, dy) in places.items():
            if (folder / n[piece]).exists():
                p = Image.open(folder / n[piece]).convert("RGBA").resize((px, px), Image.LANCZOS)
                im.paste(p, (x + dx, y + dy), p)
        d.text((x + 8, y + HIGH - 22), label, font=font, fill="#8a8f98")
    im.save(out)


if __name__ == "__main__":
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("out")
    a.add_argument("ids", nargs="*")
    a.add_argument("--from", dest="masters", type=Path)
    o = a.parse_args()
    known, sets = files(), []
    for id in M:
        if not o.ids or any(id.startswith(i) for i in o.ids):
            stem = id if o.masters else known[id].stem
            sets += [(f"{id.split('.', 1)[1]} {name or ''}", o.masters or known[id].parent, names(id, stem + slug)) for name, slug, _ in looks(id)]
    for name, ground in GROUND.items():
        sheet(o.out.replace(".png", f"-{name}.png"), sets, ground)
