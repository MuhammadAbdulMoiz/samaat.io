# Decision: noise modes can be changed on 145 more models, and earbuds are found over Bluetooth LE

**Date:** 2026-12-30 · **Status:** implemented on branch `claude/earbuds-le-search`, **not run on hardware** · **Merge after:** PR 18 (`claude/more-earbuds`), which it is built on

Samaat now knows **250 models from 28 brands**: 17 new ones (JBL, QCY, Baseus). On 145 of them that were read-only until today the noise mode can be changed. 15 others still only show it.

## The rule that changed

Until today every port was read-only until we had our own captures. **On December 30, 2026 the owner decided** to add noise switching for the brands whose commands are known. The rule for everything else stands: EQ presets, and any other setting, stay read-only until they are checked on hardware.

What "known" means here:

1. **The source sent the command to real earbuds**, or recorded it on the air, for that model or for models that answer the same question in the same way.
2. A command that only comes out of the maker's own app isn't used, as CONTRIBUTING says, and neither is one that nobody has published trying. Those models keep showing their mode only.
3. Only the noise mode. Nothing here can touch firmware, pairing, resets or any other setting; tests check every frame the drivers write.

## What happens when you pick a mode

- One change at a time. What was set besides the mode (strength, focus on voice, wind) goes back the way the earbuds last reported it.
- Then Samaat **asks the earbuds which mode they are on**, up to three times, because some still tell the old one right after a change. The app shows what they answer, not what was asked for.
- They refuse, or stay as they were: the app says so and shows the mode they are on. They say nothing: "timed out", and the mode stays as it was last reported.
- Samsung is the one exception. Galaxy Buds have no question for the mode; their acknowledgement repeats the value they now have, and that is compared. With writing on, the driver also answers each status they send with a short "a manager is here" message, as GalaxyBudsClient always does.
- Under the control it says "Not tried on a real pair yet" for every model that nobody has tried with Samaat, which is all of them except the CMF Buds and the ParadoX-E.

## Which models switch

| Brand | Models | Command from |
|---|---|---|
| 1MORE (2) | SonoFlow, SonoFlow S | Buds Tray's recording of a SonoFlow S; 1MAS |
| Baseus (1) | Bass BP1 Ultra | baseus-desktop, recorded |
| boAt (1) | Nirvana Lucid | BoatBar |
| Bose (9) | Noise Cancelling Headphones 700, QC Headphones, QuietComfort 35, 35 II, 45, Headphones (2nd Gen), Earbuds, Ultra Headphones (2nd Gen), Ultra Earbuds (2nd Gen) | bosectl |
| Cambridge Audio (1) | Melomania A100 | BudsLink |
| EarFun (6) | Air Pro 4, Air Pro 4+, Air Pro 4i, Air S, Free Pro 3, Tune Pro | Earlink, EarFun Panel, earfun-tune-pro |
| HONOR (6), HUAWEI (10) | every model whose noise mode is shown | OpenFreebuds |
| JBL (5) | Wave Buds 2, Tune Beam 2, Tune 230NC TWS, Tune Buds, Tune 780NC | jbl-control, JBLProtocol4, jbl-on-mac |
| MOONDROP (3) | EDGE, Pudding, Space Travel 2 | moondrop-control, moondrop-gaia-protocol, moondrop-pc |
| Nothing and CMF (16) | every model whose noise mode is shown | BudsLink; our own captures of the CMF Buds |
| OnePlus (8), OPPO (5), realme (16) | every model whose noise mode is shown | QuickBuds, captured per family |
| oraimo (1) | FreePods 4 | FreePods for Omarchy |
| QCY (3) | MeloBuds Pro, MeloBuds N70, AilyBuds Pro (off and noise cancelling only) | qcyx, OpenQCY-Desktop |
| Samsung (10) | Galaxy Buds Pro, Buds2, Buds2 Pro, Buds FE, Buds3, Buds3 Pro, Buds3 FE, Buds Core, Buds4, Buds4 Pro | GalaxyBudsClient |
| Sennheiser (2) | MOMENTUM 4, HDB 630 | momentum-control, BudsLink |
| Sony (12) | WH-1000XM2, XM3, XM4, XM5, WH-CH720N, WH-XB900N, WH-XB910N, ULT WEAR, WF-1000XM4, WF-1000XM5, WF-C700N, LinkBuds S | SonyBridge |
| Soundcore (20) | every model whose noise mode is shown, except the Liberty 4 | OpenSCQ30, QuickBuds |
| SOUNDPEATS (7) | Air4 Pro, Air5, Air5 Pro+, Aura Nebula, C30, H3, T3 Pro | peats, recorded |
| Technics (1) | EAH-AZ100 | technics-az100 |

The Audionic ParadoX-E and the CMF Buds could already be changed and were checked on real ones.

## Which only show the mode, and why

| Models | Why |
|---|---|
| Sony WH-1000XM6, WF-1000XM6, LinkBuds Fit | They report the mode in a newer message. SonyBridge doesn't write to it |
| Sony WF-1000XM3, WF-SP800N, WF-C710N, WI-SP600N | No source names them as a model the command works on |
| Bose QuietComfort Ultra Headphones (1st gen), QuietComfort Earbuds II | Only their answers were recorded |
| Sennheiser MOMENTUM 5 | Its source doesn't write to firmware it hasn't tried |
| Soundcore Liberty 4, EDIFIER X5 Pro | The only published command came out of the maker's app |
| QCY MeloBuds N65, MeloBuds N30, H3 Pro | The numbers for each mode differ per QCY model and nobody has published these three |

