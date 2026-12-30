// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/Oppzippy/OpenSCQ30 @ e75a68b70de8eaf2cf0ca364e132085a097557c5, lib/src/devices/soundcore/a3028.rs, a3027.rs, a3931.rs, a3951.rs, a3040.rs and lib/src/devices/soundcore/common/device.rs, Copyright (c) 2023-2026 Kyle Scheuing and contributors, GPL-3.0.
// Ported from https://github.com/spizganed/QuickBuds @ 4c593a31a89005b0e9c334776f374cc2390a06bc, core/src/soundcore/models.rs (the field tables it made from OpenSCQ30), Copyright (C) 2026 spizganed, GPL-3.0-or-later.
// Changes: rewritten in C# onto Samaat.Transport (IRfcommChannel) and Samaat.Core features.

using System.Buffers.Binary;
using System.Globalization;
using Samaat.Core.Battery;

namespace Samaat.Protocols.Soundcore;

internal enum SoundcoreBattery
{
    /// <summary>One level and one charging flag (body[0], body[1]).</summary>
    Single,

    /// <summary>Left and right levels and charging flags (body[2..5]).</summary>
    Dual,

    /// <summary>One level, charging not reported (body[0]).</summary>
    LevelOnly,

    /// <summary>Left and right levels, charging not reported (body[2..3]).</summary>
    DualLevel,
}

/// <summary>How a model counts battery steps: <c>raw + Offset</c> out of <c>Max</c>.</summary>
internal readonly record struct SoundcoreScale(int Max, int Offset)
{
    public int Percent(int raw) => Math.Clamp((raw + Offset) * 100 / Max, 0, 100);
}

/// <summary>
/// How long a model's group of sound mode bytes is and what a change has to put into it besides the mode in byte 0:
/// the mode again at <paramref name="Mirror"/>, or a value that never changes at <paramref name="FixedAt"/>. The
/// Liberty 4 Pro (<paramref name="Slider"/>) keeps the mode's strength on one scale in byte 1: 5 is the lightest noise
/// cancelling, 6 neither, 7 the lightest transparency.
/// </summary>
internal sealed record SoundcoreModeGroup(int Length, int? Mirror = null, int? FixedAt = null, byte Fixed = 0, bool Slider = false)
{
    public byte[] With(byte mode, ReadOnlySpan<byte> last)
    {
        var group = last[..Length].ToArray();
        if (Slider && group[0] != mode)
        {
            group[1] = mode switch { 0 => 5, 1 => 7, _ => 6 };
        }

        group[0] = mode;
        if (Mirror is { } mirror)
        {
            group[mirror] = mode;
        }

        if (FixedAt is { } at)
        {
            group[at] = Fixed;
        }

        return group;
    }
}

/// <summary>What differs between Soundcore models. Offsets index the body of the 01 01 state message.</summary>
internal sealed record SoundcoreModel(SoundcoreBattery Battery, int? EqOffset, int? SoundModesOffset)
{
    public SoundcoreScale Scale { get; init; } = new(5, 0);

    /// <summary>The charging case's level, on models whose state carries it.</summary>
    public int? CaseOffset { get; init; }

    public SoundcoreScale CaseScale { get; init; } = new(5, 0);

    /// <summary>
    /// The group of bytes that is sent back, with only the noise mode in it changed, to change the mode. Null where the
    /// mode is only shown.
    /// </summary>
    public SoundcoreModeGroup? ModeGroup { get; init; }

    /// <summary>Liberty 4 only: a gap before the sound modes, as long as the byte here minus 18, moves them and the case level.</summary>
    public int? GapOffset { get; init; }

    public bool IsDual => Battery is SoundcoreBattery.Dual or SoundcoreBattery.DualLevel;

    public bool ReportsCharging => Battery is SoundcoreBattery.Single or SoundcoreBattery.Dual;

    /// <summary>The shortest state body that holds every field this model reads, leaving out the gap.</summary>
    public int MinStateLength => new[]
    {
        Battery switch { SoundcoreBattery.Single => 2, SoundcoreBattery.Dual => 6, SoundcoreBattery.DualLevel => 4, _ => 1 },
        EqOffset + 2 ?? 0,
        SoundModesOffset + (ModeGroup?.Length ?? SoundcoreSoundModes.Length) ?? 0,
        CaseOffset + 1 ?? 0,
        GapOffset + 1 ?? 0,
    }.Max();
}

