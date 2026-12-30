# Decision: a much bigger earbud library, from open source projects

**Date:** 2026-12-30 · **Status:** implemented on branch `claude/more-earbuds`, read-only, **not run on hardware** · **Merge after:** PR 17 (`claude/samaat-improvements`), which it is built on

Samaat knew 30 models from 9 brands. It now knows **233 models from 26 brands**: 203 new ones, plus a third way to recognise unknown earbuds (Airoha chips).

## What gets a model on the list

1. **Someone ran it on the real thing.** The project it comes from tested that model, or its owner sent a device report. A model that only appears in a table is left out.
2. **It asks and listens, nothing else.** The owner's rule for every port: read-only until we have our own captures. The new drivers send only questions; tests check every frame they write. Commands that change a setting aren't in the code.
3. **It shows what the earbuds answer.** A model gets the battery and noise features only when a well-formed answer arrives. Otherwise it falls back to Fast Pair or Jieli when its signals match, and to the Windows battery after that.
4. **No vendor code.** Tables that a project read out of a brand's own app aren't used, as CONTRIBUTING says. No logos or product pictures were added.
5. Every new entry is `"verified": false`.

## New models

| Brand | What each new model shows, all read-only |
|---|---|
| 1MORE (2) | **One battery level, noise mode:** SonoFlow, SonoFlow S |
| boAt (1) | **One battery level, noise mode:** Nirvana Lucid |
| Bose (12) | **One battery level, noise mode:** Noise Cancelling Headphones 700, QuietComfort 35, QuietComfort 35 II, QuietComfort 45, QuietComfort Headphones (2nd Gen), QuietComfort Ultra Headphones, QuietComfort Ultra Headphones (2nd Gen)<br>**Left and right battery, noise mode:** QuietComfort Earbuds, QuietComfort Earbuds II<br>**Left and right battery:** Sport Earbuds, Ultra Open Earbuds<br>**Left, right and case battery, noise mode:** QuietComfort Ultra Earbuds (2nd Gen) |
| Cambridge Audio (1) | **Left, right and case battery, noise mode:** Melomania A100 |
| Denon (1) | **Left, right and case battery:** PerL Pro |
| EarFun (6) | **Left, right and case battery, noise mode:** Air Pro 4, Air Pro 4+, Air Pro 4i, Free Pro 3<br>**Left and right battery, noise mode:** Air S<br>**One battery level, noise mode:** Tune Pro |
| EDIFIER (1) | **Left, right and case battery, noise mode:** X5 Pro |
| HONOR (6) | **Left, right and case battery, noise mode:** Earbuds 2, Earbuds 2 Lite, Earbuds 2 SE, Earbuds 3 Pro, Earbuds S2, Earbuds X10 Pro |
| HUAWEI (15) | **Left, right and case battery, noise mode:** FreeBuds 4i, FreeBuds 5i, FreeBuds 6i, FreeBuds 7, FreeBuds 7i, FreeBuds Pro 4, FreeBuds Pro 5, FreeBuds SE 4 ANC<br>**Left, right and case battery:** FreeBuds 3, FreeBuds SE, FreeBuds SE 2, FreeClip, FreeClip 2<br>**One battery level, noise mode:** FreeLace Pro, FreeLace Pro 2 |
| JBL (2) | **Left, right and case battery:** Live Buds 3, Wave Beam 2 |
| MOONDROP (4) | **One battery level, noise mode:** EDGE<br>**Left and right battery:** PILL<br>**Left, right and case battery, noise mode:** Pudding<br>**Left and right battery, noise mode:** Space Travel 2 |
| Nothing (18) | **Left, right and case battery, noise mode, EQ preset:** CMF Buds 2, CMF Buds 2 Plus, CMF Buds 2a, CMF Buds Neo, CMF Buds Pro, CMF Buds Pro 2, Ear, Ear (1), Ear (2), Ear (3), Ear (3a), Ear (a)<br>**One battery level, noise mode, EQ preset:** CMF Headphone Pro, CMF Neckband Pro, Headphone (1), Headphone (a)<br>**Left, right and case battery, EQ preset:** Ear (open), Ear (stick) |
| OnePlus (18) | **Left, right and case battery, noise mode:** Buds 3, Buds 4, Buds Pro 2, Buds Pro 3, Buds Pro 4, Nord Buds 3 Pro, Nord Buds 4, Nord Buds 4 Pro<br>**Left, right and case battery:** Buds Ace, Buds Clip, Buds Pro 2R, Buds Z2, Nord Buds 2, Nord Buds 2r, Nord Buds 3, Nord Buds 3r<br>**One battery level:** Bullets Wireless Z3, BulletsWireless Z2 ANC |
| OPPO (13) | **Left, right and case battery:** Enco Air2 Pro, Enco Air3i, Enco Buds, Enco Buds2, Enco Buds2 Pro, Enco Buds3 Pro, Enco Free2, Enco X<br>**Left, right and case battery, noise mode:** Enco Air3 Pro, Enco Air5, Enco Air5 Pro, Enco Free3, Enco X4 |
| oraimo (1) | **Left, right and case battery, noise mode:** FreePods 4 |
| realme (25) | **Left, right and case battery, noise mode:** Buds Air 5, Buds Air 5 Pro, Buds Air Pro, Buds Air6, Buds Air6 Pro, Buds Air7, Buds Air7 Pro, Buds Air8, Buds Air8 Pro, Buds T200, Buds T200x, Buds T300, Buds T310, Buds T500 Pro<br>**Left, right and case battery:** Buds Air 3, Buds Air 3 Neo, Buds Air 3S, Buds Clip, Buds Q2s, Buds T01, Buds T100, Buds T110, Buds T500<br>**One battery level, noise mode:** Buds Wireless 3, Buds Wireless 5 ANC |
| Samsung (2) | **Left, right and case battery, noise mode, EQ preset:** Galaxy Buds4, Galaxy Buds4 Pro |
| Sennheiser (8) | **Left, right and case battery:** ACCENTUM True Wireless, MOMENTUM True Wireless 3, MOMENTUM True Wireless 4<br>**One battery level, noise mode:** HDB 630, MOMENTUM 4, MOMENTUM 5<br>**One battery level:** ACCENTUM, ACCENTUM Plus |
| Sony (21) | **Left, right and case battery, noise mode:** LinkBuds Fit, LinkBuds S, WF-1000XM4, WF-1000XM5, WF-1000XM6, WF-C700N, WF-C710N, WF-SP800N<br>**One battery level, noise mode:** ULT WEAR, WH-1000XM2, WH-1000XM5, WH-1000XM6, WH-CH720N, WH-XB900N, WH-XB910N, WI-SP600N<br>**Left, right and case battery:** LinkBuds, WF-C510<br>**One battery level:** WH-CH520, WI-C100<br>**Left and right battery:** WF-C500 |
| Soundcore (35) | **Left and right battery, EQ preset:** A20i, Liberty 2 Pro, Liberty 2 Pro+, Life Dot 2S, Life Note 3, Life Note 3S, Life P2 Mini, Life P3, P20i, P25i, R50i, Vortex<br>**Left, right and case battery, noise mode, EQ preset:** Liberty 3 Pro, Liberty 4, Liberty 4 NC, Liberty 4 Pro, Liberty 5, P31i, P40i, R60i NC, Space A40, Sport X20<br>**One battery level, noise mode, EQ preset:** Q20i, Space 2, Space One, Space One Pro<br>**Left and right battery:** C50i, Sleep A30, V20i<br>**One battery level, EQ preset:** Life 2 Neo, Q11i<br>**Left and right battery, noise mode, EQ preset:** P30i, R50i NC<br>**Left, right and case battery, EQ preset:** AeroClip<br>**Left, right and case battery:** C30i |
| SOUNDPEATS (9) | **Left, right and case battery, noise mode:** Air4 Pro, Air5, Air5 Pro+, Aura Nebula, C30, H3, T3 Pro<br>**Left, right and case battery:** Clip1, POP Clip2 |
| Technics (1) | **Left, right and case battery, noise mode:** EAH-AZ100 |
| TRUEFREE (1) | **Left, right and case battery:** Clip C10 |

