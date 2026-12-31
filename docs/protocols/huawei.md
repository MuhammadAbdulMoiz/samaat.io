# HUAWEI and HONOR

Used by `huawei-spp` (`src/Samaat.Protocols.Huawei`). Sources: [OpenFreebuds](https://github.com/melianmiko/OpenFreebuds) @ `d362277b` and [FreeBuddy](https://github.com/TheLastGimbus/FreeBuddy) @ `9f6d2069` (GPL-3.0). Not run on our hardware ([reading](../decisions/2026-12-30-more-earbuds.md), [switching](../decisions/2026-12-30-noise-switching.md)).

The serial port service is tried first, then the channel upstream uses for the model (1 or 16). Android can't open a channel by number.

## Frame

`5A | length (BE) | 00 | command (2) | (type, length, value)... | CRC-16/XMODEM (BE)`. A question names the parameters it wants and leaves them empty.

## Messages

| Command | Meaning | Parameters |
|---|---|---|
| `0108`, pushed as `0127` | battery | 1: one level; 2: left, right, case; 3: charging, one byte each. 0 means the part isn't reporting; for one bud while the other has a level, Samaat reads it as not connected (inferred, not seen on a real pair) |
| `2B2A` | noise mode | 1: strength, then `00` off, `01` noise cancelling, `02` transparency |
| `2B04` | changes the noise mode | 1: the mode, then the strength (`FF` leaves it); the HONOR Earbuds 3 Pro always want the last strength, the X10 Pro for noise cancelling. The answer's parameter 2 is `03` when it was refused |
| `2B03` | the mode was changed on the earbuds | Samaat asks `2B2A` again |
