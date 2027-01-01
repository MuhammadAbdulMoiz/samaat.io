"""The still pictures of the models in seven.py, drawn by the app's own painter: what one sees first is exactly what then turns.

    python stills.py                      every model of seven.py, in every colour
    python stills.py nothing.cmf-buds     only these

Run recipes.py first. It needs the .NET SDK, numpy and Pillow; no Blender.
"""
import re
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from models import M, looks  # noqa: E402
from render import PACKED, files, names  # noqa: E402

PIXELS, TIMES = 512, 3


def main(ids):
    from PIL import Image
    subprocess.run(["dotnet", "build", str(HERE / "draw"), "-c", "Release", "-v", "q", "-nologo"], check=True, stdout=subprocess.DEVNULL)
    known = files()
    with tempfile.TemporaryDirectory() as tmp:
        for id in ids or [i for i in M if M[i].get("made")]:
            path, asks, outs = known[id], [], []
            for i, (name, slug, _) in enumerate(looks(id)):
                key = re.sub("[^a-z0-9]", "-", name.lower()) if i else "-"
                for piece, file in names(id, path.stem + slug).items():
                    outs.append((path.parent / file, f"{tmp}/{len(outs)}"))
                    asks += [str(path.with_suffix(".shape")), key, piece, "0", outs[-1][1]]
            size = PIXELS * TIMES
            subprocess.run(["dotnet", str(HERE / "draw/bin/Release/net10.0/Draw.dll"), str(size), *asks], check=True)
            for out, raw in outs:
                picture = Image.frombuffer("RGBa", (size, size), Path(raw).read_bytes(), "raw", "BGRa", 0, 1)
                picture.resize((PIXELS, PIXELS), Image.LANCZOS).convert("RGBA").save(out, "WEBP", **PACKED)
            print(id, len(outs))


if __name__ == "__main__":
    main(sys.argv[1:])
