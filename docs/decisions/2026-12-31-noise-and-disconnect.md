# Noise control and Disconnect, 2026-12-31

**Status:** joins the turning models in one pull request into `dev`, for the version after 1.2.0. · **Date:** 2026-12-31

## Why this work happened

The owner on the noise modes: "I don't like the UI of noise controls, like those 3 buttons". On Disconnect: "from the first page I don't know how to disconnect", since it was a small button on the Links page. Then, on the first draft: "Disconnect shouldn't be like a big button at the top, but there should be a flow to use the disconnect option from the overview." They saw pictures of both before this went in.

## Noise control: three ways compared on the real page

| Way | Verdict |
|---|---|
| **A picture of the sound over one slim row of keys** | **Yes.** It shows what a mode does instead of naming it: the room on the left, the earbuds as a line, what gets through on the right |
| Round keys on a line, from quiet to open | No. Off and Adaptive have no place on that line |
| One big sign for the chosen mode, the others as words | No. It says what is on, not what it does, and choosing takes more looking |

- The picture is drawn (`Samaat.UI/Controls/SoundField`), not measured: Samaat has no microphone open. The words under it are "Around you" and "What you hear".
- **A chosen key is an outline until the earbuds confirm it**, and while they are away. Filled means known.
- The keys stay on while a change is under way. The last choice wins, and an answer to an earlier one is ignored.
- A failure says what didn't happen and has Try again. It goes away when the mode comes on late, or the link is gone.
- Off is now described as "Only their fit keeps noise out": silicone tips do keep some out, and the picture shows it.

## Disconnect: where and how

- **"Connected" under the name is the way in.** It is where people look to see the state, on every tab and in Focus. It opens a small panel: what disconnecting does, Disconnect, and the way to other devices.
- No button at the top of the page: disconnecting is rare, and a loud button invites a slip that stops the music.
- No question after the panel. The panel is the one look before it, nothing is lost, and Connect is right there.
- **Afterwards** a strip under the name has Connect. A failure is in the same strip, with a button to Windows' Bluetooth settings, and no longer in a message that goes away.
- With the keyboard the focus goes from step to step; after the mouse it stays away, so a stray Space ends nothing.
- On the Links page the other devices' buttons now say "Disconnect phone", so they can't be taken for this computer's. This computer no longer reads "Playing audio" after it was disconnected.

## Not known yet

- **Nothing here was tried on real earbuds.** The mode commands are the ones that were there.
- Windows has no documented way for an app to end an audio link. Samaat uses the switch Windows Settings uses, which exists for classic Bluetooth audio. An LE Audio pair may have none; those get the button to Bluetooth settings.
- If a pair keeps Samaat's own control channel open, Windows may show it as connected for longer than the 10 s Samaat waits. It would then say it couldn't confirm, though the sound has stopped.
