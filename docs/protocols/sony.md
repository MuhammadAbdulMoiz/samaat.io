# Sony headphones: what Samaat sends and reads

Status: **written from other projects, not from our own captures.** Samaat's `sony-mdr` driver
(`src/Samaat.Protocols.Sony`) reads battery and the current noise mode, and changes the noise mode on the
models SonyBridge names ([decision](../decisions/2026-12-30-noise-switching.md)). Every model
entry is `verified: false` until someone records a session from real headphones
([decision](../decisions/2026-11-06-sony-port.md)).

## Sources, and how each one is used

| Part | Source | How |
|---|---|---|
| Framing (markers, escaping, checksum, sequence numbers, ACK) | [SonyHeadphonesClient](https://github.com/Plutoberth/SonyHeadphonesClient) @ `5620e8ed`, MIT | Ported, with provenance headers and a `THIRD_PARTY_NOTICES.md` row |
| The noise/ambient **set** commands, and protocol v2 | [SonyBridge](https://github.com/AmitRajput-Dev/SonyBridge) @ `d4d1cdb9`, MIT | Ported, the same way |
| The init exchange, the battery and noise-mode **reads**, and answering the headphones' own messages with an ACK | [Gadgetbridge](https://codeberg.org/Freeyourgadget/Gadgetbridge) @ `be3fcbf7`, AGPL-3.0 | **Behaviour only** (CONTRIBUTING): read to learn the message formats, written down here in our own words, and implemented from this note. No Gadgetbridge code was copied or translated |

SonyHeadphonesClient can only set the noise mode and virtual sound; it never reads anything back, so the reads
couldn't come from there.

## Transport

Classic RFCOMM, service UUID `96CC203E-5068-46AD-B32D-E316F5E069BA`.

## Frames

A frame on the wire is `3E`, then the escaped content, then `3C`. The content is:

| Bytes | Meaning |
|---|---|
| 1 | Kind: `01` acknowledgement, `0C` command (the only kinds v1 uses here) |
| 1 | Sequence number (0 or 1 in practice) |
| 4 | Payload length, big-endian, counted before escaping |
| n | Payload. For a command, its first byte says what it is |
| 1 | Checksum: the low 8 bits of the sum of every content byte before it |

Escaping: inside the content, `3C`, `3D` and `3E` are each sent as two bytes, `3D` followed by `2C`, `2D` or `2E`
respectively. Unescape before checking the length and the checksum.

## Taking turns

- The host sends one command at a time and waits for the headphones' acknowledgement before the next one.
  The acknowledgement carries the sequence number the host puts on its **next** command.
- When the headphones send a command of their own (a reply or an unprompted update), the host answers with an
  acknowledgement: no payload, and a sequence number of 1 minus the one it received.

Samaat counts these acknowledgements as part of reading, not as writes: without them the headphones stop talking.

## Starting a session

The host sends the command `00 00`. The headphones reply with a command whose first byte is `01`:

- 4 payload bytes (for example `01 00 40 10` on a WH-1000XM3): **protocol v1**, which this note covers.
- 8 bytes: protocol v2 (the WF-1000XM4 and later models), [below](#protocol-v2).

## Battery

Ask with `10 t`, where `t` picks the battery:

| `t` | Battery | Reply layout after `11 t` |
|---|---|---|
| `00` | the one battery of a headset | level, charging |
| `01` | left and right bud | left level, left charging, right level, right charging |
| `02` | the charging case | level, charging |

The reply starts with `11`. The headphones also send the same layout unprompted when it changes, starting with
`13`. Levels are percent. Charging is `01` while charging, anything else means not charging. For left and right,
a level of 0 means that bud isn't connected, so it has no reading.

## Noise and ambient sound (current mode)

Ask with `66 02`. The reply starts with `67`, and unprompted changes start with `69`. Both are 8 bytes:

| Byte | Meaning |
|---|---|
| 0 | `67` or `69` |
| 1 | `02` |
| 2 | `00` off, `01` on (noise cancelling or ambient sound) |
| 3 | How the headset counts noise cancelling: `00` on models without a wind mode; `02` on models with one |
| 4 | When on, and byte 3 is `00`: `00` ambient sound, `01` noise cancelling. When byte 3 is `02`: `00` ambient sound, `01` wind noise reduction, `02` noise cancelling |
| 5 | How it counts ambient sound; sent back as it came |
| 6 | Focus on voice: `00` off, `01` on |
| 7 | Ambient sound level, 0 to 20 |

Samaat shows off as Off, ambient sound as Transparency, and both noise cancelling and wind noise reduction as
Noise cancelling (wind noise reduction is a noise-cancelling setting tuned for wind). Anything else is ignored.

## Setting the mode

- **v1:** `68 02 effect type nc ambientType voice level`. `effect` is `11` for on and `00` for off; `type`, `ambientType` and `voice` are bytes 3, 5 and 6 of the last report; `nc` is `02` when the type is `02`, else `01`, and `00` for ambient sound; `level` is the last ambient level (10 if none), and 0 unless ambient sound is on.
- **v2:** `68 17 01 on ambient voice level`, with the level never 0.

The headphones acknowledge the frame, which only says that it arrived. Samaat then asks `66` again and shows the answer. Models SonyBridge doesn't name, and those that answer in type `15` or `19`, stay read-only.

## Models

| Catalog entry | Battery asked | Noise mode asked | Note |
|---|---|---|---|
| `sony.wh-1000xm3` | headset | yes | v1 per Gadgetbridge's init example |
| `sony.wh-1000xm4` | headset | yes | Assumed v1; if it answers v2 the driver reads that instead |
| `sony.wf-1000xm3` | left/right and case | yes | |
| `sony.mdr-xb950bt` | headset | no (no noise cancelling) | Not in Gadgetbridge; SonyHeadphonesClient reports it works. A lead only |

The driver offers only what got a well-formed reply, so a model that ignores a request just loses that feature.

## Protocol v2

Added 2026-12-30 from [SonyBridge](https://github.com/AmitRajput-Dev/SonyBridge) @ `d4d1cdb9` (MIT) and the device reports in [PairFree](https://github.com/Omega-Destroyer/PairFree) ([decision](../decisions/2026-12-30-more-earbuds.md)). Same frames; service `956C7B26-D49A-4BA8-B03F-B17D393CB6E2`. The driver tries the model's own service first, then the other, and the init reply decides the protocol.

| Ask | Reply (push) | Payload |
|---|---|---|
| `22 00` headset; `22 01` or `22 09` both buds; `22 0A` case | `23 t` (`25 t`) | as in v1 |
| `66 t`, where `t` is `15`, `17` or `19` by model | `67 t` (`69 t`) | `01`, on, ambient, ... : on `00` is off; ambient `01` is transparency, else noise cancelling |

**On a v1 headset `22` turns the power off.** The session refuses to send it unless the init reply said v2, and a test covers that. On v2 the noise mode is changed only on models that report it in type `17`.

## Not covered

EQ, virtual sound and sound position reads, speak-to-chat, touch controls,
and anything learned from our own captures (none yet).