Unknown earbuds that list Airoha's control service (`00000000-0000-0000-0099-aabbccddeeff`) now get their battery too (`generic/race.json`).

## Sources

| Brands | Driver | Project and licence |
|---|---|---|
| Soundcore | `soundcore-spp` | [OpenSCQ30](https://github.com/Oppzippy/OpenSCQ30) (GPL-3.0), [QuickBuds](https://github.com/spizganed/QuickBuds) (GPL-3.0-or-later) |
| OnePlus, OPPO, realme | `oppo-spp`, new | QuickBuds, only the models its users confirmed |
| HUAWEI, HONOR | `huawei-spp`, new | [OpenFreebuds](https://github.com/melianmiko/OpenFreebuds) and [FreeBuddy](https://github.com/TheLastGimbus/FreeBuddy) (GPL-3.0) |
| Nothing, CMF | `nothing-spp` | [BudsLink](https://github.com/maniacx/BudsLink) (GPL-3.0), device reports in [PairFree](https://github.com/Omega-Destroyer/PairFree) (GPL-3.0) |
| Sony (protocol v2) | `sony-mdr` | [SonyBridge](https://github.com/AmitRajput-Dev/SonyBridge) (MIT), PairFree device reports |
| Samsung Galaxy Buds4 | `samsung-spp` | [GalaxyBudsClient](https://github.com/timschneeb/GalaxyBudsClient) (GPL-3.0) |
| Bose | `bose-bmap` | [bosectl](https://github.com/aaronsb/bosectl), [bose-rfcomm](https://github.com/kaledcorona/bose-rfcomm) and [bose-connect](https://github.com/kaledcorona/bose-connect) (MIT) |
| Sennheiser | `gaia`, new | [momentum-control](https://github.com/Ariazonaa/momentum-control) (MIT), [hdb630-control-macos](https://github.com/hatemosphere/hdb630-control-macos), BudsLink |
| EarFun | `gaia`, `earfun`, new | [Earlink](https://github.com/wasiulhaque/earlink-earfun-earbuds-controller) and [earfun-tune-pro](https://github.com/khajiitvaper2017/earfun-tune-pro) (GPL-3.0-or-later), [EarFun Panel](https://github.com/xue-yuki/earfun-linux) (MIT) |
| SOUNDPEATS, TRUEFREE | `gaia` | [peats](https://github.com/hamidriaz1998/peats) (MIT), PairFree device reports |
| MOONDROP | `gaia` | [moondrop-control](https://github.com/FEAKEuser/moondrop-control) (GPL-3.0-or-later), PairFree device reports |
| Cambridge Audio, EDIFIER | `gaia`, `edifier`, new | BudsLink |
| Denon | `gaia` | a PairFree device report |
| 1MORE | `1more`, new | [1MAS](https://github.com/jfexyz/1MAS) (MIT); [Buds Tray](https://github.com/zhangjichuan1009-create/BudsTray) (GPL-3.0) for the SonoFlow S, as evidence only |
| boAt, Technics, JBL | `airoha-race`, new | [BoatBar](https://github.com/vaaibhavsharma/BoatBar) and [technics-az100](https://github.com/benk7557/technics-az100-windows-app) (MIT), PairFree device reports |
| oraimo | `ab-mate`, new | [FreePods for Omarchy](https://github.com/karem505/omarchy-oraimo-freepods) (MIT) |

Commits and copyright lines are in [THIRD_PARTY_NOTICES.md](../../THIRD_PARTY_NOTICES.md). Everything was rewritten in C#; no package was added.

## How it is built

- **Shared kit in Core** (`Drivers/FrameLink.cs`, `ReportedFeatures.cs`): framing, one question at a time, holding early messages, and the two read-only features. Every new driver uses it.
- **A second try** (`DriverWithFallback`): when an unverified model's own driver gets nothing and the earbuds also list Fast Pair or a Jieli chip, that driver is tried next. Naming a model can no longer take away a battery it already had.
- **`Samaat.Protocols.Serial`** holds the small protocols: a model is one plan (which service, which questions, how to read the answers), so the next brand is a table row and a reader.
- **Samsung's name patterns** no longer match other brands' "Buds Pro" and "Buds2" (OnePlus, OPPO, CMF, HUAWEI). A test now checks that no two models match one name.
- **Bose:** battery comes from the headphones instead of Windows, the channel is found per model, and a mode the user made is shown by its level (it was hidden before).

## Left out, and why

| Brand | Why |
|---|---|
| Xiaomi, Redmi | They ask for the brand's own authentication first. CONTRIBUTING rules out bypassing it |
| AirPods, Beats | Noise control needs Apple's own Bluetooth channel, which Windows doesn't let an ordinary app open. The battery is in LE broadcasts, which need the same search as the next row |
| JBL's Bluetooth LE models (Tune, Wave 2, Live 4, Tour), QCY, TOZO, Baseus, Fairbuds | The control link is on a separate Bluetooth LE address that has to be searched for. Samaat only opens the paired address. **This is the next step with the most to gain** ([jbl-on-mac](https://github.com/aimpr0xy/jbl-on-mac), [qcy-control-macos](https://github.com/Muyubu1/qcy-control-macos), [tozo-control](https://github.com/GabriWar/tozo-control) are ready to port) |
| vivo, iQOO | The projects that work took the commands from the brand's app |
| Jabra | No open project with a tested protocol for the Elite earbuds |
| Google Pixel Buds | Already work through Fast Pair (battery) |
| Bose QuietComfort Ultra Earbuds (1st gen) | Nobody has reported testing them |
| Other models of the brands above | Not confirmed on real ones: FreeBuds Pro 1 to 3 and Studio, WaveTune's untested EarFun and 1MORE models, MOONDROP Space Travel and MIRAGE |
| HeyBuds, MagicPods, b4s, bluetooth projects without a licence | Nothing may be copied from them |
| ear-web, Gadgetbridge, Nothing Ear PC | AGPL: behaviour only, so not used here |

## What was tested

- Each brand's real packets, as recorded by the project it came from or its owners' reports, replayed through the whole driver. Where none is public the test says SYNTHETIC: MOMENTUM True Wireless 4, Air Pro 4i, Pudding, Melomania A100, and parts of Soundcore, Sony and Bose.
- Every driver: silent earbuds, a missing service, split and damaged frames, a refused question, a closed link, and that only questions are ever written.
- The catalog: every entry has a driver that knows it and the other way round, names reach the right model, ids are unique.
- **Not tested: any new model on real earbuds, and any of it on Windows or Android Bluetooth.**

## Per-port checklist (plan §4)

- [x] New projects reference Core and Transport only (`ArchitectureTests`)
- [x] Only the protocol layer ported
- [x] Provenance headers and `THIRD_PARTY_NOTICES.md` rows
- [x] Registered once in `BuiltInDrivers`
- [x] Catalog entries with `"verified": false`
- [x] Replay tests from upstream's packets
- [ ] **Replay tests from our own captures.** Open for every model
- [x] No new capability; features map onto Core's interfaces
- [ ] **Bump the phone app's submodule pin** after this merges

## What to try first

1. The Bose QC Headphones and CMF Buds: both should work as before, and the Bose should show its own battery percentage.
2. Any new model: the battery matches the brand's app, and the noise mode follows the button on the earbuds. Then Info > Copy report.
3. Android can't open a channel by number, so Bose models need the serial port record there, and FreeBuds models on channel 16 may show only the phone's own battery.

## What came next

The Bluetooth LE search and switching the noise mode, on the owner's decision of the same day: [noise switching and the search](2026-12-30-noise-switching.md). JBL's older LE models, QCY and Baseus from the table above are in there.
