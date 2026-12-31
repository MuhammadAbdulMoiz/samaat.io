# Device catalog

One JSON file per model: `devices/<vendor>/<model>.json`. The app and the CLI load every file at startup, except files starting with `_`. See [`_example.json`](_example.json) for the schema.

The catalog decides how a paired device is presented:

| Situation | Result |
|---|---|
| No entry matches | **Generic**: standard Bluetooth and OS information only |
| An entry matches, but its `driver` isn't implemented | **Recognised**: listed features show as "supported by your device, not yet by Samaat" |
| An entry matches and the driver exists | **Full**: the driver provides the features |

Rules:
- Only add **observed** values (device name, SDP service UUIDs from the Info page's "Copy report"). Never guess.
- Set `verified: true` only with hardware evidence, as described in [CONTRIBUTING.md](../CONTRIBUTING.md).

## Matching

Every field given in `match` must agree. The highest score wins: vendor + product ID 100, an advertised service (`serviceUuid`) 50, vendor ID alone 30, name 10, summed.

## Pictures

A model's picture is what people recognise it by, so every model has one (`CataloguePictureTests` checks). The `.shape` file beside it holds the same model in 3D, for turning it on Overview (`SolidTests`).

| Field | What it holds |
|---|---|
| `image` | The whole device: the headset, or the earbuds with their case |
| `images` | `left`, `right` and `case`, shown when each piece reports its own level |
| `colours` | The colours it is sold in: `name`, `swatch` (the dot in "Change look"), and `image` and `images` of its own. The first one has none: it is the model's own `image` |

All of them are Samaat's own drawings, made by [`tools/pictures`](../tools/pictures/README.md); never add a maker's product picture, their terms don't allow it. A model known only by its picture has `"driver": "none"`, no features, and `notes` that say what doesn't work. Its `namePattern` is the name it is sold under, the one exception to "observed values only", since a wrong guess costs nothing but the picture.

## Generic entries (`generic/`)

`generic/fast-pair.json` (any device advertising the Fast Pair Message Stream `df21fe2c-…`), `generic/race.json` (any device advertising Airoha's control service `00000000-0000-0000-0099-aabbccddeeff`) and `generic/jieli.json` (any device with Jieli's vendor ID `0x05D6`) give unknown earbuds a driver by protocol. They carry `"generic": true`, which means:

- **Any matching model entry wins**, whatever its score. A model keeps its own name, pictures and profile.
- **A model with no driver of its own still gets a matching protocol driver.** If its `driver` is `none` or not registered, the best-scoring generic entry whose driver is registered supplies the driver; the model entry keeps the identity. No match stays "Recognised".
- **An unverified model with a driver of its own gets a second try.** When its own driver finds nothing, the matching protocol driver is asked too (`DriverWithFallback`).
- `DeviceProfileDb` **skips them on purpose** (no error): they describe a protocol, not a model, so they have no display name, artwork or notes to show. Loading them as profiles could also tie a name-only model on specificity and take its place.
- The driver decides what is real. The Jieli driver gives nothing without the BLE `AE00` service, and offers noise control or EQ only when the buds list them when read back. The Fast Pair driver gives nothing when the battery is unknown. Either way the device falls back to the Windows battery.

A device with both the Jieli vendor ID and the Fast Pair stream gets the Fast Pair driver: an advertised service outranks a chip vendor's ID. One with both Fast Pair and Airoha's service gets Fast Pair too.

Models: `audionic/paradox-e.json`, `realme/buds-t200-lite.json`, `zero-lifestyle/quantum-zbuds.json`, `microsoft/modern-wireless-headset.json`, `bose/qc-headphones.json`.

`samsung/` holds 13 Galaxy Buds models for the `samsung-spp` driver. Their names and features come from GalaxyBudsClient's model table, not from our own reports, so they bend the "observed values only" rule on purpose: each file says so, and each stays `verified: false` until someone sends a report from real buds ([decision](../docs/decisions/2026-11-06-samsung-galaxy-buds-port.md)).

`soundcore/` holds 43 Soundcore models for the `soundcore-spp` driver. Their names and features come from OpenSCQ30's model list, not from our own reports, so they bend the "observed values only" rule on purpose: each file says so, and each stays `verified: false` until someone sends a report from real hardware ([decision](../docs/decisions/2026-11-06-soundcore-port.md)).

`sony/` holds 25 Sony models for the `sony-mdr` driver. Their names and features come from SonyHeadphonesClient's headset reports and Gadgetbridge's device list (behaviour reference), not from our own reports, so they bend the "observed values only" rule on purpose: each file says so, and each stays `verified: false` until someone sends a report from real hardware ([decision](../docs/decisions/2026-11-06-sony-port.md)).

## Models from other projects

Most entries come from other open source projects, not from our own reports, so they bend the "observed values only" rule on purpose: each file names the project it came from, the model was run on real earbuds there or reported by an owner, and each stays `verified: false` until someone sends us a report ([decision](../docs/decisions/2026-12-30-more-earbuds.md)). Models per folder: `1more` 2, `audionic` 1, `baseus` 4, `boat` 1, `bose` 13, `cambridge-audio` 1, `denon` 1, `earfun` 6, `edifier` 1, `honor` 6, `huawei` 15, `jbl` 7, `microsoft` 1, `moondrop` 4, `nothing` 19, `oneplus` 18, `oppo` 13, `oraimo` 1, `qcy` 8, `realme` 26, `samsung` 13, `sennheiser` 8, `sony` 25, `soundcore` 43, `soundpeats` 10, `technics` 1, `zero-lifestyle` 2. That is 250 in all.

Another 55 are known only by their picture (`"features": []`): AirPods, Pixel Buds, Beats, Jabra, Shokz, more JBL and Xiaomi models, and others. They are there so that a popular pair is recognised too. They don't count as supported.

To add one: a JSON file here, its row in the driver's model table (`OppoModels`, `GaiaModels`, `BoseModel` and so on; a test checks that the two match), and a real packet from it in the tests.