/// <summary>The model table, keyed by device catalog entry id (devices/soundcore).</summary>
internal static class SoundcoreModels
{
    // The noise mode is null where upstream has no recorded state to check its offset against, and the EQ preset where
    // the model has its own preset list. The Liberty 4 has no mode group: upstream took its command from the maker's app.
    private static readonly Dictionary<string, SoundcoreModel> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["soundcore.a20i"] = new(SoundcoreBattery.Dual, 32, null),
        ["soundcore.aeroclip"] = new(SoundcoreBattery.DualLevel, 50, null) { Scale = new(10, 1), CaseOffset = 35, CaseScale = new(10, 1) },
        ["soundcore.c30i"] = new(SoundcoreBattery.DualLevel, null, null) { CaseOffset = 35 },
        ["soundcore.c50i"] = new(SoundcoreBattery.DualLevel, null, null) { Scale = new(10, 1) },
        ["soundcore.liberty-2-pro"] = new(SoundcoreBattery.Dual, 6, null),
        ["soundcore.liberty-2-pro-plus"] = new(SoundcoreBattery.Dual, 6, null),
        ["soundcore.liberty-3-pro"] = new(SoundcoreBattery.Dual, 32, 121) { CaseOffset = 130, ModeGroup = new(6) },
        ["soundcore.liberty-4"] = new(SoundcoreBattery.Dual, 32, 121) { CaseOffset = 136, GapOffset = 103 },
        ["soundcore.liberty-4-nc"] = new(SoundcoreBattery.Dual, 37, 126) { CaseOffset = 139, ModeGroup = new(7) },
        ["soundcore.liberty-4-pro"] = new(SoundcoreBattery.Dual, 44, 125) { Scale = new(100, 0), CaseOffset = 37, CaseScale = new(10, 1), ModeGroup = new(4, Slider: true) },
        ["soundcore.liberty-5"] = new(SoundcoreBattery.Dual, 38, 119) { Scale = new(10, 1), CaseOffset = 37, CaseScale = new(10, 1), ModeGroup = new(7) },
        ["soundcore.liberty-air-2-pro"] = new(SoundcoreBattery.Dual, 6, null),
        ["soundcore.life-2-neo"] = new(SoundcoreBattery.Single, 2, null),
        ["soundcore.life-a2-nc"] = new(SoundcoreBattery.Dual, 6, null),
        ["soundcore.life-dot-2-nc"] = new(SoundcoreBattery.Dual, 6, null),
        ["soundcore.life-dot-2s"] = new(SoundcoreBattery.Dual, 6, null),
        ["soundcore.life-note-3"] = new(SoundcoreBattery.Dual, 32, null),
        ["soundcore.life-note-3s"] = new(SoundcoreBattery.Dual, 32, null),
        ["soundcore.life-p2-mini"] = new(SoundcoreBattery.Dual, 32, null),
        ["soundcore.life-p3"] = new(SoundcoreBattery.Dual, 32, null),
        ["soundcore.life-q30"] = new(SoundcoreBattery.Single, 2, 35) { ModeGroup = new(4) },
        ["soundcore.life-q35"] = new(SoundcoreBattery.Single, 2, 35) { ModeGroup = new(4) },
        ["soundcore.life-tune"] = new(SoundcoreBattery.Single, 2, 35) { ModeGroup = new(4) },
        ["soundcore.life-tune-pro"] = new(SoundcoreBattery.Single, 2, 35) { ModeGroup = new(4) },
        ["soundcore.p20i"] = new(SoundcoreBattery.Dual, 32, null),
        ["soundcore.p25i"] = new(SoundcoreBattery.Dual, 32, null),
        ["soundcore.p30i"] = new(SoundcoreBattery.Dual, 32, 64) { Scale = new(10, 0), ModeGroup = new(7, Mirror: 2) },
        ["soundcore.p31i"] = new(SoundcoreBattery.Dual, 38, 119) { Scale = new(10, 1), CaseOffset = 37, CaseScale = new(10, 1), ModeGroup = new(8, FixedAt: 5) },
        ["soundcore.p40i"] = new(SoundcoreBattery.Dual, 38, 119) { CaseOffset = 37, ModeGroup = new(7) },
        ["soundcore.q11i"] = new(SoundcoreBattery.Single, 23, null) { Scale = new(10, 1) },
        ["soundcore.q20i"] = new(SoundcoreBattery.Single, 23, 35) { ModeGroup = new(4) },
        ["soundcore.r50i"] = new(SoundcoreBattery.Dual, 32, null),
        ["soundcore.r50i-nc"] = new(SoundcoreBattery.Dual, 32, 64) { Scale = new(10, 0), ModeGroup = new(7, Mirror: 2) },
        ["soundcore.r60i-nc"] = new(SoundcoreBattery.Dual, 38, 119) { Scale = new(10, 1), CaseOffset = 37, CaseScale = new(10, 1), ModeGroup = new(8, FixedAt: 5) },
        ["soundcore.sleep-a30"] = new(SoundcoreBattery.DualLevel, null, null) { Scale = new(10, 1) },
        ["soundcore.space-2"] = new(SoundcoreBattery.Single, 23, 71) { Scale = new(10, 1), ModeGroup = new(6) },
        ["soundcore.space-a40"] = new(SoundcoreBattery.Dual, 32, 117) { CaseOffset = 124, CaseScale = new(10, 0), ModeGroup = new(6) },
        ["soundcore.space-one"] = new(SoundcoreBattery.LevelOnly, 23, 69) { ModeGroup = new(6, Mirror: 2) },
        ["soundcore.space-one-pro"] = new(SoundcoreBattery.Single, 23, 69) { Scale = new(10, 1), ModeGroup = new(6, FixedAt: 2, Fixed: 1) },
        ["soundcore.space-q45"] = new(SoundcoreBattery.LevelOnly, null, 49) { ModeGroup = new(6) },
        ["soundcore.sport-x20"] = new(SoundcoreBattery.Dual, 38, 117) { CaseOffset = 37, ModeGroup = new(6, FixedAt: 5, Fixed: 0xFF) },
        ["soundcore.v20i"] = new(SoundcoreBattery.DualLevel, null, null) { Scale = new(10, 1) },
        ["soundcore.vortex"] = new(SoundcoreBattery.Dual, 6, null),
    };

    public static IReadOnlyCollection<string> Ids => Table.Keys;

    public static bool TryGet(string entryId, out SoundcoreModel model) => Table.TryGetValue(entryId, out model!);
}

