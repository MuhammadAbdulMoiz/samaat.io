# A Bluetooth link between the computer and the phone, 2026-12-30

**Status:** branch `claude/bluetooth-link`, into `dev`. The phone's half is the same branch in samaat-mobile. **Not tried on real radios** · **Date:** 2026-12-30

## Why this work happened

Moving earbuds only worked with both devices on the same Wi-Fi. The owner wanted it to work on different networks. How it works now: [phone-handoff.md](../modules/phone-handoff.md#two-links-wi-fi-and-bluetooth).

## Decisions

- **Bluetooth, not the internet.** Someone who moves earbuds between two devices has both within reach, so no network is needed. It keeps the promise in PRIVACY.md: no account, no server, nothing over the internet.
- **Beside Wi-Fi, not in its place.** Wi-Fi is used when it works. The app picks and says which one it uses.
- **RFCOMM.** Windows and Android both offer it to ordinary apps, both already use it here for earbuds, and it is a plain stream, so pairing, encryption and messages are the ones Wi-Fi has.
- **Open for a move, not all day.** Holding a connection would keep both radios awake. Offering a service doesn't.
- **No system pairing asked for.** Samaat's pairing already proves both sides. A second pairing question in Windows and Android would be one more thing to get wrong.
- **No scanning.** To pair without Wi-Fi the phone lists computers it already knows from Bluetooth settings. Finding new ones would need discovery on both sides.
- **Two tries before giving up on the earbuds.** The last reconnect on the computer is tried twice: earbuds that were just let go often refuse the first one.

## What was looked at instead

| Option | Why not |
|---|---|
| Tailscale | Works at any distance, but asks for an account and a VPN app on both devices, and phones allow one VPN at a time |
| Headscale, plain WireGuard | The owner would have to run a server |
| iroh | No C# library; the free relays are for development only |
| WebRTC (SIPSorcery) | Its licence adds a restriction on use that GPL-3.0 doesn't allow; it also needs a relay |
| libp2p for .NET | Getting through home routers isn't built yet |
| A small relay of our own | A server to run for everyone who uses Samaat |

## Also changed

- A phone that didn't answer "let go" is no longer taken as a refusal: it may have let go before the link dropped, so the computer goes on and connects the earbuds.
- A connect on the phone goes on when the link drops, instead of being cancelled with nobody holding the earbuds.
- A move started on the phone whose link drops now reports how it ended, instead of "the connection was lost".

## To try on real devices

1. Update both apps and open both on the same Wi-Fi once, with Bluetooth on.
2. Turn Wi-Fi off on the phone. Move the earbuds each way, from each side.
3. Listen for dropouts during a move, with music playing.
4. Leave the phone app running for a day and compare its battery use with the day before.
