# Third-party notices

## JieLi RCSP authentication cipher

`src/Samaat.Protocols.Jieli/JlAuthCipher.cs` is a C# port of the JieLi (Jieli Technology) auth cipher, derived from these MIT-licensed projects:

- Neisvestney [buds-sniffer](https://github.com/Neisvestney/buds-sniffer) `JlAuthCipher.kt`
- ElectronicCats [jieli-ble-badge-research](https://github.com/ElectronicCats/jieli-ble-badge-research) `auth.py`
- hybridherbst [web-bluetooth-e87](https://github.com/hybridherbst/web-bluetooth-e87) `jl_auth_v3.py`

```
MIT License

Copyright (c) the authors of buds-sniffer, ElectronicCats/jieli-ble-badge-research and hybridherbst/web-bluetooth-e87

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Jieli RCSP noise control and EQ commands

The command and attribute layouts used by `src/Samaat.Protocols.Jieli` for noise control and EQ (GetSysInfo/SetSysInfo, the noise-mode and EQ attributes) were learned from Jieli Technology's official SDKs, [Android-JL_Bluetooth](https://github.com/Jieli-Tech/Android-JL_Bluetooth) and [iOS-JL_Bluetooth](https://github.com/Jieli-Tech/iOS-JL_Bluetooth), both licensed under the Apache License 2.0 (https://www.apache.org/licenses/LICENSE-2.0). No SDK code is included; Samaat's implementation is its own. Details: [docs/protocols/jieli-rcsp.md](docs/protocols/jieli-rcsp.md).

## NAudio

`src/Samaat.Platform.Windows/WasapiBackend.cs` uses [NAudio](https://github.com/naudio/NAudio) (`NAudio.Wasapi`, `NAudio.Core`) for WASAPI loopback capture and playback. NAudio is licensed under the MIT License, Copyright (c) Mark Heath & contributors.

## Archivo

The numbers and headings are set in Archivo by Omnibus-Type and the Archivo Project Authors, from
https://github.com/Omnibus-Type/Archivo, under the SIL Open Font License 1.1. The licence text is in
`src/Samaat.UI/Assets/Fonts/Archivo-OFL.txt`.

## Ported protocol code

Code ported from other open-source projects under the porting rule in [CONTRIBUTING.md](CONTRIBUTING.md#protocol-work-and-licences). Each ported file carries a provenance header naming its source; `ProvenanceTests` checks that every source in a header is listed here. Ported files are licensed GPL-3.0-or-later as part of Samaat; the original licence and copyright notice are kept below.

| Project | URL | Commit | Licence | Files |
|---|---|---|---|---|
| GalaxyBudsClient | https://github.com/timschneeb/GalaxyBudsClient | `754b6fdfb1c151b022cece775c8aaad4eb185afa` | GPL-3.0 (Copyright (c) 2019-2026 Tim Schneeberger and contributors) | `src/Samaat.Protocols.Samsung/*` (SPP framing, CRC, status parsing, model table); the test vectors in `tests/Samaat.Protocols.Tests/SamsungTests.cs` come from its `GalaxyBudsClient.Tests/TestData/ExtendedStatusUpdate` |
| OpenSCQ30 | https://github.com/Oppzippy/OpenSCQ30 | `e75a68b70de8eaf2cf0ca364e132085a097557c5` | GPL-3.0 (Copyright (c) 2023-2026 Kyle Scheuing and contributors) | `src/Samaat.Protocols.Soundcore/*` (frame and checksum, state parsing, model table, service selection); the test vectors in `tests/Samaat.Protocols.Tests/SoundcoreTests.cs` come from its `lib/src/devices/soundcore/a3028*` tests and `common/packet` tests |
| BudsLink | https://github.com/maniacx/BudsLink | `0eb4d07dcd7eafabf425d98c607e02fc9519c94b` | GPL-3.0 (BudsLink credits radiance-project/ear-web) | `src/Samaat.Protocols.Nothing/*` (frame, commands, ANC and EQ bytes, model table); the test vectors in `tests/Samaat.Protocols.Tests/NothingTests.cs` are Samaat's own captures |
| SonyHeadphonesClient | https://github.com/Plutoberth/SonyHeadphonesClient | `5620e8ed5deccb957338b54e371b215146080819` | MIT (Copyright (c) 2020 Nir Harel, Mor Gal, Sem Visscher, jimzrt, guilhermealbm, and other contributors) | `src/Samaat.Protocols.Sony/SonyFrame.cs` (framing, escaping, checksum) |
| OpenSCQ30 (newer models) | https://github.com/Oppzippy/OpenSCQ30 | `b9d2bab0ce94dfd4cfe24ecded80b8c50150f817` | GPL-3.0 (Copyright (c) 2023-2026 Kyle Scheuing and contributors) | the newer models in `src/Samaat.Protocols.Soundcore`: model list and test packets (`tests/Samaat.Protocols.Tests/SoundcoreModelTests.cs`) |
| QuickBuds | https://github.com/spizganed/QuickBuds | `4c593a31a89005b0e9c334776f374cc2390a06bc` | GPL-3.0-or-later (Copyright (C) 2026 spizganed) | `src/Samaat.Protocols.Oppo/*`, the field tables of the newer models in `src/Samaat.Protocols.Soundcore`, and their test packets |
| OpenFreebuds | https://github.com/melianmiko/OpenFreebuds | `d362277b14e5be3cebcf654e2d97cd1855717f55` | GPL-3.0 (Copyright (c) melianmiko and contributors) | `src/Samaat.Protocols.Huawei/*` |
| FreeBuddy | https://github.com/TheLastGimbus/FreeBuddy | `9f6d2069a37a6142bb5655541417fe7434278587` | GPL-3.0 (Copyright (c) TheLastGimbus and contributors) | `src/Samaat.Protocols.Huawei/HuaweiMessages.cs` (which byte is which part of the battery) |
| PairFree | https://github.com/Omega-Destroyer/PairFree | `67877f47ebce79ce2893799384f36ee48eb0e36e` | GPL-3.0 | its owners' device reports only (`data/*/reports`): `src/Samaat.Protocols.Nothing`, and the test packets named after it. Its model tables and commands read from the brands' apps are not used |
| BudsLink (newer commit) | https://github.com/maniacx/BudsLink | `663e7d1428be3d7daaa96fd602c6c38a269cc2eb` | GPL-3.0 (Copyright (c) maniacx and contributors; credits radiance-project/ear-web) | the newer models in `src/Samaat.Protocols.Nothing`; `src/Samaat.Protocols.Serial/GaiaDriver.cs` (Sennheiser, Cambridge Audio) and `EdifierDriver.cs` |
| GalaxyBudsClient (newer commit) | https://github.com/timschneeb/GalaxyBudsClient | `b5906c4f0346f74a0c8ba65056c89c5225ae1d62` | GPL-3.0 (Copyright (c) 2019-2026 Tim Schneeberger and contributors) | the Galaxy Buds4 rows of the model table and their test packet |
| SonyBridge | https://github.com/AmitRajput-Dev/SonyBridge | `d4d1cdb9e6dedaefba0db904a2038a6c0e302a76` | MIT | `src/Samaat.Protocols.Sony/SonyMessages.cs` (protocol v2 battery and noise reads), `SonyNoiseCommand.cs` |
| bosectl | https://github.com/aaronsb/bosectl | `67386bff61e3810c4af703215a4c2761bc62aaf0` | MIT (Copyright (c) 2026 Aaron Bockelie) | `src/Samaat.Protocols.Bose/BoseModel.cs`; test packets in `tests/Samaat.Protocols.Tests/BoseBmapTests.cs` |
| bose-rfcomm, bose-connect | https://github.com/kaledcorona/bose-rfcomm | `bb97860f14a3a70fdaf6864d80753c99ca7e3665` | MIT, documents CC BY 4.0 (Copyright (c) 2026 Kaled Corona-Romero) | `src/Samaat.Protocols.Bose/BoseModel.cs` (which channel each model answers on); test packets, some from https://github.com/kaledcorona/bose-connect (MIT) |
| momentum-control | https://github.com/Ariazonaa/momentum-control | `d838ebb66ebb1d065144b4d1fb346e27906653a8` | MIT (Copyright (c) 2026 Ariazonaa) | `src/Samaat.Protocols.Serial/GaiaFrame.cs`, `GaiaDriver.cs` (Sennheiser); test packets |
| peats | https://github.com/hamidriaz1998/peats | `1b57194fe00763497837ed62b3f3076b0f0e8f0b` | MIT (Copyright (c) 2026 hamidriaz1998) | `src/Samaat.Protocols.Serial/GaiaDriver.cs` (SOUNDPEATS); test packets |
| Earlink | https://github.com/wasiulhaque/earlink-earfun-earbuds-controller | `d6da038b4d3fedc51e60efb7a97ee7f6c9f62056` | GPL-3.0-or-later (Copyright (c) wasiulhaque and contributors) | `src/Samaat.Protocols.Serial/GaiaDriver.cs` (EarFun); test packets |
| moondrop-control | https://github.com/FEAKEuser/moondrop-control | `176bca6818ef681df43a0a84a20d6887a041d9ee` | GPL-3.0-or-later (Copyright (c) FEAKEuser and contributors) | `src/Samaat.Protocols.Serial/GaiaDriver.cs` (MOONDROP) |
| earfun-tune-pro | https://github.com/khajiitvaper2017/earfun-tune-pro | `4a73304f71ff1b4cf9ba606b4d05b2aea452b33c` | GPL-3.0-or-later (Copyright (c) khajiitvaper2017) | `src/Samaat.Protocols.Serial/EarFunDriver.cs` |
| EarFun Panel | https://github.com/xue-yuki/earfun-linux | `02f730dbca3f9d1d55ea980e6148d7c0370e849e` | MIT (Copyright (c) 2026 elamgah) | `src/Samaat.Protocols.Serial/EarFunDriver.cs` |
| 1MAS | https://github.com/jfexyz/1MAS | `a942999a96a36dff875ff0aceb591310864126b4` | MIT (Copyright (c) 2026 J. Felix Etcetera) | `src/Samaat.Protocols.Serial/OneMoreDriver.cs`; test packets |
| BoatBar | https://github.com/vaaibhavsharma/BoatBar | `fb2816b6015b45ee3a6a0c2d845ee353af3f64e9` | MIT (Copyright (c) 2026 Vaibhav Sharma) | `src/Samaat.Protocols.Serial/RaceDriver.cs`; test packets |
| technics-az100 | https://github.com/benk7557/technics-az100-windows-app | `fe4ce85ccee60565e6f37767e865b856afa7a7c2` | MIT (Copyright (c) 2026 technics-az100 contributors) | `src/Samaat.Protocols.Serial/RaceDriver.cs`; test packets |
| FreePods for Omarchy | https://github.com/karem505/omarchy-oraimo-freepods | `2a21d85220d1028f96bcbcf74955cbf5bcbf9f85` | MIT (Copyright (c) 2026 Abo-Elmakarem Shohoud) | `src/Samaat.Protocols.Serial/AbMateDriver.cs`; test packets |
| jbl-control | https://github.com/AhmadRun/jbl-control | `cdfedde52dc9e784d5b07aff56b42e680dda1450` | MIT (Copyright (c) 2026 Ahmad Elyan) | `src/Samaat.Protocols.Serial/JblDriver.cs`; test packets, with the owner's Bluetooth address replaced |
| JBLProtocol4 | https://github.com/NeoHBz/JBLProtocol4 | `e7a5a503630a3cb727ece2dbba92cf802d2e8337` | MIT (Copyright (c) 2026 NeoHBz) | `src/Samaat.Protocols.Serial/JblProtocol4Driver.cs`, only what its notes mark as recorded; test packets |
| jbl-on-mac | https://github.com/aimpr0xy/jbl-on-mac | `e7ad49d1c4b02a98209f3d4959d45d006efe5eea` | GPL-3.0 | recorded answers in `tests/Samaat.Protocols.Tests/LowEnergyTests.cs`, and the battery question of the Tune 230NC family |
| qcyx | https://github.com/allansomensi/qcyx | `e3094f31bec29f6cbd0dc89bfabfe4b150956bd8` | MIT (Copyright (c) 2026 Allan Somensi) | `src/Samaat.Protocols.Serial/QcyDriver.cs`; test packets |
| OpenQCY-Desktop | https://github.com/GiorgioRafael/OpenQCY-Desktop | `ee7e849f2823e164dcf73726bc6ad700a9ce3281` | MIT (Copyright (c) 2026 GiorgioRafael) | `src/Samaat.Protocols.Serial/QcyDriver.cs` (the advert, the N70); test packets |
| baseus-desktop | https://github.com/elaxptr/baseus-desktop | `afa90bd436273d9e75af175b10a7871f35b1fb62` | MIT (Copyright (c) 2026 baseus_rebuild contributors) | `src/Samaat.Protocols.Serial/BaseusDriver.cs`; test packets |
| moondrop-gaia-protocol | https://github.com/Luoning77/moondrop-gaia-protocol | `92843980f31edd4cb119c1e3e6f3bf96efb615bf` | MIT (Copyright (c) 2026 MOONDROP Pudding Protocol contributors) | `src/Samaat.Protocols.Serial/GaiaDriver.cs` (the Pudding's noise command) |
| moondrop-pc | https://github.com/herikk04/moondrop-pc | `4198d9a719d563fa65f6205ef6e7e94b1a67ae4e` | MIT (Copyright (c) 2026 Herik Assis) | `src/Samaat.Protocols.Serial/GaiaDriver.cs` (the EDGE's noise command) |

GalaxyBudsClient is licensed under the GNU General Public License v3 ("GPLv3", no "or later" stated). Its ported code is combined into Samaat under the same licence text as Samaat's own [LICENSE](LICENSE); while that code is in Samaat, the combined program is distributed under GPL-3.0.

OpenSCQ30 is licensed under the GNU General Public License v3 (GPL-3.0). Its ported code is combined into Samaat under the same licence text as Samaat's own [LICENSE](LICENSE); while that code is in Samaat, the combined program is distributed under GPL-3.0.

The same holds for the other projects in the table under GPL-3.0 or GPL-3.0-or-later: QuickBuds, OpenFreebuds, FreeBuddy, PairFree, BudsLink, Earlink, moondrop-control, earfun-tune-pro and jbl-on-mac.

SonyHeadphonesClient is licensed under the MIT License. Its ported code is combined into Samaat, and the MIT licence text below travels with it.

### SonyHeadphonesClient licence (MIT)

```
MIT License

Copyright (c) 2020 Nir Harel, Mor Gal, Sem Visscher, jimzrt, guilhermealbm, and other contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

```

### The other MIT projects

The MIT text above also covers the code ported from these projects, each with its own copyright line:

- SonyBridge: Copyright (c) 2020 Nir Harel, Mor Gal, Sem Visscher, jimzrt, guilhermealbm, and other contributors (it continues SonyHeadphonesClient)
- bosectl: Copyright (c) 2026 Aaron Bockelie
- bose-rfcomm, bose-connect: Copyright (c) 2026 Kaled Corona-Romero
- momentum-control: Copyright (c) 2026 Ariazonaa
- peats: Copyright (c) 2026 hamidriaz1998
- EarFun Panel: Copyright (c) 2026 elamgah
- 1MAS: Copyright (c) 2026 J. Felix Etcetera
- BoatBar: Copyright (c) 2026 Vaibhav Sharma
- technics-az100: Copyright (c) 2026 technics-az100 contributors
- FreePods for Omarchy: Copyright (c) 2026 Abo-Elmakarem Shohoud
- jbl-control: Copyright (c) 2026 Ahmad Elyan
- JBLProtocol4: Copyright (c) 2026 NeoHBz
- qcyx: Copyright (c) 2026 Allan Somensi
- OpenQCY-Desktop: Copyright (c) 2026 GiorgioRafael
- baseus-desktop: Copyright (c) 2026 baseus_rebuild contributors
- moondrop-gaia-protocol: Copyright (c) 2026 MOONDROP Pudding Protocol contributors
- moondrop-pc: Copyright (c) 2026 Herik Assis

The JieLi authentication cipher (above) was ported before this convention and is credited in its own section.

## Libraries inside the apps

The Windows and phone apps are built with these. Those under the MIT licence share the MIT text above, each with its own copyright line.

| Library | What it does | Licence |
|---|---|---|
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | Draws the windows and controls | MIT, Copyright (c) AvaloniaUI OÜ and contributors |
| [.NET](https://github.com/dotnet/runtime) (with .NET for Android on the phone) | Runs the app | MIT, Copyright (c) .NET Foundation and Contributors |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | Connects the screens to the data | MIT, Copyright (c) .NET Foundation and Contributors |
| [SkiaSharp and HarfBuzzSharp](https://github.com/mono/SkiaSharp) | Drawing and text from .NET | MIT, Copyright (c) 2015-2016 Xamarin, Inc., Copyright (c) 2017-2018 Microsoft Corporation |
| [Skia](https://skia.org) | Drawing | BSD 3-Clause, text below |
| [HarfBuzz](https://github.com/harfbuzz/harfbuzz) | Shapes text | Old MIT, text below |
| [ANGLE](https://github.com/google/angle) (Windows) | Drawing with the graphics card | BSD 3-Clause, text below |
| [MicroCom](https://github.com/kekekeks/MicroCom) | Windows interop for Avalonia | MIT, Copyright 2021 Nikita Tsukanov |
| [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) | The icons | MIT, Copyright (c) 2020 Microsoft Corporation |
| [Inter](https://github.com/rsms/inter) | The text typeface | SIL Open Font License 1.1, Copyright (c) 2016 The Inter Project Authors |

### Skia

```
Copyright (c) 2011 Google Inc. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

   * Redistributions of source code must retain the above copyright
notice, this list of conditions and the following disclaimer.
   * Redistributions in binary form must reproduce the above
copyright notice, this list of conditions and the following disclaimer
in the documentation and/or other materials provided with the
distribution.
   * Neither the name of Google Inc. nor the names of its
contributors may be used to endorse or promote products derived from
this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

--------------------------------------------------------------------------------
```

### HarfBuzz

```
Copyright © 2010,2011,2012  Google, Inc.
Copyright © 2012  Mozilla Foundation
Copyright © 2011  Codethink Limited
Copyright © 2008,2010  Nokia Corporation and/or its subsidiary(-ies)
Copyright © 2009  Keith Stribley
Copyright © 2009  Martin Hosken and SIL International
Copyright © 2007  Chris Wilson
Copyright © 2006  Behdad Esfahbod
Copyright © 2005  David Turner
Copyright © 2004,2007,2008,2009,2010  Red Hat, Inc.
Copyright © 1998-2004  David Turner and Werner Lemberg

For full copyright notices consult the individual files in the package.


Permission is hereby granted, without written agreement and without
license or royalty fees, to use, copy, modify, and distribute this
software and its documentation for any purpose, provided that the
above copyright notice and the following two paragraphs appear in
all copies of this software.

IN NO EVENT SHALL THE COPYRIGHT HOLDER BE LIABLE TO ANY PARTY FOR
DIRECT, INDIRECT, SPECIAL, INCIDENTAL, OR CONSEQUENTIAL DAMAGES
ARISING OUT OF THE USE OF THIS SOFTWARE AND ITS DOCUMENTATION, EVEN
IF THE COPYRIGHT HOLDER HAS BEEN ADVISED OF THE POSSIBILITY OF SUCH
DAMAGE.

THE COPYRIGHT HOLDER SPECIFICALLY DISCLAIMS ANY WARRANTIES, INCLUDING,
BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND
FITNESS FOR A PARTICULAR PURPOSE.  THE SOFTWARE PROVIDED HEREUNDER IS
ON AN "AS IS" BASIS, AND THE COPYRIGHT HOLDER HAS NO OBLIGATION TO
PROVIDE MAINTENANCE, SUPPORT, UPDATES, ENHANCEMENTS, OR MODIFICATIONS.
```

### ANGLE

```
Copyright 2018 The ANGLE Project Authors.
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

    Redistributions of source code must retain the above copyright
    notice, this list of conditions and the following disclaimer.

    Redistributions in binary form must reproduce the above
    copyright notice, this list of conditions and the following
    disclaimer in the documentation and/or other materials provided
    with the distribution.

    Neither the name of TransGaming Inc., Google Inc., 3DLabs Inc.
    Ltd., nor the names of their contributors may be used to endorse
    or promote products derived from this software without specific
    prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS
FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE
COPYRIGHT OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT,
INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT
LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN
ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
POSSIBILITY OF SUCH DAMAGE.
```
