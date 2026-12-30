# The small serial protocols

`src/Samaat.Protocols.Serial` holds protocols that need a few questions each. None was run on our hardware ([reading and sources](../decisions/2026-12-30-more-earbuds.md), [switching the noise mode](../decisions/2026-12-30-noise-switching.md)). Only the noise mode is ever changed, and it is read back afterwards. The driver asks one question at a time, gives up on a service when the first battery question gets no answer, and then follows what the earbuds announce.

## GAIA (Qualcomm chips): `gaia`

`FF | version (1 to 4) | length (2, BE) | vendor (2, BE) | command (2, BE) | payload`. Denon's PerL Pro is asked with a longer version 4 header, `FF 04 02 | length (2, BE)`, the one it was seen answering.

| Brand | Battery | Noise mode |
|---|---|---|
| Sennheiser, vendor `0495` | `0603` gives `0703`: a percent per part. Charging `0602` | `1A05` noise cancelling on or off, `1805` transparency on or off; both pushed. Service `a2129ff3-081b-4c45-8afe-469d9c4842ec` |
| EarFun, vendor `000A` | `0306` left, `0307` right, `0317` case | `0315` |
| SOUNDPEATS, vendor `000A` | `0306`, `0307`, `0323` case; bit 7 is charging, `FF` not there | `0310` |
| MOONDROP, Denon, Cambridge Audio, vendor `001D` | `1A01` with the parts wanted gives `1B01`: pairs of part and percent (0 headset, 1 left, 2 right, 3 case) | MOONDROP `1003`, Pudding `4003`; Cambridge Audio `000D` under vendor `0B9E` |

| Changes the mode | With | Answer |
|---|---|---|
| Sennheiser | `1A04` noise cancelling on or off, `1804` transparency, which needs noise cancelling on | command + `0100`; + `0180` is a refusal |
| EarFun, SOUNDPEATS | `0314`, `0311` with the mode | `8xxx`, status 0 |
| MOONDROP | `1004` with bit 1, 2 or 4 for the mode, in frame version 3 on the Space Travel 2 and 4 on the EDGE | none; the earbuds are deaf for about two seconds |
| MOONDROP Pudding | `4004` with the mode | `4104`; `4084` is a refusal |
| Cambridge Audio | `000E` with the mode, vendor `0B9E` | none seen |

Replies to the `000A` commands carry `8xxx` and start with a status byte. Modes are 0 off, 1 noise cancelling, 2 transparency, except Pudding: 1 adaptive, 3 wind, 4 noise cancelling.

## Airoha RACE: `airoha-race`

`05 | 5A question, 5B answer, 5D notice | length (LE) | command (LE) | payload`, on service `00000000-0000-0000-0099-aabbccddeeff`.

- `0CD4`: which side leads, 0 left, 1 right. Some models refuse it.
- `0CD6` with role 0 (leader) or 1 (partner): the level comes in a `5D` notice.
- `0D00` and `0D01`: find the partner and pass a question on to it, for models that refuse role 1.
- Case: `0040` on Technics, `000B` on JBL. Noise mode: `0901` module 5 on boAt, `000A` on Technics.

- Changing the mode: `0E06` on boAt (`00 0A filter mode`, or `00 0B` for off), sent to the leader and passed on to the partner; `000B` on Technics, with both strengths as they were.

When the earbuds don't say which side leads, Samaat shows the lower of the two levels as one number rather than guess.

## The others

| Driver | Frame | Questions |
|---|---|---|
| `earfun` (Tune Pro, Air Pro 4i) | `EF, command (2), length, payload, sum, FE` | `1014` battery, `1018` case, `2080` mode; `2085` sets a preset |
| `edifier` (X5 Pro) | `AA EC` out, `BB EC` in, command, length (2), payload xor `A5`, sum | `F2` state, `CC` mode; read-only, the command to change it came from the maker's app |
| `1more` (SonoFlow, SonoFlow S) | `11 01` out, `01 01` in, command (2), length (2), number (2), xor of the header, payload | `004E` info with the level, `005F` mode (3 is transparency); `005E` sets it, answered with 1 |
| `ab-mate` (oraimo FreePods 4, Bluetrum chips) | number, command, type, fragment, length, payload | `27` with item `01` battery, `0C` mode; changes arrive as `28`; `2C` sets the mode, answered with 0 |
| `baseus` (Bowie MC1, Bass BC1, Bass BP1 Pro) | `BA` out, `AA` in, command, payload | `02` both sides, `01` everything with the case in `27` |
| `baseus` (Bass BP1 Ultra) | `78 9C`, length (2), `02`, kind, length, command, payload, CRC-16/MODBUS (high byte first) | `02` both sides, `FF` everything, `33` mode; `34` sets mode and strength |

## Over Bluetooth LE

`LowEnergyDriver` runs the same plans over two LE characteristics. It tries the paired address, then listens for the earbuds' own one ([how it tells whose they are](../decisions/2026-12-30-noise-switching.md#finding-earbuds-over-bluetooth-le)).

| Driver | Service, write, notify | Frame | Questions |
|---|---|---|---|
| `jbl` | `65786365-6c70-6f69-6e74-2e636f6d0000`, `…0002`, `…0001` | `AA, command, length, payload`; the length has two bytes in `06` | `11` who are you (the answer `12` holds the paired address), `06` items `1A` left, `1B` right, `1C` case, or `25` on the Tune 230NC and Tune Buds, `91` mode |
| `jbl-protocol4` (Tune 780NC) | the same | `00 DD`, command (2), count, index, length (2), then `tag (2), length (2), value`, little-endian; answers have a status (2) first | tags `000A` address, `000D` battery, `0018` noise cancelling, `0019` ambient, `001A` talk-through; command 2 sets one, `FF` on and `7F` off |
| `qcy` | `A001`, `1001`, `1002` | `FF, length`, then blocks of `command, length, payload` | characteristic `0008`, or `FE 01 2F`: battery; `FE 01 17`: mode (1 noise cancelling, 2 off, 3 transparency) and two numbers that differ per model; `17` sets it. The switch takes 2 to 7 seconds |

QCY's advert, company `521C`: bytes 0 and 1 are the product. Two addresses can follow at 11 and 18, each in the order 2, 1, 3, 6, 5, 4.
