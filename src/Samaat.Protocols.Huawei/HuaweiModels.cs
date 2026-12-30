// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/melianmiko/OpenFreebuds @ d362277b14e5be3cebcf654e2d97cd1855717f55, openfreebuds/driver/constants.py and driver/huawei/driver/per_model/*.py, Copyright (c) melianmiko and contributors, GPL-3.0.
// Changes: rewritten in C#; only what Samaat needs for the battery and the noise mode.

namespace Samaat.Protocols.Huawei;

/// <summary>Which strength goes with a change of the noise mode.</summary>
internal enum HuaweiStrength
{
    /// <summary>0 for off and FF, "as it was", for the others.</summary>
    Keep,

    /// <summary>The last noise cancelling strength for every mode: HONOR Earbuds 3 Pro would store FF as it is.</summary>
    Last,

    /// <summary>0 for off, the last strength for noise cancelling, FF for transparency: HONOR Earbuds X10 Pro.</summary>
    LastForCancelling,
}

/// <summary>What differs between models: a neckband has one level (<see cref="Single"/>), some have no noise mode, and the RFCOMM channel is 1 or 16.</summary>
internal sealed record HuaweiModel(bool Single, bool HasNoiseMode, byte Channel, HuaweiStrength Strength = HuaweiStrength.Keep);

/// <summary>The model table, keyed by device catalog entry id. FreeBuds Pro, Pro 2, Pro 3 and Studio are left out: upstream lists them as untested.</summary>
internal static class HuaweiModels
{
    private static readonly Dictionary<string, HuaweiModel> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["huawei.freebuds-3"] = new(false, false, 1),
        ["huawei.freebuds-4i"] = new(false, true, 16),
        ["huawei.freebuds-5i"] = new(false, true, 16),
        ["huawei.freebuds-6i"] = new(false, true, 1),
        ["huawei.freebuds-7"] = new(false, true, 1),
        ["huawei.freebuds-7i"] = new(false, true, 1),
        ["huawei.freebuds-pro-4"] = new(false, true, 1),
        ["huawei.freebuds-pro-5"] = new(false, true, 1),
        ["huawei.freebuds-se"] = new(false, false, 16),
        ["huawei.freebuds-se-2"] = new(false, false, 1),
        ["huawei.freebuds-se-4-anc"] = new(false, true, 1),
        ["huawei.freeclip"] = new(false, false, 1),
        ["huawei.freeclip-2"] = new(false, false, 1),
        ["huawei.freelace-pro"] = new(true, true, 16),
        ["huawei.freelace-pro-2"] = new(true, true, 1),
        ["honor.earbuds-2"] = new(false, true, 16),
        ["honor.earbuds-2-se"] = new(false, true, 16),
        ["honor.earbuds-2-lite"] = new(false, true, 16),
        ["honor.earbuds-3-pro"] = new(false, true, 16, HuaweiStrength.Last),
        ["honor.earbuds-s2"] = new(false, true, 1),
        ["honor.earbuds-x10-pro"] = new(false, true, 1, HuaweiStrength.LastForCancelling),
    };

    public static IReadOnlyCollection<string> Ids => Table.Keys;

    public static bool TryGet(string entryId, out HuaweiModel model) => Table.TryGetValue(entryId, out model!);
}
