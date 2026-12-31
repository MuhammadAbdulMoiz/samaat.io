# Samaat's own pictures of the earbuds

Every model in `devices/` that has no photo gets a picture drawn here: the shape is built from a few words about it, lit like a product photo, and rendered. No maker's picture is copied or traced and no logo is drawn. Why: [decision record](../../docs/decisions/2026-12-30-earbud-pictures.md).

## Change or add a model

1. Add its line to `models.py`: the kind (stem, pebble, clip, hook …), the colour, the finish, the case. Take the facts from the maker's page or a review, in words.
2. Add the colours it is sold in to the list lower down in `models.py`. The first one is the default.
3. Draw it, look at it, and write its lines into the device file:

```bash
python render.py sony.wf-c510               # only what's missing; delete a picture to draw it again
python sheet.py sheet.png sony.wf-c510      # all its colours on one sheet, dark and light
python render.py --write-json sony.wf-c510  # "image", "images" and "colours" in devices/sony/wf-c510.json
```

It needs Python 3.13 with `bpy` (Blender as a module, 5.3), `scikit-image` and `pillow`. One colour of a pair takes about 20 seconds on four cores. `--out DIR` keeps lossless masters by model id and `--pack DIR` makes the app's small files from them, so a new size or quality needs no new drawing.

## Files

| File | What it does |
|---|---|
| `sdf.py` | Shapes as distance functions: rounded boxes, tubes, soft joints, grooves |
| `shapes.py` | The parts of a bud, a case, a headset and a neckband, from a model's few words |
| `studio.py` | Materials, the lights, the camera and the film's tone |
| `models.py` | What each model looks like, and its colours |
| `render.py` | Draws, packs, and writes the device files |
| `sheet.py` | Contact sheets, for looking at many at once |

The app's files are WebP: 336 px for a bud or a case, 512 px for the whole.
