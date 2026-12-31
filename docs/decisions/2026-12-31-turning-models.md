# Models you can turn, 2026-12-31

**Status:** in version 1.3.0; the faster drawing came after it. · **Date:** 2026-12-31

## Why this work happened

Seven models still showed a photo. The owner asked for models of those too, "because the images can have low quality", and for a rotation of the 3D model on Overview.

## The last seven photos are gone

ParadoX-E, Buds T200 Lite, Quantum Zbuds, Nebula, CMF Buds, Bose QC Headphones and the Microsoft Modern Wireless Headset are now drawn by `tools/pictures` like the other 298, in the 24 colours they are sold in. That also settles the open question of whether those photos may be published: they no longer are.

The first drawings of these seven were made from descriptions alone, and the owner saw that the Quantum didn't match. All seven were then held beside their old photo and described again: the Quantum's flat, pointed stem with its groove and its angular case, the ParadoX-E's ribbed band, and so on. Makers' logos and names are left out on purpose. The Bose drawing follows the QuietComfort Headphones, which is what the known product number most likely is; the old photo showed the QC Ultra.

## How it turns: three ways compared

| Way | What it costs | Verdict |
|---|---|---|
| Frames drawn beforehand, 24 per piece | 598 colour sets, 3 pieces each: about 43,000 pictures, several hundred MB; 15° steps are visible in a slow drag | No |
| The graphics card, through OpenGL in Avalonia | Not on every computer (remote sessions, old drivers), a second way to draw, and it can't be shown in the floor's reflection or tested without a screen | No |
| **Drawn on the processor, from the recipe that made the picture** | 0.8 MB of text for all 305 models, 0.3 MB of the download; no library. Without the photos the app is 1.9 MB smaller than before | **Yes** |

A picture's shape was already a list of steps (a box, a tube, a cut) and words for its materials. `recipes.py` writes that list down as `devices/<maker>/<model>.shape`. The app (`Samaat.UI/Solids`) reads it, builds the surface from the same distance functions, and draws it under the same lamps through the same lens. So every angle and colour comes out of one small file, and the first frame is the picture that was already there.

It isn't Blender: no light bounces between surfaces, only an estimate of it, and clear plastic doesn't bend what is behind it. At the size on the page the two are hard to tell apart.

## How it moves

- **A drag turns it with the hand**, one to one: across a piece is half a turn. Every piece turns about the spot it stands on, inside its own battery ring; rings and figures stay still.
- **Let go while moving and it glides on**, slowing down without swinging past. When it would stop within 24° of the front it stops at the front, since that is the view people know.
- **Left and Right turn it by 30°, Home brings the front back.** A button turns it round once in 4 s, slow at both ends; another press ends that at the front.
- **When earbuds connect** they swing round to the front while they come out of their case. That is the only movement nobody asked for at that moment.
- **Reduce motion:** it follows the hand and the keys, and nothing moves by itself.

At rest nothing is drawn and nothing is running.

## When it can't

The picture is always there first. The model is built behind the page (well under a second to about two) and fades in over it. A missing or damaged file, an unknown pair, or your own photo leaves the picture and hides the button. On a slow computer the model is drawn with fewer pixels while it moves, and in full when it stops.

## Faster, for phones

On the owner's Android phone a moving piece took 75 ms, more than the phone app allows, so it kept the still picture. Where the time went, on one core of a 2.3 GHz server, one case at 180 pixels:

- **Triangles smaller than a pixel.** A case has about 165,000 of them for 23,000 pixels. While it moves it's now drawn from about a quarter: corners closer than a 72nd of the piece that face the same way are one (`ShapeMesh.Simpler`).
- **Light on corners nobody sees.** What is in front is found first, and only those corners are lit.
- **Paint under paint.** Where a painted place covers all of a spot, what is under it isn't worked out any more, and what is the same all over a material is worked out once.
- **Empty rows and columns** of the canvas are skipped.

| Median of a moving frame, one core | Before | After |
|---|---|---|
| ParadoX-E, case | 22 to 24 ms | 10 to 11 ms |
| ParadoX-E, bud | 8 to 9 ms | 6 ms |
| Quantum Zbuds, case | 16 to 17 ms | 9 ms |
| Quantum Zbuds, bud | 7 ms | 4 to 5 ms |

The still picture is the same, bit for bit. Moving ones were compared on twelve pieces, see-through ones and headsets among them: 0.2 to 3 of 255 apart on average, along edges.

Two more ways were looked at. Drawing on the graphics card stays out for the reasons above. Fewer pixels would have been faster still, and visible.

## A bud that isn't in use is in the case

The owner: "If one is connected, show one outside the box. If two are connected, show both outside the box."

- **Only what the earbuds report counts**: in the case, not connected, or charging, since a bud charges only in its case. Nothing is guessed from a level that is missing for another reason. Both "not connected" on earbuds that are connected makes no sense, so it moves nothing.
- **Out at once, in after 3 s.** A reading that drops out for a moment moves nothing. The words under it change with the picture.
- The level stays under the bud's ring, which goes pale, with "in the case" or "not connected" beside its name.
- Earbuds that aren't connected to this computer are both in the case.
- The model has a mark for how deep a bud sits (`seat` in the `.shape` file). Headsets, closed cases and earbuds Samaat doesn't know look as before.

| What they say about each bud | Makers |
|---|---|
| In the case or in use | Samsung |
| Not connected | Sony, Bose, SOUNDPEATS and others on the serial protocol, and, inferred from an empty level, Audionic ParadoX-E and other Jieli models, Huawei and Honor |
| Charging | the ones above, Nothing and CMF, realme, OPPO and OnePlus, Fast Pair (Buds T200 Lite), Edifier, some Soundcore |
| Nothing: one level for the pair | Zero Lifestyle Quantum Zbuds and Nebula, and every pair without a protocol of its own |

None of this was seen on a real pair yet.

## Found on the way

On five cases with a metal line (EarFun Air Pro 4+, FreeBuds Pro 4, OnePlus Buds Pro 4, Enco X, SoundPEATS Air5 Pro+) the line's inside covered the wells of the buds. Their case pictures are drawn again.

## Checked

`SolidTests`: every model has a shape with the colours and pieces of its pictures, every kind of step gives the distances of the Python original, the front view matches the picture, nothing is cut off on the way round, damaged files are refused. `TurntableTests`: drag, throw, catch, keys, button, Reduce motion, connecting, no model, figures stay in place. All 305 models were built, drawn and compared with their pictures.

Not checked: a real Windows PC, how it feels on a slow one, and the battery of a laptop. Where a bud is, on a real pair of any maker.

## Where the facts of the seven come from

CMF Buds: GSMArena (sizes, the dial). Buds T200 Lite: FoneArena. Nebula: zerolifestyle.co. Quantum Zbuds: w11stop.com. Microsoft headset: Windows Central. QC Headphones: bose.com. ParadoX-E: no published sizes were found, so its shape is described from the photo that was here, in words. No picture was traced.
