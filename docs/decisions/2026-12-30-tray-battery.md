# The battery level on the tray icon, 2026-12-30

**Status:** branch `claude/tray-battery`, into `dev`. · **Date:** 2026-12-30

## Why this work happened

The owner wants to see how much charge the earbuds have, and whether they are charging, next to the clock without opening Samaat. The tray icon was a fixed "S"; the level was only in its tooltip, and charging was nowhere.

The first version was a coloured tile with a large number. The owner rejected it: it looked like nothing else on the taskbar. This is the second, drawn after Windows' own battery.

![Every state, beside the Windows icons](../images/tray-icon.png)

## Decisions

- **It looks like Windows 11's battery** (the 2025 design): a thin outline in the taskbar's text colour, and only the charge inside changes colour. Green with a bolt is charging, amber is low, red is critical. Windows' icon doesn't move, so neither does this one.
- **Two earbuds at the top left corner** say whose battery it is. That corner is where Windows used to put its own marks.
- **Drawn, not taken.** Windows' picture isn't copied. Its icon fonts (Segoe Fluent Icons, Segoe MDL2 Assets) could be used at run time, but the glyphs Microsoft documents are the one-colour design before this one.
- **The percentage is inside the battery.** Beside it, as Windows does for a laptop, would take a second tray icon that Windows can hide or move on its own: tray icons are always square. There is no room for "%" at any size.
- **The charge is softer than in Windows, its colours a little deeper.** The digits stand on it and keep one colour wherever the charge ends. Digits that switched colour halfway were tried and were hard to read below 32 px.
- **Tight at 100 % scaling (16 px).** The number and the battery come first: the earbuds are a head and a short stem, and the charge touches the outline.
- **One icon speaks for one device:** the connected one with the least charge, earbuds in use before any that are charging. One icon per device would fill the taskbar.
- **It speaks for the lower bud**, and says "charging" only when that bud reports it. One bud in the case doesn't make the other one charge.
- **No level, no battery.** Nothing connected, or a device that reports nothing, shows the logo.
- **The taskbar's colour is its own setting** ("Windows mode"), apart from the one apps follow. Samaat reads it from the registry and Windows signals the change.
- **Redrawn only on change.** Readings that repeat the last one don't reach Windows. No timer was added.

## Not verified

A real Windows taskbar and real earbuds. The icon, tooltip and menu ran on Linux with simulated earbuds. The choice of icon size was read from Avalonia's code, not watched. To try by hand: the icon at your display scaling, the tooltip's line breaks, a bud going into the case, switching Windows between light and dark, and the icon after Explorer restarts. On Windows the digits are Segoe UI; the picture above uses Inter.
