# OnePlus, OPPO and realme

Used by `oppo-spp` (`src/Samaat.Protocols.Oppo`). Source: [QuickBuds](https://github.com/spizganed/QuickBuds) @ `4c593a31` (GPL-3.0-or-later), the parts it marks as captured or tested. Not run on our hardware ([reading](../decisions/2026-12-30-more-earbuds.md), [switching](../decisions/2026-12-30-noise-switching.md)).

## Frame

`AA | length | slice | 00 | command (LE) | sequence | payload length (LE) | payload`, no checksum. The length is LEB128 and counts everything after it. A long message comes in slices (1 first, 2 middle, 3 last). A reply's command is the question's with bit 15 set.

## Messages

| Command | Meaning | Payload |
|---|---|---|
| `0100` | handshake, sent first | |
| `0106` | battery | `00, count, (part, level)...`: part 1 left, 2 right, 3 case; bit 7 of the level is charging; level 0 or above 100 means unknown |
| `010C` | noise mode, asked with `01 01` | `00 01 01`, then a bit mask |
| `0200`, `0205` | which events the earbuds offer, then the ones Samaat wants (battery, wearing, noise mode) | |
| `0204` | an event: `01` battery, `03` noise mode | as the replies |
| `0404` | changes the noise mode | `01 01` and one bit in as few bytes as hold it; answered with `00`, or `0E` when no earbud is worn |
| `0500` | the earbuds ask for the time | answered with the Unix time; some models drop the link otherwise |

Noise bits, captured: OnePlus and OPPO `01`, `08` off; `02`, `10` to `80` noise cancelling; `04`, `100`, `200` transparency; `800` adaptive. realme `01` off; `02` transparency; `04` to `20` noise cancelling. **The same bit means different things in the two families**, so a model with neither pattern confirmed shows the battery only.

Bits sent: OnePlus and OPPO `01` off, `02` noise cancelling, `04` transparency, `00 08` adaptive; realme `01`, `08`, `02`. The earbuds can report the old mode for about 0.2 seconds after a change, and a different bit of the same mode.
