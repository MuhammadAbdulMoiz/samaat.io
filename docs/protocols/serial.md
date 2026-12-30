# The small serial protocols

`src/Samaat.Protocols.Serial` holds protocols that need a few questions each. All are read-only and not run on our hardware ([decision and sources](../decisions/2026-12-30-more-earbuds.md)). The driver asks one question at a time, gives up on a service when the first battery question gets no answer, and then follows what the earbuds announce.

## GAIA (Qualcomm chips): `gaia`

`FF | version (1 to 4) | length (2, BE) | vendor (2, BE) | command (2, BE) | payload`. Denon's PerL Pro is asked with a longer version 4 header, `FF 04 02 | length (2, BE)`, the one it was seen answering.

| Brand | Battery | Noise mode |
|---|---|---|
| Sennheiser, vendor `0495` | `0603` gives `0703`: a percent per part. Charging `0602` | `1A05` noise cancelling on or off, `1805` transparency on or off; both pushed. Service `a2129ff3-081b-4c45-8afe-469d9c4842ec` |
| EarFun, vendor `000A` | `0306` left, `0307` right, `0317` case | `0315` |
| SOUNDPEATS, vendor `000A` | `0306`, `0307`, `0323` case; bit 7 is charging, `FF` not there | `0310` |
| MOONDROP, Denon, Cambridge Audio, vendor `001D` | `1A01` with the parts wanted gives `1B01`: pairs of part and percent (0 headset, 1 left, 2 right, 3 case) | MOONDROP `1003`, Pudding `4003`; Cambridge Audio `000D` under vendor `0B9E` |

Replies to the `000A` commands carry `8xxx` and start with a status byte. Modes are 0 off, 1 noise cancelling, 2 transparency, except Pudding: 1 adaptive, 3 wind, 4 noise cancelling.

## Airoha RACE: `airoha-race`

`05 | 5A question, 5B answer, 5D notice | length (LE) | command (LE) | payload`, on service `00000000-0000-0000-0099-aabbccddeeff`.

- `0CD4`: which side leads, 0 left, 1 right. Some models refuse it.
- `0CD6` with role 0 (leader) or 1 (partner): the level comes in a `5D` notice.
- `0D00` and `0D01`: find the partner and pass a question on to it, for models that refuse role 1.
- Case: `0040` on Technics, `000B` on JBL. Noise mode: `0901` module 5 on boAt, `000A` on Technics.

When the earbuds don't say which side leads, Samaat shows the lower of the two levels as one number rather than guess.

## The others

| Driver | Frame | Questions |
|---|---|---|
| `earfun` (Tune Pro, Air Pro 4i) | `EF, command (2), length, payload, sum, FE` | `1014` battery, `1018` case, `2080` mode |
| `edifier` (X5 Pro) | `AA EC` out, `BB EC` in, command, length (2), payload xor `A5`, sum | `F2` state, `CC` mode |
| `1more` (SonoFlow, SonoFlow S) | `11 01` out, `01 01` in, command (2), length (2), number (2), xor of the header, payload | `004E` info with the level, `005F` mode (3 is transparency) |
| `ab-mate` (oraimo FreePods 4, Bluetrum chips) | number, command, type, fragment, length, payload | `27` with item `01` battery, `0C` mode; changes arrive as `28` |
