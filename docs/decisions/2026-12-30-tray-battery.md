# The battery level on the tray icon, 2026-12-30

**Status:** branch `claude/tray-battery`, into `dev`. · **Date:** 2026-12-30

## Why this work happened

The owner wants to see how much charge the earbuds have, and whether they are charging, next to the clock without opening Samaat. The tray icon was a fixed "S"; the level was only in its tooltip, and charging was nowhere.

![Every state and size](../images/tray-icon.png)

## Decisions

- **The icon is the number.** A battery outline at 16 px leaves no room for one, and "about half" isn't what was asked for.
- **One icon speaks for one device:** the connected one with the least charge, earbuds in use before any that are charging. One icon per device would fill the taskbar.
- **It speaks for the lower bud**, and says "charging" only when that bud reports it. One bud in the case doesn't make the other one charge.
- **No level, no number.** Nothing connected, or a device that reports nothing, shows the logo.
- **Its own tile**, dark, lime or red, instead of following the taskbar's theme. It reads on both without a registry watch.
- **Not by colour alone:** charging has a bolt, low has a "!". A test compares the states in grey.
- **Digits from whole-pixel bars**, not a font. A font's curves blur at 16 and 20 px, and a blurred 6 looks like an 8.
- **Redrawn only on change.** Readings that repeat the last one don't reach Windows. No timer was added.

## Not verified

A real Windows taskbar and real earbuds. The icon, tooltip and menu ran on Linux with simulated earbuds. The choice of icon size was read from Avalonia's code, not watched. To try by hand: the icon at your display scaling, the tooltip's line breaks, a bud going into the case, and the icon after Explorer restarts.
