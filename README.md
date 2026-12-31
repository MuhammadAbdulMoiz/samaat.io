<p align="center"><img src="docs/images/logo.png" width="72" alt="Samaat logo" /></p>

<h1 align="center">Samaat</h1>

<p align="center">
  <b>One app for Bluetooth earbuds from any brand.</b><br />
  Battery for each bud, noise control, EQ, connections and shared audio, on Windows, plus an Android app to move your earbuds between phone and computer.
</p>

<p align="center">
  <a href="https://github.com/MuhammadAbdulMoiz/samaat.io/actions/workflows/ci.yml"><img src="https://github.com/MuhammadAbdulMoiz/samaat.io/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10" />
  <img src="https://img.shields.io/badge/UI-Avalonia%2011-8B44AC" alt="Avalonia 11" />
  <img src="https://img.shields.io/badge/platform-Windows%20%C2%B7%20any%20OS%20simulated-0B0D10" alt="Windows, or any OS with simulated earbuds" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-GPL--3.0--or--later-blue" alt="Licence: GPL-3.0-or-later" /></a>
</p>

<p align="center">
  <a href="#quick-start">Quick start</a> &nbsp;·&nbsp;
  <a href="#supported-earbuds">Supported earbuds</a> &nbsp;·&nbsp;
  <a href="#how-its-built">How it's built</a> &nbsp;·&nbsp;
  <a href="#development">Development</a> &nbsp;·&nbsp;
  <a href="docs/STATUS.md">Status</a> &nbsp;·&nbsp;
  <a href="docs/FEATURE-IDEAS.md">Ideas</a> &nbsp;·&nbsp;
  <a href="CONTRIBUTING.md">Contributing</a> &nbsp;·&nbsp;
  <a href="#licence">Licence</a>
</p>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/buds-pro.png" />
  <source media="(prefers-color-scheme: light)" srcset="docs/images/buds-pro-light.png" />
  <img src="docs/images/buds-pro.png" width="100%" alt="Samaat showing a pair of earbuds with separate left, right and case battery levels" />
</picture>

Every earbud brand ships its own app, and most only run on a phone. Samaat works out which earbuds are connected and what they can actually do, then shows only the controls that work. Anything it can't do is greyed out with the reason, never just missing.

## What it does

<table>
  <tr>
    <td width="50%" valign="top">
      <b>Battery for each piece</b><br />
      <sub>Left bud, right bud and case, read from the earbuds' own protocol. When a model only reports one number, you get the Windows level, labelled as such.</sub>
    </td>
    <td width="50%" valign="top">
      <b>Noise control and EQ</b><br />
      <sub>Noise cancelling, transparency and the earbuds' EQ presets, on models whose protocol Samaat speaks. Every change is confirmed by reading it back.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>Connect and disconnect</b><br />
      <sub>Connect or disconnect your earbuds from the app or the tray, the same way Windows Settings does.</sub>
    </td>
    <td width="50%" valign="top">
      <b>Share audio and Switch here</b><br />
      <sub>Play what Windows is playing on up to three more outputs at once, each with its own delay, or move all audio to another output in one click.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>Move to your phone and back</b><br />
      <sub>With Samaat on your Android phone, move the earbuds between the phone and the computer from either one, even earbuds that connect to one device at a time. If the other side can't connect them, they go back where they were.</sub>
    </td>
    <td width="50%" valign="top">
      <b>Paired by a code</b><br />
      <sub>Pair the phone and the computer once by comparing a 6-digit code. They talk over your Wi-Fi, or straight over Bluetooth when they share no network, with an encrypted link: no account, no server.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>Works with unknown earbuds</b><br />
      <sub>Earbuds are matched by the protocol they speak (Google Fast Pair, Jieli RCSP), not by name. Unknown models get a neutral look you can swap for any known model's photo.</sub>
    </td>
    <td width="50%" valign="top">
      <b>Stays out of the way</b><br />
      <sub>Battery level and charging on the tray icon, next to the clock; low-battery notifications, start with Windows, three layouts (Studio, Focus, Glance), dark and light themes, and reduced motion.</sub>
    </td>
  </tr>
</table>

<p>
  <img src="docs/images/buds-pro-sound-share.png" width="49%" alt="Share audio card: one source, a sharing row with its delay slider, and idle rows with Switch here" />
  <img src="docs/images/buds-pro-connections.png" width="49%" alt="Links page: connect or disconnect this computer and see the earbuds' other devices" />
</p>

## Quick start

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Check it with `dotnet --version`.

```bash
git clone https://github.com/MuhammadAbdulMoiz/samaat.io.git
cd samaat.io

# Windows, with real Bluetooth
dotnet run --project src/Samaat.App -f net10.0-windows10.0.19041.0

# Any OS (Linux, macOS, Windows), with three simulated pairs of earbuds
dotnet run --project src/Samaat.App -f net10.0
```

