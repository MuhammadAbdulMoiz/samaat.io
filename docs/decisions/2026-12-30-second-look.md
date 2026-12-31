# The second look: ringed earbuds, noise control as pictures, battery over time, 2026-12-30

**Status:** branch `claude/samaat-improvements`, into `dev`, on top of [the phone link, look and movement work](2026-12-30-phone-link-look-motion.md). The phone's half is in samaat-mobile's record of the same name. · **Date:** 2026-12-30

## Why this work happened

The owner looked at the first pass and didn't see enough change. A picture of every screen, before and after, showed why: the window still had large empty areas, the most used control was a row of small text buttons, and the drawings were too faint to notice. It also showed four faults. The owner asked for the faults to be fixed and for a second round.

## Faults fixed

| Problem | Fix |
|---|---|
| A long failure message was cut off at the panel's edge | Every message box gives its text the width that is left, and it wraps |
| The move picture showed earbuds for a headset | It shows what the device is |
| The sidebar's earbuds were nearly black on black | They are lit, and the current device's are in the accent |
| The rings behind the earbuds were hard to see | Thicker and brighter; they fade out before the numbers |
| Licence and Source code were underlined text | Quiet buttons, like the rest |

## What changed

- **The device page has one hero** (`DeviceHero`), as wide as the page: each earbud and the case inside its own battery ring, its level under it. It replaces the narrow rail on the left and the row of battery tiles, which said the same numbers twice.
- **Noise control is a row of pictures** (`NoiseModes`), each showing how far the outside gets in. Overview, Sound and Focus use the same part. A model with one on/off switch gets two of the same tiles, so there is one way to learn. Glance has the same modes as an icon and a word.
- **Battery over time** (`BatteryToday`, `Samaat.Core/Battery/BatteryHistory`): the lowest bud's level over the last day, and a guess at the time left.
- **Equalizer presets show their curve** (`EqCurve`), drawn from the gains the earbuds report. A preset without reported gains has no curve: Samaat doesn't make one up.
- **Settings is five short groups** (Look, Battery, Background, Phone, About) instead of one long page. A narrow window puts the groups in a row on top.
- **Empty pages say what to do next**, in three steps, with a button that opens Bluetooth settings.

## Decisions

- **The time left is a guess and says so.** It needs at least 20 minutes and a drop of 3 % without charging; before that the card says it is too early. Charging and gaps longer than five minutes start a new run.
- **A slow battery is still watched.** An unchanged level is written down at least every five minutes, so a battery that takes ten minutes over one percent isn't mistaken for one nobody watched. (Found by drawing a made-up day for the pictures; the first tests all fell too fast to see it.)
- **Levels are kept for 24 hours, on this computer only**, in `battery-history.json` beside the settings. [PRIVACY.md](../../PRIVACY.md) says so.
- **A name tells earbuds from headsets in one place** (`DeviceNames`), for both apps. Sony's "WF-" range used to be drawn as headphones.
- **A page's movement starts once the page exists.** Measured on the phone app: building a device page the first time took longer than its slide lasts, so the slide was never seen. The root carries `arriving` until the page is laid out.

## Not verified

Windows, a real phone and real earbuds. Everything ran on Linux against the simulator, at 400 to 1920 px wide, light and dark, with worst-case names and levels. Still worth trying by hand: the battery line over a real day, whether the guess feels right, and the equalizer curves on earbuds that report gains.
