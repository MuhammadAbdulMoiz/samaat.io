// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/spizganed/QuickBuds @ 4c593a31a89005b0e9c334776f374cc2390a06bc, docs/MODELS.md (the models their owners confirmed) and docs/OPPO-PROTOCOL.md section 14, Copyright (C) 2026 spizganed, GPL-3.0-or-later.
// Changes: rewritten in C#; only what Samaat needs to read the battery and the noise mode.

namespace Samaat.Protocols.Oppo;

/// <summary>What differs between models: a neckband has one level (<see cref="Single"/>), and the noise mode's bits depend on the family.</summary>
internal sealed record OppoModel(bool Single, OppoNoiseBits Noise);

/// <summary>
/// The model table, keyed by device catalog entry id. Models with noise cancelling whose bits aren't the captured ones,
/// or that nobody confirmed, have <see cref="OppoNoiseBits.None"/>: they show the battery only.
/// </summary>
internal static class OppoModels
{
    private static readonly Dictionary<string, OppoModel> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["oneplus.buds-3"] = new(false, OppoNoiseBits.OnePlus),
        ["oneplus.buds-4"] = new(false, OppoNoiseBits.OnePlusAdaptive),
        ["oneplus.buds-ace"] = new(false, OppoNoiseBits.None),
        ["oneplus.buds-clip"] = new(false, OppoNoiseBits.None),
        ["oneplus.buds-pro-2"] = new(false, OppoNoiseBits.OnePlus),
        ["oneplus.buds-pro-4"] = new(false, OppoNoiseBits.OnePlusAdaptive),
        ["oneplus.buds-pro-2r"] = new(false, OppoNoiseBits.None),
        ["oneplus.buds-pro-3"] = new(false, OppoNoiseBits.OnePlus),
        ["oneplus.buds-z2"] = new(false, OppoNoiseBits.None),
        ["oneplus.bulletswireless-z2-anc"] = new(true, OppoNoiseBits.None),
        ["oneplus.bullets-wireless-z3"] = new(true, OppoNoiseBits.None),
        ["oneplus.nord-buds-2"] = new(false, OppoNoiseBits.None),
        ["oneplus.nord-buds-2r"] = new(false, OppoNoiseBits.None),
        ["oneplus.nord-buds-3"] = new(false, OppoNoiseBits.None),
        ["oneplus.nord-buds-3-pro"] = new(false, OppoNoiseBits.OnePlus),
        ["oneplus.nord-buds-3r"] = new(false, OppoNoiseBits.None),
        ["oneplus.nord-buds-4"] = new(false, OppoNoiseBits.OnePlus),
        ["oneplus.nord-buds-4-pro"] = new(false, OppoNoiseBits.OnePlus),
        ["oppo.enco-air2-pro"] = new(false, OppoNoiseBits.None),
        ["oppo.enco-air3i"] = new(false, OppoNoiseBits.None),
        ["oppo.enco-air3-pro"] = new(false, OppoNoiseBits.OnePlus),
        ["oppo.enco-air5"] = new(false, OppoNoiseBits.OnePlus),
        ["oppo.enco-air5-pro"] = new(false, OppoNoiseBits.OnePlus),
        ["oppo.enco-buds"] = new(false, OppoNoiseBits.None),
        ["oppo.enco-buds2"] = new(false, OppoNoiseBits.None),
        ["oppo.enco-buds2-pro"] = new(false, OppoNoiseBits.None),
        ["oppo.enco-buds3-pro"] = new(false, OppoNoiseBits.None),
        ["oppo.enco-free2"] = new(false, OppoNoiseBits.None),
        ["oppo.enco-free3"] = new(false, OppoNoiseBits.OnePlus),
        ["oppo.enco-x4"] = new(false, OppoNoiseBits.OnePlusAdaptive),
        ["oppo.enco-x"] = new(false, OppoNoiseBits.None),
        ["realme.buds-air-3"] = new(false, OppoNoiseBits.None),
        ["realme.buds-air-3-neo"] = new(false, OppoNoiseBits.None),
        ["realme.buds-air-3s"] = new(false, OppoNoiseBits.None),
        ["realme.buds-air-5"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-air-5-pro"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-air6"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-air6-pro"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-air7"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-air7-pro"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-air8"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-air8-pro"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-air-pro"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-clip"] = new(false, OppoNoiseBits.None),
        ["realme.buds-q2s"] = new(false, OppoNoiseBits.None),
        ["realme.buds-t01"] = new(false, OppoNoiseBits.None),
        ["realme.buds-t100"] = new(false, OppoNoiseBits.None),
        ["realme.buds-t110"] = new(false, OppoNoiseBits.None),
        ["realme.buds-t200"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-t200x"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-t300"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-t310"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-t500"] = new(false, OppoNoiseBits.None),
        ["realme.buds-t500-pro"] = new(false, OppoNoiseBits.Realme),
        ["realme.buds-wireless-3"] = new(true, OppoNoiseBits.Realme),
        ["realme.buds-wireless-5-anc"] = new(true, OppoNoiseBits.Realme),
    };

    public static IReadOnlyCollection<string> Ids => Table.Keys;

    public static bool TryGet(string entryId, out OppoModel model) => Table.TryGetValue(entryId, out model!);
}
