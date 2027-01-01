# The seven main models, measured one by one

Status: waits for the owner's approval. The other models are as they were; they follow once these seven are approved.

The ParadoX-E, Quantum ZBuds, CMF Buds, Nebula, Buds T200 Lite, Bose QuietComfort Headphones and Modern Wireless Headset were put together from a few words each, like the other models, and didn't look like the real ones. They are now measured from pictures of the real thing (`tools/pictures/seven.py`), which were only looked at: no picture is in the repository.

## What makes a model look real, and what we took

| Technique | Here |
| --- | --- |
| Real-time ray tracing | No. It needs a graphics chip, and Samaat draws on the processor. |
| Light worked out ahead with cast rays | Already there: for every corner, from which of 32 sides light gets in. It gives soft shadows and keeps mirror images out of hollows. |
| Light from the room (an environment map, blurred by roughness) | Already there. New: a second studio, lit as product photographs are: one large cloth, two slim lamps that draw the edges, and a dark room. |
| The film's curve | New: a toe, so that black plastic stays black instead of turning grey. |
| Materials by roughness, metal and lacquer | Already there. New: `spun` metal, whose grooves throw the light into rays (the CMF dial). |
| Texture | The same fine grain and leather, set per model. |
| Shape | Most of the gain. Proportions, how parts meet, the tips that point into the ear, and a finer cut (`cells 100`, not 72). |

A recipe asks for the new studio and cut itself (`studio 2`, `cells 100`), so no other model changes. The still pictures of the seven are drawn by the app's own painter (`stills.py`): what one sees first is exactly what then turns.

## The maker's name

The owner asked for it where the real product has it. It is set in plain strokes of our own (`word` in `seven.py`, the step `ink` in a recipe). Logos, emblems and a maker's own letter shapes are still not drawn: the ring on the Quantum and Nebula stems is where an emblem sits, and the Windows sign is left out. This is the one exception to "no names" in the [licence decision](2026-11-05-licence-gpl.md).