| Option | What it does |
|---|---|
| `--simulate` | Add the simulated earbuds next to the real ones (Windows) |
| `--simulate=worst` | Simulate worst-case earbuds instead: long, short, right-to-left and emoji names, missing fields, 0 % and 100 %, unreported readings, seven linked devices |
| `--simulate=empty` | Simulate no earbuds at all, to see the empty states |
| `--all-devices` | List every paired Bluetooth device, not only audio devices |
| `--minimized` | Start in the tray |
| `--multi-instance` | Run beside a copy that is already open. Without it, a second launch brings the running window forward and exits |

To check what Samaat detects on real hardware without the UI, run the console tool:

```bash
dotnet run --project src/Samaat.Cli -f net10.0-windows10.0.19041.0 -- --watch
```

The phone app lives in its own repo, **[samaat-mobile](https://github.com/MuhammadAbdulMoiz/samaat-mobile)**. It runs on Android, or in a window on your laptop, and pairs with this app ([try it](docs/TRY-IT.md)).

## Supported earbuds

| Earbuds | How Samaat talks to them | What works | Hardware notes |
|---|---|---|---|
| **Audionic ParadoX-E** | Jieli RCSP over BLE | Battery per bud, noise control, EQ presets | [2026-11-03](docs/hardware-tests/2026-11-03-audionic-paradox-e.md) |
| **realme Buds T200 Lite** | Google Fast Pair message stream | Battery per bud (case when it reports one), firmware version | [2026-11-03](docs/hardware-tests/2026-11-03-realme-buds-t200-lite.md) |
| **Bose QC Headphones** | Bose BMAP over RFCOMM | Battery and noise mode (Quiet, Aware); switching isn't tried on a real one yet | [2026-11-05](docs/hardware-tests/2026-11-05-bose-qc-headphones.md) |
| **CMF Buds** | Nothing's RFCOMM protocol | Battery per bud and case, noise control, EQ presets | [2026-11-06](docs/hardware-tests/2026-11-06-cmf-buds.md) |
| **Zero Lifestyle Quantum Zbuds** | Windows only (no vendor protocol found) | Overall battery, connect, share audio | [2026-11-02](docs/hardware-tests/2026-11-02-quantum.md) |
| **Microsoft Modern Wireless Headset** | Windows only | Overall battery, connect, share audio | – |
| **Any Fast Pair earbuds** | Google Fast Pair message stream | Battery, when the earbuds report it | – |
| **Any Jieli earbuds** | Jieli RCSP over BLE | What the earbuds list when asked | – |
| **Any earbuds with an Airoha control service** | Airoha RACE | Battery | – |
| **Anything else paired** | Windows | Overall battery, connect, share audio | – |

**243 more models, not yet tried by us.** Samaat reads their battery, and on most it shows and changes the noise mode, the way other open source projects do. Those projects or their users ran nearly all of them on real earbuds ([what each one shows](docs/decisions/2026-12-30-more-earbuds.md), [which ones can be switched](docs/decisions/2026-12-30-noise-switching.md)). Under the control it says so when nobody has tried a model with Samaat.

<details>
<summary>See all 243 by brand</summary>

| Brand | Models | |
|---|---|---|
| **1MORE** | 2 | SonoFlow, SonoFlow S |
| **Baseus** | 4 | Bass BC1, Bass BP1 Pro ANC, Bass BP1 Ultra, Bowie MC1 |
| **boAt** | 1 | Nirvana Lucid |
| **Bose** | 12 | Noise Cancelling Headphones 700, QuietComfort 35, QuietComfort 35 II, QuietComfort 45, QuietComfort Earbuds, QuietComfort Earbuds II, QuietComfort Headphones (2nd Gen), QuietComfort Ultra Earbuds (2nd Gen), QuietComfort Ultra Headphones, QuietComfort Ultra Headphones (2nd Gen), Sport Earbuds, Ultra Open Earbuds |
| **Cambridge Audio** | 1 | Melomania A100 |
| **Denon** | 1 | PerL Pro |
| **EarFun** | 6 | Air Pro 4, Air Pro 4+, Air Pro 4i, Air S, Free Pro 3, Tune Pro |
| **EDIFIER** | 1 | X5 Pro |
| **HONOR** | 6 | Earbuds 2, Earbuds 2 Lite, Earbuds 2 SE, Earbuds 3 Pro, Earbuds S2, Earbuds X10 Pro |
| **HUAWEI** | 15 | FreeBuds 3, FreeBuds 4i, FreeBuds 5i, FreeBuds 6i, FreeBuds 7, FreeBuds 7i, FreeBuds Pro 4, FreeBuds Pro 5, FreeBuds SE, FreeBuds SE 2, FreeBuds SE 4 ANC, FreeClip, FreeClip 2, FreeLace Pro, FreeLace Pro 2 |
| **JBL** | 7 | Live Buds 3, Tune 230NC TWS, Tune 780NC, Tune Beam 2, Tune Buds, Wave Beam 2, Wave Buds 2 |
| **MOONDROP** | 4 | EDGE, PILL, Pudding, Space Travel 2 |
| **Nothing** | 18 | CMF Buds 2, CMF Buds 2 Plus, CMF Buds 2a, CMF Buds Neo, CMF Buds Pro, CMF Buds Pro 2, CMF Headphone Pro, CMF Neckband Pro, Ear, Ear (1), Ear (2), Ear (3), Ear (3a), Ear (a), Ear (open), Ear (stick), Headphone (1), Headphone (a) |
| **OnePlus** | 18 | Buds 3, Buds 4, Buds Ace, Buds Clip, Buds Pro 2, Buds Pro 2R, Buds Pro 3, Buds Pro 4, Buds Z2, Bullets Wireless Z3, BulletsWireless Z2 ANC, Nord Buds 2, Nord Buds 2r, Nord Buds 3, Nord Buds 3 Pro, Nord Buds 3r, Nord Buds 4, Nord Buds 4 Pro |
| **OPPO** | 13 | Enco Air2 Pro, Enco Air3 Pro, Enco Air3i, Enco Air5, Enco Air5 Pro, Enco Buds, Enco Buds2, Enco Buds2 Pro, Enco Buds3 Pro, Enco Free2, Enco Free3, Enco X, Enco X4 |
| **oraimo** | 1 | FreePods 4 |
| **QCY** | 8 | AilyBuds Pro, H3 Pro, MeloBuds N30, MeloBuds N65, MeloBuds N70, MeloBuds Pro, T13 ANC 2, T18 |
| **realme** | 25 | Buds Air 3, Buds Air 3 Neo, Buds Air 3S, Buds Air 5, Buds Air 5 Pro, Buds Air Pro, Buds Air6, Buds Air6 Pro, Buds Air7, Buds Air7 Pro, Buds Air8, Buds Air8 Pro, Buds Clip, Buds Q2s, Buds T01, Buds T100, Buds T110, Buds T200, Buds T200x, Buds T300, Buds T310, Buds T500, Buds T500 Pro, Buds Wireless 3, Buds Wireless 5 ANC |
| **Samsung** | 13 | Galaxy Buds, Galaxy Buds Core, Galaxy Buds FE, Galaxy Buds Live, Galaxy Buds Pro, Galaxy Buds+, Galaxy Buds2, Galaxy Buds2 Pro, Galaxy Buds3, Galaxy Buds3 FE, Galaxy Buds3 Pro, Galaxy Buds4, Galaxy Buds4 Pro |
| **Sennheiser** | 8 | ACCENTUM, ACCENTUM Plus, ACCENTUM True Wireless, HDB 630, MOMENTUM 4, MOMENTUM 5, MOMENTUM True Wireless 3, MOMENTUM True Wireless 4 |
| **Sony** | 25 | LinkBuds, LinkBuds Fit, LinkBuds S, MDR-XB950BT, ULT WEAR, WF-1000XM3, WF-1000XM4, WF-1000XM5, WF-1000XM6, WF-C500, WF-C510, WF-C700N, WF-C710N, WF-SP800N, WH-1000XM2, WH-1000XM3, WH-1000XM4, WH-1000XM5, WH-1000XM6, WH-CH520, WH-CH720N, WH-XB900N, WH-XB910N, WI-C100, WI-SP600N |
| **Soundcore** | 43 | A20i, AeroClip, C30i, C50i, Liberty 2 Pro, Liberty 2 Pro+, Liberty 3 Pro, Liberty 4, Liberty 4 NC, Liberty 4 Pro, Liberty 5, Liberty Air 2 Pro, Life 2 Neo, Life A2 NC, Life Dot 2 NC, Life Dot 2S, Life Note 3, Life Note 3S, Life P2 Mini, Life P3, Life Q30, Life Q35, Life Tune, Life Tune Pro, P20i, P25i, P30i, P31i, P40i, Q11i, Q20i, R50i, R50i NC, R60i NC, Sleep A30, Space 2, Space A40, Space One, Space One Pro, Space Q45, Sport X20, V20i, Vortex |
| **SOUNDPEATS** | 9 | Air4 Pro, Air5, Air5 Pro+, Aura Nebula, C30, Clip1, H3, POP Clip2, T3 Pro |
| **Technics** | 1 | EAH-AZ100 |
| **TRUEFREE** | 1 | Clip C10 |

</details>

Protocol notes are in [`docs/protocols`](docs/protocols). Adding a model is a JSON file in [`devices/`](devices/README.md). No model is marked `verified` in the catalog yet: that needs the full hardware checklist in [CONTRIBUTING.md](CONTRIBUTING.md), and until then the app says "recognised, not yet verified on hardware".

## How it's built

Samaat solves "many vendors, one UI" in three moves:

1. **Drivers turn bytes into features.** Each vendor protocol is a codec plus an `IEarbudDriver` that returns feature modules (battery, noise control, EQ, multipoint). The UI renders whatever features a device has, so a new vendor needs no UI changes.
2. **Every feature says why.** A capability is *what the earbuds support × what Samaat supports × whether it's available right now × whether it's been verified on hardware*, so every disabled control can explain itself.
3. **Every write is confirmed.** A change is applied, confirmed by the device, and rolled back if it isn't. After 3 s it times out, and the command is cancelled so it can't block the next one.

```
Samaat.App · Samaat.Cli               composition roots: the desktop app and a hardware check tool
  ├─ Samaat.UI                        design system shared with the phone: tokens, metrics, icons, artwork
  ├─ Samaat.Drivers                   the one list of shipped drivers
  │    └─ Samaat.Protocols.*          Jieli RCSP · Google Fast Pair · Bose BMAP · BLE Battery Service
  ├─ Samaat.Handoff                   phone link: pairing, encrypted sessions, moving earbuds with rollback
  ├─ Samaat.Simulator                 simulated earbuds for UI work and tests
  └─ Samaat.Platform.Windows          WinRT Bluetooth, WASAPI audio sharing, toasts, DPAPI
       Samaat.Core                    features, capabilities, commands, driver contracts, device catalog
         Samaat.Transport             GATT and RFCOMM abstractions
```

Dependencies only point down, and a test reads every project file to keep it that way. The full picture, including how a device becomes a dashboard and how a change reaches the earbuds, is in **[ARCHITECTURE.md](docs/ARCHITECTURE.md)**.

Module pages: [battery](docs/modules/battery.md), [noise control](docs/modules/noise-control.md), [connections](docs/modules/connections.md), [audio sharing](docs/modules/audio-share.md), [phone handoff](docs/modules/phone-handoff.md), [settings](docs/modules/settings.md), [tray](docs/modules/tray.md). UI design notes: [design/ui-audit.md](docs/design/ui-audit.md).

## Development

```bash
dotnet build Samaat.slnx    # warnings are errors
dotnet test Samaat.slnx     # over 1,300 tests, about two minutes
```

We work test-first: write a failing test, make it pass, then refactor ([STATUS.md §4](docs/STATUS.md#4-working-on-samaat-tdd)). CI runs the same two commands on Ubuntu and Windows for every pull request.

| Test project | Covers |
|---|---|
| `Samaat.Core.Tests` | Capability model, battery rules, commands, device catalog and registry, settings, and the architecture rules |
| `Samaat.Protocols.Tests` | Each codec against recorded byte traces, each driver, and every shipped `devices/*.json` model |
| `Samaat.Handoff.Tests` | Pairing, encryption, the wire protocol, and moving earbuds with rollback |
| `Samaat.App.Tests` | View models, plus headless UI tests that render every page in both themes and check hit targets, accessible names, WCAG AA contrast, and that views use design tokens only |

To save the rendered screenshots for review, set `SAMAAT_SCREENSHOTS` to a folder before `dotnet test`. The images in [`docs/images`](docs/images) come from there.

Where things go:

| You're adding | Put it in |
|---|---|
| A new earbud model | `devices/<vendor>/<model>.json` ([format](devices/README.md)) |
| A new vendor protocol | `src/Samaat.Protocols.<Vendor>`, registered in `Samaat.Drivers` ([steps](docs/ARCHITECTURE.md#adding-a-vendor)) |
| A new capability | A feature interface in `Samaat.Core`, then the simulator, then the UI |
| A colour, size or radius | A token in `Samaat.UI/Styles/Tokens.axaml` or `Metrics.axaml`, never a literal in a view |

## Contributing

Bug reports with the Diagnostics tab's **Copy report** are the most useful thing you can send. To add earbuds or a protocol, read [CONTRIBUTING.md](CONTRIBUTING.md): protocols come from your own captures or are ported, with credit, from compatible open-source projects, and a model is only marked verified with hardware evidence.

## Privacy

Samaat needs no account and no server. The phone link stays between your two devices, on your local network or over Bluetooth, and is encrypted; and paired phones are stored encrypted on your computer (DPAPI on Windows).

## Licence

Samaat is free software: you can redistribute it and change it under the terms of the [GNU General Public License, version 3 or later](LICENSE). It comes with no warranty. Third-party code and its licences are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

GPL-3.0 lets Samaat reuse protocol work from GPL, MIT and Apache-2.0 projects, with credit to each source (see [CONTRIBUTING.md](CONTRIBUTING.md#protocol-work-and-licences)).
