# Models you can turn, 2026-12-31

**Status:** branch `claude/turning-models`, into `dev`, for the version after 1.2.0. · **Date:** 2026-12-31

## Why this work happened

Seven models still showed a photo. The owner asked for models of those too, "because the images can have low quality", and for a rotation of the 3D model on Overview.

## The last seven photos are gone

ParadoX-E, Buds T200 Lite, Quantum Zbuds, Nebula, CMF Buds, Bose QC Headphones and the Microsoft Modern Wireless Headset are now drawn by `tools/pictures` like the other 298, in the 24 colours they are sold in. That also settles the open question of whether those photos may be published: they no longer are.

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

## Found on the way

On five cases with a metal line (EarFun Air Pro 4+, FreeBuds Pro 4, OnePlus Buds Pro 4, Enco X, SoundPEATS Air5 Pro+) the line's inside covered the wells of the buds. Their case pictures are drawn again.

## Checked

`SolidTests`: every model has a shape with the colours and pieces of its pictures, every kind of step gives the distances of the Python original, the front view matches the picture, nothing is cut off on the way round, damaged files are refused. `TurntableTests`: drag, throw, catch, keys, button, Reduce motion, connecting, no model, figures stay in place. All 305 models were built, drawn and compared with their pictures.

Not checked: a real Windows PC, how it feels on a slow one, and the battery of a laptop. The drawings of the seven were not held beside the real earbuds.

## Where the facts of the seven come from

CMF Buds: GSMArena (sizes, the dial). Buds T200 Lite: FoneArena. Nebula: zerolifestyle.co. Quantum Zbuds: w11stop.com. Microsoft headset: Windows Central. QC Headphones: bose.com. ParadoX-E: no published sizes were found, so its shape is described from the photo that was here, in words. No picture was traced.
