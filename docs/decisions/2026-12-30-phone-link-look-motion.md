# Phone link order, the earbuds drawn, and movement, 2026-12-30

**Status:** branch `claude/samaat-improvements`, on top of `fix/audit-hardening` ([record](2026-11-10-audit.md)), into `dev`. · **Date:** 2026-12-30 · The rail described here was replaced the same day: [the second look](2026-12-30-second-look.md).

## Why this work happened

A second pass over both apps with the owner's app rule book (security, input, speed, design, workflow) and what was learned improving their other app: treat everything from another device as hostile, always say how something ended, ask before a step that can't be undone, let movement explain a change, and test what can really go wrong.

## Fixed

| Severity | Problem | Fix |
|---|---|---|
| High | **News from the phone could be handled out of order.** Every message ran on its own task, so "connected" and "disconnected" sent close together could land the wrong way round and leave a wrong state on screen. | `PeerChannel` handles news in the order it arrives. Requests still run side by side, so a slow one can't block the link. |
| High | **A failed move could look like a success on the other screen,** or stay on "Connecting…" for good after a cancel. | Every move ends with `Done` and its outcome, cancels included. The outcome travels to the phone (an older app ignores it), and both screens show a failure as one. |
| High | **A pairing nobody answered blocked the next one.** | It ends by itself, says so, and frees the slot. |
| Medium | **Text from the other device was only partly checked.** Names were cut in some places and shown raw in others; control characters and right-to-left overrides could disguise a name. | One rule for all of it (`PeerText`), applied where messages are read: cleaned, capped, and a list holds at most 200 devices. |
| Medium | **After the computer's address changed, the phone kept dialling the old one.** | It takes turns between the address it hears and the one it stored. |
| Medium | **An accepted pairing that then failed closed without a word.** | It says it didn't finish, and what to check. |
| Medium | **Forget ended a pairing on one click.** | It asks first, beside the phone, with Keep first. The keyboard's place moves to the question and back. |
| Low | **A page opened where the last one was scrolled to.** One scroll viewer is shared by every page. | Each page starts at its top. |

## Look

- **The earbuds are drawn.** `BudArt` replaces the flat grey silhouettes for models without a photo: tip, body, stem and case, in theme colours, at every size from the sidebar to the stage. One "?" on the case instead of three. (The polish pass had [suggested](../design/ui-audit.md) real artwork here.) The black "mystery earbuds" picture and the model photos are unchanged.
- **The rail says each thing once.** The large figure is hidden when the artwork already shows a level per piece (also suggested then). The rail is centred, and stays in view while the panels beside it scroll.
- **A move has a picture:** this computer, the phone, and the earbuds between them (`MoveTrack`). It only shows what the two sides report (`HandoffTrack`): on one, leaving, between, arrived.
- **The rings mean something.** They pull in under noise cancelling and open up in transparency: a picture of the mode, not a measurement.
- A device with one combined level is labelled "Battery", not "Lowest bud", as on the phone.

## Movement

Everything is in `Samaat.UI/Styles/Motion.axaml`, shared with the phone, and only applies while the root has the class `motion`. "Reduce motion" removes the class, so there is no list of exceptions to keep up to date. The table is in the [UI audit](../design/ui-audit.md#movement-2026-12-30).

Two things learned while building it, both now covered by tests:

- **A transform keyframe breaks other transforms.** Avalonia puts a transform on every control the selector could match, moving or not, which silently killed press feedback and the switch knob. Movement goes through the `Motion` attached properties instead, and `DesignSystemTests` refuses transform keyframes.
- **A fade from "transparent" passes through grey.** Button colours change at once.

The 2026-11-05 review removed the tab cross-fade because two pages overlapped. That still holds: only the arriving page moves, its first panel without a wait.

## Not verified

Windows, a real phone and real earbuds. The tests ran on Linux against the simulator and a real phone client over loopback; the Windows-only tests run in CI.

## Left for the owner

The five decisions in [the device platform proposal](../plans/2026-11-10-device-platform.md) are untouched.
