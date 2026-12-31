# Every earbud its own picture, 2026-12-30

**Status:** branch `claude/earbud-pictures`, into `dev`, after the Bluetooth link and the rule book round it is built on. The phone's half is in samaat-mobile's record of the same name. · **Date:** 2026-12-30

## Why this work happened

The owner asked that each earbud be recognised by its own image, first with simple drawings, then with "a realistic touch" (shade, lighting, grain), with models and colours to choose from. Of 250 known models, 7 had a photo.

## Why not the makers' pictures

They were looked for first. The terms of Samsung, Sony, Sennheiser, JBL, Soundcore, HUAWEI, HONOR, OPPO, realme and Nothing limit their product pictures to personal use or forbid passing them on, and this repository is public. Free photo collections (CC0) show no model we could name. So Samaat draws its own: written from facts in words, no picture traced or copied, no logo.

The seven photos that were already here stayed at first. Since [2026-12-31](2026-12-31-turning-models.md) those models are drawn too, and the photos are gone.

## Decisions

- **Shapes from words, rendered.** `tools/pictures` turns one line per model into a solid shape and renders it with Blender's Cycles under one set of lights. One hand draws them all, so the set matches, and a wrong detail is a changed word.
- **Colours are separate pictures.** Recolouring in the app would tint tips, metal and shadows too. Each colour is the same shape in other paint. The hex values are our reading of the makers' colour names.
- **The case is open.** It shows what it is, and the buds can come out of it.
- **A model known only by its picture says so.** 55 popular models that no driver supports have a name and a picture, `driver: none` and no features. Their notes say what doesn't work.
- **"Change look" has levels.** Automatic, the colours of the model on show, your own photo, the two "?" looks, then every other model by maker. On the phone each level takes the list's place.
- **Your own photo stays on the device.** Samaat keeps a small WebP copy (at most 1024 px, turned upright) without what the camera wrote into it. The chosen file can be anything, so its size and dimensions are checked before it is unpacked. HEIC can't be read, and Samaat says so.
- **Motion explains one thing.** When earbuds connect, each bud rises out of the case and goes to its ring, in 0.8 s. Not at start, and not with "Reduce motion".

## Checked

`CataloguePictureTests` (every model has its own picture, every colour all its pieces, no file unused or large, picture-only models claim nothing and match only themselves), `ArtworkLookTests`, `OwnPictureTests`, `LookTests` and `MotionTests`. All drawings were looked at on contact sheets, dark and light.

Not checked: the app on a real Windows PC and phone, and the drawings beside the real earbuds. The names of the 55 picture-only models are the names they are sold under, not names seen over Bluetooth.

## Where the facts come from

Dimensions, shapes and colour names: the makers' product and specification pages (apple.com, mi.com, soundcore.com, sony.com press pages, shokz.com, boat-lifestyle.com), Wikipedia (Galaxy Buds, Pixel Buds, AirPods Max), and reviews and news at GSMArena, SoundGuys, What Hi-Fi?, TechRadar, Tom's Guide, Android Central, XDA, Trusted Reviews, Expert Reviews, Notebookcheck, StereoNET, ecoustics, Cashify and MBReviews. Where a source gave no shape, the line follows the form its product family is known for.