/// <summary>Picks the RFCOMM service: Soundcore's vendor UUID family if the device lists one, else plain SPP.</summary>
internal static class SoundcoreService
{
    private static readonly Guid Spp = Guid.Parse("00001101-0000-1000-8000-00805f9b34fb");
    private static readonly UInt128 LowBits = 0xFFFFF;
    private static readonly UInt128 Base = UInt128.Parse("0cf12d31fac34553bd80d6832e700000", NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    public static Guid Pick(IReadOnlySet<Guid> advertised) =>
        advertised.Where(IsSoundcore).OrderBy(g => g.ToString("D"), StringComparer.Ordinal).Cast<Guid?>().FirstOrDefault() ?? Spp;

    private static bool IsSoundcore(Guid uuid) =>
        (BinaryPrimitives.ReadUInt128BigEndian(uuid.ToByteArray(bigEndian: true)) & ~LowBits) == (Base & ~LowBits);
}

/// <summary>The sound-mode bytes: ambient (0 noise cancelling, 1 transparency, 2 normal), then three or more for the kinds and strengths of each, which differ by model.</summary>
internal readonly record struct SoundcoreSoundModes(byte Ambient, byte[] All)
{
    /// <summary>What every model has at least.</summary>
    public const int Length = 4;

    public static SoundcoreSoundModes From(ReadOnlySpan<byte> body, SoundcoreModel model)
    {
        var all = body[..(model.ModeGroup?.Length ?? Length)].ToArray();
        return new(all[0], all);
    }
}

/// <summary>
/// The 01 01 state body, as far as Samaat reads it. <see cref="Level"/> is the raw level in the model's own steps (left
/// for dual models); the EQ, sound modes and case level are null when the model has none.
/// </summary>
internal sealed record SoundcoreState(
    int Level,
    int? RightLevel,
    ChargingState Charging,
    ChargingState RightCharging,
    int? EqRaw,
    SoundcoreSoundModes? Modes,
    int? CaseLevel = null)
{
    public static SoundcoreState? TryParse(SoundcoreModel model, SoundcoreMessage message)
    {
        if (message is not { C0: 0x01, C1: 0x01 })
        {
            return null;
        }

        var body = message.Body;
        if (body.Length < model.MinStateLength)
        {
            return null;
        }

        var gap = model.GapOffset is { } gapAt ? Math.Max(body[gapAt] - 18, 0) : 0;
        if (body.Length < model.MinStateLength + gap)
        {
            return null;
        }

        int? eq = model.EqOffset is { } eqAt ? BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(eqAt)) : null;
        SoundcoreSoundModes? modes = model.SoundModesOffset is { } modesAt ? SoundcoreSoundModes.From(body.AsSpan(modesAt + gap), model) : null;
        int? caseLevel = model.CaseOffset is { } caseAt ? body[caseAt + gap] : null;

        return model.Battery switch
        {
            SoundcoreBattery.Single => new(body[0], null, ChargingOf(body[1]), ChargingState.Unknown, eq, modes, caseLevel),
            SoundcoreBattery.Dual => new(body[2], body[3], ChargingOf(body[4]), ChargingOf(body[5]), eq, modes, caseLevel),
            SoundcoreBattery.DualLevel => new(body[2], body[3], ChargingState.Unknown, ChargingState.Unknown, eq, modes, caseLevel),
            _ => new(body[0], null, ChargingState.Unknown, ChargingState.Unknown, eq, modes, caseLevel),
        };
    }

    public static ChargingState ChargingOf(byte raw) => raw switch
    {
        1 => ChargingState.Charging,
        0 => ChargingState.NotCharging,
        _ => ChargingState.Unknown,
    };
}
