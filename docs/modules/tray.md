# Module: Tray and notifications

Status: **implemented (v0.3)**. Notifications are **verified on one PC only**; a clean-machine check is still open.

## What it does

- **Tray icon**: the battery level itself, as a number over a short bar. Charging turns the tile lime and adds a bolt; low turns it red and adds a "!". So no state depends on colour alone. With nothing connected, or no level reported, it is the Samaat logo. Clicking it opens the window. ([every state and size](../images/tray-icon.png))
  - **Which device:** the connected one with the least charge; earbuds in use come before any that are charging. **Which bud:** the lower one, and it shows as charging only when that bud reports it.
  - **Low** follows the threshold in Settings › Battery.
  - It has its own tile, so it looks the same on a light and a dark taskbar.
  - Settings › Background › **Battery on the tray icon** switches the number off.
- **Tooltip** (at most 127 characters, Windows' limit): the icon's device with left, right and case, each with its charging state, then a line per other connected device. What doesn't fit is counted ("+2 more").
- **Menu**: one line per device, Open Samaat, Refresh devices, Quit.
- **Close to tray** (Settings › Keep running in the tray, on by default): closing the window hides it; Quit in the tray menu exits. With the setting off, closing exits. If the tray icon can't be created, closing always exits.
- `--minimized` starts with only the tray icon (used by Start with Windows).
- **System notifications** for low/critical battery alerts (Settings › System notifications, on by default), in addition to the in-app toasts. On Windows Samaat registers itself as `Samaat.App` under `HKCU\Software\Classes\AppUserModelId` and shows a toast; any failure is logged and ignored. Elsewhere it is a no-op.
- `--test-notification` shows one notification after startup, for checking a machine by hand.

## Code

| Piece | Where |
|---|---|
| `INotifier` (+ no-op) | `src/Samaat.Core/Platform/INotifier.cs` |
| Windows toast | `src/Samaat.Platform.Windows/WindowsToastNotifier.cs` |
| Which device and what the tooltip says | `src/Samaat.App/Tray/TraySummary.cs` |
| Drawing the live icon | `src/Samaat.App/Tray/TrayBadge.cs` |
| Icon, menu, when to redraw | `src/Samaat.App/Tray/TrayController.cs` |
| Close decision | `src/Samaat.App/Tray/CloseBehavior.cs` |
| Wiring | `src/Samaat.App/App.axaml.cs` |

## Keeping the icon next to the clock

Windows 11 puts a new icon in the hidden pop-up (the **^** arrow). Drag it from there onto the taskbar, or turn Samaat on under Settings › Personalization › Taskbar › Other system tray icons. An app can't do this for the user.

## How the icon is drawn

`TrayBadgeArt` draws 16, 20, 24, 28, 32, 36, 40, 48 and 64 px into one `.ico`; Avalonia picks the one nearest 16 px times the taskbar's scaling. The digits are whole-pixel bars, because a font blurs at 16 px. Nothing polls: the icon is redrawn only when its number or state changes.

## Tests

`TrayTests.cs` (which device, tooltip text, menu lines, close decision), `TrayIconTests.cs` (every level and state at every size, and the icon following simulated earbuds) and `NotifierTests.cs` (alerts reach the notifier only when enabled). The toast and the real taskbar are checked by hand, not by tests.
