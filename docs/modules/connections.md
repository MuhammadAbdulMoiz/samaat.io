# Module 3: Multipoint and connected devices

Status: **implemented (v0.2), plus connect and disconnect for this computer (needs a hardware check)**. Tested end to end with the simulator. Real devices show only "this computer" until a vendor adapter exposes multipoint.

![Connections page](../images/buds-pro-connections.png)

## What it does

- Lists every host the earbuds know: **playing audio, connected on standby, not connected, out of range**. The active host is listed first and "This computer" is marked.
- **Switch audio here / Connect**: makes a host the audio source, connecting it first if needed. When the connection limit is reached, the standby host is dropped (never this computer, if there's a choice).
- **Disconnect** another host. Disconnecting *this* computer is refused with guidance to use system Bluetooth settings, because Samaat would lose its control channel.
- A **multipoint switch**. Turning it off drops standby hosts.
- The same confirm-or-roll-back behaviour as noise control.
- When the device has no multipoint support in Samaat, the page shows only this computer's link and says why other devices can't be seen.
- The limits from PLAN.md §8 are always stated on the page.

## Code

| Piece | Where |
|---|---|
| Hosts, options, state, `IMultipointFeature`, capabilities | `src/Samaat.Core/Connections/Multipoint.cs` |
| `MultipointRules`: reference model of switching, disconnecting and toggling | same file |
| Simulated device | `src/Samaat.Simulator/SimulatedMultipoint.cs` |
| View models | `src/Samaat.App/ViewModels/ConnectionsViewModel.cs` |
| Page | `src/Samaat.App/Views/ConnectionsPage.axaml` |

## Connect and disconnect

**Connected**, under a device's name on Overview and every other tab (Focus has it too), opens a small panel (`Shared/Parts/LinkMenu`): what disconnecting does, **Disconnect**, and the way to the other devices. The panel closes when the earbuds have answered. The **This computer** row on the Links page has the same button (`Shared/Parts/LinkButton`), so both look and answer the same. Once the earbuds are away, `Shared/Parts/LinkNote` takes over under the name: it says what happened and has **Connect**. `Ctrl+K` does either, and the tray menu has one "Connect {name}" or "Disconnect {name}" item per device.

All of them use the same two commands on `DeviceViewModel`, which allow one link operation at a time. The panel is the one look before disconnecting; there is no question after it, since nothing is lost and Connect is right there. A failure stays on the device's page with a button to Windows' Bluetooth settings, until the state changes or the next try; it is a toast only when that page isn't on screen.

![A disconnected device](../images/buds-lite-disconnected.png)

- **Windows** (`BluetoothAudioLink`): sends the one-shot `KSPROPSETID_BtAudio` property (reconnect 0, disconnect 1) that Windows Settings uses, to every Bluetooth audio filter (A2DP and hands-free) behind the device's audio endpoints. The endpoints are found by container id. Connect waits up to 15 s for the device to show as connected, disconnect up to 10 s. This is undocumented for apps; if it stops working the fallback is a link to `ms-settings:bluetooth`.
- **No audio endpoint** (or a non-Windows source): no buttons; a **Bluetooth settings** button takes the place of Disconnect, and its tip says that Windows doesn't let Samaat connect or disconnect this device.
- **What Windows may refuse:** the property belongs to the classic audio drivers (A2DP and hands-free). Microsoft doesn't document it for LE Audio, so a pair running on LE Audio may answer with a refusal, which the page shows. The state only counts as disconnected once Windows reports the whole link down; another open connection to the earbuds, Samaat's own control channel included, could keep it up past the 10 seconds. Neither has been seen on a real device.
- **Simulator**: every simulated device can be disconnected and connected again.
- Samaat can lose its control channel while the device is disconnected, so battery and settings stay stale until it returns.

Code: `Samaat.Core/Connections/PcLink.cs` (`IPcLinkFeature`, `AwaitStateAsync`, `SendToAll`), `Samaat.Platform.Windows/BluetoothAudioLink.cs`, `Samaat.Simulator/SimulatedPcLinkFeature.cs`. Tests: `PcLinkTests.cs` (Core) and `PcLinkViewModelTests.cs` (App).

## Tests

`MultipointTests.cs` in Core.Tests (rules, capabilities, simulator) and `ConnectionsViewModelTests.cs` in App.Tests.

## Not yet

- Any real device (needs a vendor adapter).
- Connect and disconnect from this computer is built but has not run on hardware yet; see the checklist in docs/plans/2026-11-04-pc-connect.md.
- Moving earbuds to a phone running Samaat now works with any earbuds, through the computer's connect and disconnect: see [phone-handoff.md](phone-handoff.md).
