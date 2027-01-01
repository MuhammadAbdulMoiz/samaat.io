# The seven main models, measured one by one

Status: approved by the owner on 1 January 2027, who asked for the other models next, the most used first. 196 of 305 are done ([below](#the-other-models)).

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

Polished black is all mirror, so its hollows stay dark under slim lamps. The Quantum has a third studio (`studio 3`), where those two are wide soft cloths, as on its own pictures.

A recipe asks for the new studio and cut itself (`studio 2`, `cells 100`), so a model that isn't in `seven.py` doesn't change. The still pictures of the models in it are drawn by the app's own painter (`stills.py`): what one sees first is exactly what then turns.

## The maker's name

The owner asked for it where the real product has it. It is set in plain strokes of our own (`word` in `seven.py`, the step `ink` in a recipe). Logos, emblems and a maker's own letter shapes are still not drawn: the ring on the Quantum and Nebula stems is where an emblem sits, and the Windows sign is left out. This is the one exception to "no names" in the [licence decision](2026-11-05-licence-gpl.md).

## The other models

A new model takes a family of `seven.py` (the shape of a bud, a case or a headset) and its own measures, in the table at the end of `models.py`. Each was compared by eye with a picture of the real thing, and only looked at. Where no clear picture turned up, it shares the body of its closest sibling: AirPods 5 and 3, Galaxy Buds4, CMF Buds 2a and 2 Plus, Nord Buds 2r, Buds Pro 2r, HDB 630, QC35 and QC45, realme T100, WF-C500 and C710N, Accentum, Px8 S2, FreeClip 2, AeroClip, Momentum True Wireless 4, Air Pro 4+, EAH-AZ100, Pi6, WH-XB900N, Air 3 Neo and Elite 4 Active.

| Maker | Done | Left |
| --- | --- | --- |
| soundcore | 22 | 22 |
| sony | 21 | 4 |
| realme | 19 | 7 |
| jbl | 14 | 0 |
| oneplus | 14 | 4 |
| nothing | 14 | 5 |
| samsung | 13 | 0 |
| bose | 10 | 3 |
| huawei | 9 | 6 |
| xiaomi | 7 | 0 |
| oppo | 6 | 7 |
| sennheiser | 6 | 2 |
| apple | 5 | 0 |
| beats | 5 | 2 |
| bowers-wilkins | 4 | 0 |
| google | 4 | 0 |
| qcy | 3 | 5 |
| jabra | 3 | 1 |
| technics | 2 | 0 |
| edifier | 2 | 1 |
| earfun | 2 | 4 |
| zero-lifestyle | 2 | 0 |
| marshall | 2 | 1 |
| soundpeats | 1 | 9 |
| audionic | 1 | 0 |
| noise | 1 | 0 |
| microsoft | 1 | 0 |
| oraimo | 1 | 0 |
| 1more | 1 | 1 |
| haylou | 1 | 0 |
| motorola | 0 | 1 |
| shokz | 0 | 3 |
| cambridge-audio | 0 | 1 |
| honor | 0 | 6 |
| boat | 0 | 2 |
| baseus | 0 | 4 |
| moondrop | 0 | 4 |
| denon | 0 | 1 |
| audio-technica | 0 | 1 |
| bang-olufsen | 0 | 1 |
| tozo | 0 | 1 |

The models that are left keep the shape and the light they had. The new light alone was tried on ten of them: it hardly showed, so it isn't worth their new pictures.
