# Samaat privacy policy

_Last updated: 30 December 2026_

Samaat is a Windows app that shows battery, noise control and other settings for your wireless earbuds and headphones.

## What Samaat collects

Nothing. Samaat has no accounts, ads, analytics or telemetry, and it does not send any data over the internet. Phone handoff, described below, only talks to your own phone, on your local network or straight over Bluetooth.

## What stays on your computer

- **Bluetooth**: Samaat talks to your earbuds over Bluetooth to read their battery and change their settings. That information is only shown in the app.
- **Settings**: your preferences (theme, notifications, start with Windows and so on) are saved in a file on your computer and never leave it.
- **Battery history**: the battery levels of the last 24 hours are saved in a file next to your settings, so Samaat can draw them and guess the time left. Older levels are deleted, and the file never leaves your computer.
- **Diagnostics log**: Samaat writes errors it handles (for example a device that didn't answer) to a small log file next to your settings, capped at about half a megabyte. It may contain device names and Bluetooth addresses. It never leaves your computer on its own. Diagnostics → Copy report or Save report makes a text for you to share: it keeps the name and model of your earbuds and a few app-wide log lines, and leaves out the unit half of Bluetooth addresses, the names of this computer and its user, and local network addresses.

## Local network (phone handoff)

Samaat can move your earbuds between this computer and your Android phone. This uses your local network (your Wi-Fi) or, when the two share no network, Bluetooth between them. It never uses the internet, and only starts once you pair a phone:

- **While you're pairing a phone**, the computer announces itself on the local network every few seconds (a UDP broadcast with its name, Samaat's protocol version and a port number), so the phone can find it. Other devices on the same network can see that announcement. It stops when pairing ends.
- **Once a phone is paired**, the computer waits for that phone to connect on one TCP port. Everything sent between them (the earbuds each one can see, and move requests) is encrypted with a key only the two of them share.
- **Over Bluetooth**, the computer offers a service named "Samaat" to nearby devices while a phone is paired or pairing is open. Only your paired phone gets past it, everything is encrypted with the same key, and the connection opens for a move and closes when it isn't used. The two devices keep each other's Bluetooth address.
- The pairing keys stay on the two devices.

If you never pair a phone, Samaat sends nothing on your network and offers nothing over Bluetooth. In the Microsoft Store version, phone handoff is not available yet.

Uninstalling Samaat removes the app and its saved settings.

## Children

Samaat collects no personal information from anyone, including children.

## Changes

If this policy changes, the new version will be published at this address with a new date.

## Contact

Questions: open an issue at https://github.com/MuhammadAbdulMoiz/samaat.io/issues
