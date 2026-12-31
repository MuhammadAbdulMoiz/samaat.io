// SPDX-License-Identifier: GPL-3.0-or-later
// Written for Samaat from docs/protocols/sony.md (clean-room: behaviour learned from Gadgetbridge, no code copied).

namespace Samaat.Protocols.Sony;

internal enum SonyBatteryKind
{
    /// <summary>One battery (<c>t</c> 0).</summary>
    Headset,

    /// <summary>Left and right buds (<c>t</c> 1) and the case (<c>t</c> 2).</summary>
    BudsAndCase,

    /// <summary>Left and right buds; the case reports nothing.</summary>
    Buds,
}

/// <summary>
/// What differs between Sony models: which battery is asked for, whether the noise mode is, and for protocol v2 the
/// service to try first, the number the buds' battery goes by and the noise message types to try.
/// <paramref name="Switches"/>: SonyBridge, which the command comes from, names the model as one it works on.
/// </summary>
internal sealed record SonyModel(SonyBatteryKind Battery, bool Noise, bool IsV2 = false, byte BudsType = 0x09, byte[]? NoiseTypes = null, bool Switches = false)
{
    public static readonly byte[] UsualNoiseTypes = [0x17, 0x15];

    /// <summary>The WH-1000XM6 answers 17 with zeros; 19 carries its state.</summary>
    public static readonly byte[] NewestNoiseTypes = [0x19, 0x17];
}

/// <summary>The model table, keyed by device catalog entry id (devices/sony).</summary>
internal static class SonyModels
{
    private static readonly Dictionary<string, SonyModel> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sony.wh-1000xm3"] = new(SonyBatteryKind.Headset, true, Switches: true),
        ["sony.wh-1000xm4"] = new(SonyBatteryKind.Headset, true, Switches: true),
        ["sony.wf-1000xm3"] = new(SonyBatteryKind.BudsAndCase, true),
        ["sony.mdr-xb950bt"] = new(SonyBatteryKind.Headset, false),
        ["sony.wh-1000xm2"] = new(SonyBatteryKind.Headset, true, Switches: true),
        ["sony.wh-xb900n"] = new(SonyBatteryKind.Headset, true, Switches: true),
        ["sony.wf-sp800n"] = new(SonyBatteryKind.BudsAndCase, true),
        ["sony.wi-sp600n"] = new(SonyBatteryKind.Headset, true),
        ["sony.wi-c100"] = new(SonyBatteryKind.Headset, false, IsV2: true),
        ["sony.wh-1000xm5"] = new(SonyBatteryKind.Headset, true, IsV2: true, Switches: true),
        ["sony.wh-1000xm6"] = new(SonyBatteryKind.Headset, true, IsV2: true, NoiseTypes: SonyModel.NewestNoiseTypes),
        ["sony.wh-ch520"] = new(SonyBatteryKind.Headset, false, IsV2: true),
        ["sony.wh-ch720n"] = new(SonyBatteryKind.Headset, true, IsV2: true, Switches: true),
        ["sony.wh-xb910n"] = new(SonyBatteryKind.Headset, true, IsV2: true, Switches: true),
        ["sony.ult-wear"] = new(SonyBatteryKind.Headset, true, IsV2: true, Switches: true),
        ["sony.wf-1000xm4"] = new(SonyBatteryKind.BudsAndCase, true, IsV2: true, Switches: true),
        ["sony.wf-1000xm5"] = new(SonyBatteryKind.BudsAndCase, true, IsV2: true, Switches: true),
        ["sony.wf-1000xm6"] = new(SonyBatteryKind.BudsAndCase, true, IsV2: true, NoiseTypes: SonyModel.NewestNoiseTypes),
        ["sony.wf-c500"] = new(SonyBatteryKind.Buds, false, IsV2: true, BudsType: 0x01),
        ["sony.wf-c510"] = new(SonyBatteryKind.BudsAndCase, false, IsV2: true, BudsType: 0x01),
        ["sony.wf-c700n"] = new(SonyBatteryKind.BudsAndCase, true, IsV2: true, BudsType: 0x01, Switches: true),
        ["sony.wf-c710n"] = new(SonyBatteryKind.BudsAndCase, true, IsV2: true, BudsType: 0x01),
        ["sony.linkbuds"] = new(SonyBatteryKind.BudsAndCase, false, IsV2: true),
        ["sony.linkbuds-s"] = new(SonyBatteryKind.BudsAndCase, true, IsV2: true, Switches: true),
        ["sony.linkbuds-fit"] = new(SonyBatteryKind.BudsAndCase, true, IsV2: true, NoiseTypes: SonyModel.NewestNoiseTypes),
    };

    public static IReadOnlyCollection<string> Ids => Table.Keys;

    public static bool TryGet(string entryId, out SonyModel model) => Table.TryGetValue(entryId, out model!);
}
