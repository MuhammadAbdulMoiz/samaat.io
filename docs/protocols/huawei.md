# HUAWEI and HONOR

Used by `huawei-spp` (`src/Samaat.Protocols.Huawei`). Sources: [OpenFreebuds](https://github.com/melianmiko/OpenFreebuds) @ `d362277b` and [FreeBuddy](https://github.com/TheLastGimbus/FreeBuddy) @ `9f6d2069` (GPL-3.0). Read-only, not run on our hardware ([decision](../decisions/2026-12-30-more-earbuds.md)).

The serial port service is tried first, then the channel upstream uses for the model (1 or 16). Android can't open a channel by number.

## Frame

`5A | length (BE) | 00 | command (2) | (type, length, value)... | CRC-16/XMODEM (BE)`. A question names the parameters it wants and leaves them empty.

## Messages

| Command | Meaning | Parameters |
|---|---|---|
| `0108`, pushed as `0127` | battery | 1: one level; 2: left, right, case; 3: charging, one byte each. 0 means the part isn't reporting |
| `2B2A` | noise mode | 1: strength, then `00` off, `01` noise cancelling, `02` transparency |
| `2B03` | the mode was changed on the earbuds | Samaat asks `2B2A` again |