## Finding earbuds over Bluetooth LE

JBL, QCY and others keep their controls on a Bluetooth LE address of their own that the paired one doesn't lead to. When such a model is connected, Samaat listens for up to three seconds and connects to the earbuds it finds.

**Someone else's earbuds advertise too**, and a wrong pair must never be read or changed. So a pair found this way counts as yours only when

1. its advert carries the address of the pair you paired, or
2. it answers the question "what is your address" with that address (JBL does), or
3. it tells neither, but it is the only one of its model nearby and its signal is strong (-75 dBm or better). A rule of thumb, and the weakest of the three; it is there for QCY models whose advert leaves the address out.

Two pairs that can't be told apart are both left alone. A neighbour's JBL gets the address question and nothing else. Nothing is searched for when the paired earbuds aren't connected to this computer. The address isn't stored, because it changes.

Earbuds hold one such link at a time, so **while Samaat is connected the brand's phone app may not reach them**, and the other way round.

Opening these models may take 14 seconds instead of 8 (`IEarbudDriver.OpenBudget`).

### New models

| Brand | What each one shows |
|---|---|
| JBL (5) | **Left, right and case battery, noise mode:** Wave Buds 2, Tune Beam 2, Tune 230NC TWS, Tune Buds<br>**One battery level, noise mode:** Tune 780NC |
| QCY (8) | **Left, right and case battery, noise mode:** MeloBuds Pro, MeloBuds N70, MeloBuds N65, MeloBuds N30, AilyBuds Pro<br>**One battery level, noise mode:** H3 Pro<br>**Left, right and case battery:** T13 ANC 2, T18 |
| Baseus (4), over the paired serial link | **Left, right and case battery, noise mode:** Bass BP1 Ultra<br>**Left, right and case battery:** Bowie MC1<br>**Left and right battery:** Bass BP1 Pro ANC, Bass BC1 |

### Left out, and why

| Brand | Why |
|---|---|
| TOZO, Fairbuds | Every open project took the commands out of the maker's app |
| JBL Live Beam 4, Endurance Peak 4 and other "Protocol 4" models, Baseus Inspire | Only in a table, or not recorded on a real one |

## Sources added

| Project | Licence | Used for |
|---|---|---|
| [jbl-control](https://github.com/AhmadRun/jbl-control) | MIT | JBL frames, battery and noise mode |
| [JBLProtocol4](https://github.com/NeoHBz/JBLProtocol4) | MIT | JBL Tune 780NC, only what its notes mark as recorded |
| [jbl-on-mac](https://github.com/aimpr0xy/jbl-on-mac) | GPL-3.0 | Recorded answers of four JBL models |
| [qcyx](https://github.com/allansomensi/qcyx), [OpenQCY-Desktop](https://github.com/GiorgioRafael/OpenQCY-Desktop) | MIT | QCY |
| [qcy-control-macos](https://github.com/Muyubu1/qcy-control-macos) | MIT | Evidence for QCY's slow switch |
| [baseus-desktop](https://github.com/elaxptr/baseus-desktop) | MIT | Baseus |
| [moondrop-gaia-protocol](https://github.com/Luoning77/moondrop-gaia-protocol), [moondrop-pc](https://github.com/herikk04/moondrop-pc) | MIT | MOONDROP's noise commands |

Commits and copyright lines are in [THIRD_PARTY_NOTICES.md](../../THIRD_PARTY_NOTICES.md). No package, logo or picture was added.

SonyHeadphonesClient's set command, ported in November and switched off, is gone: SonyBridge continues that project, was run on newer models, and differs from it (noise cancelling is "on", not "off with level FF").

## What was tested

- Every command against the bytes its source recorded or documents, through the whole driver, with fake earbuds that keep their old mode until the right frame arrives.
- Refusals, silence, a command that is acknowledged and ignored, a late switch, and a link that is gone.
- The search: a neighbour's pair, two pairs at once, a pair that won't say who it is, near and far, other models, no address, and nobody nearby.
- **Not tested: any of it on real earbuds, or on Windows or Android Bluetooth.** The Windows part compiles; it was written on Linux.

## What to try first

1. **CMF Buds:** noise modes work as before.
2. **Bose QC Headphones:** switch between Quiet and Aware in Samaat and listen.
3. Any other model: pick each mode, listen, and check the app shows the same. Then Info > Copy report.
4. A JBL or QCY model: battery appears within about 15 seconds of connecting, with the phone's own app closed.

## Per-port checklist (plan §4)

- [x] Only the protocol layer ported, with provenance headers and `THIRD_PARTY_NOTICES.md` rows
- [x] Registered once in `BuiltInDrivers`; catalog entries with `"verified": false`
- [x] Replay tests from upstream's packets
- [ ] **Replay tests from our own captures.** Open for every model
- [x] No new capability
- [ ] **The phone app:** bump its submodule pin, then give it the search. Android needs the `BLUETOOTH_SCAN` permission and a scanner behind `IDeviceTransports.ListenAsync`; without them JBL and QCY models keep the phone's own battery. It also has its own 3 second limit on a noise change, where some models need up to 11
