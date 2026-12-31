// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/aaronsb/bosectl @ 67386bff61e3810c4af703215a4c2761bc62aaf0, python/pybmap/devices, Copyright (c) 2026 Aaron Bockelie, MIT.
// Ported from https://github.com/kaledcorona/bose-rfcomm @ bb97860f14a3a70fdaf6864d80753c99ca7e3665, docs/PROTOCOL.md (which model answers on which channel), Copyright (c) 2026 Kaled Corona-Romero, MIT (its documents: CC BY 4.0).
// Changes: rewritten in C#; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Bose;

/// <summary>Where a model keeps its noise mode. Each is a different block and function, and a model refuses the others.</summary>
internal enum BoseNoise
{
    None,

    /// <summary><c>1F 03</c>, the audio mode's index: 0 Quiet, 1 Aware, and models' or users' own modes after that.</summary>
    AudioMode,

    /// <summary><c>01 05</c>, <c>[steps, step, flags]</c>: bit 0 of the flags is noise cancelling on, step 0 the most cancelling, the last step lets all sound in.</summary>
    Level,

    /// <summary><c>01 06</c>: 0 off, 1 high, 2 wind, 3 low.</summary>
    Strength,
}

/// <summary>
/// What one model needs. BMAP sits on a numbered channel that differs by model and that no service record names, so
/// the channels are tried in order. <paramref name="Greeting"/>: the model says nothing until it was asked <c>00 01</c>.
/// <paramref name="ReadOnly"/>: its noise mode was recorded, but nobody has published changing it.
/// </summary>
internal sealed record BoseModel(byte[] Channels, BoseNoise Noise, bool Greeting = false, bool ReadOnly = false)
{
    // Where each model answered: bosectl's device files and hardware reports, and bose-rfcomm's docs/PROTOCOL.md.
    private static readonly byte[] Older = [8, 9];
    private static readonly byte[] Newer = [2, 1, 8];

    public static readonly IReadOnlyDictionary<string, BoseModel> ByEntry = new Dictionary<string, BoseModel>(StringComparer.Ordinal)
    {
        ["bose.qc-headphones"] = new(Older, BoseNoise.AudioMode),
        ["bose.qc35"] = new(Older, BoseNoise.Strength, Greeting: true),
        ["bose.qc35-ii"] = new(Older, BoseNoise.Strength, Greeting: true),
        ["bose.nc-700"] = new(Older, BoseNoise.Level),
        ["bose.qc45"] = new(Older, BoseNoise.AudioMode),
        ["bose.qc-headphones-2"] = new(Newer, BoseNoise.AudioMode),
        ["bose.qc-ultra-headphones"] = new(Newer, BoseNoise.AudioMode, ReadOnly: true),
        ["bose.qc-ultra-headphones-2"] = new(Newer, BoseNoise.AudioMode),
        ["bose.qc-earbuds"] = new(Older, BoseNoise.AudioMode),
        ["bose.qc-earbuds-2"] = new(Newer, BoseNoise.AudioMode, ReadOnly: true),
        ["bose.qc-ultra-earbuds-2"] = new(Newer, BoseNoise.AudioMode),
        ["bose.sport-earbuds"] = new(Older, BoseNoise.None),
        ["bose.ultra-open-earbuds"] = new(Newer, BoseNoise.None),
    };

    public IReadOnlyList<NoiseMode> NoiseModes { get; } = Noise switch
    {
        BoseNoise.AudioMode => [NoiseMode.NoiseCancelling, NoiseMode.Transparency],
        BoseNoise.Level => [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency],
        BoseNoise.Strength => [NoiseMode.Off, NoiseMode.NoiseCancelling],
        _ => [],
    };
}

/// <summary>What the packets Samaat asks for say.</summary>
internal static class BmapStatus
{
    public static readonly byte[] AskGreeting = BmapFrame.Get(0x00, 0x01);
    public static readonly byte[] AskBattery = BmapFrame.Get(0x02, 0x02);
    public static readonly byte[] AskAudioMode = BmapFrame.Get(0x1F, 0x03);
    public static readonly byte[] AskLevel = BmapFrame.Get(0x01, 0x05);
    public static readonly byte[] AskStrength = BmapFrame.Get(0x01, 0x06);

    /// <summary>
    /// One level alone, or four bytes per part: <c>[level, two bytes nobody has explained, part]</c>, where part 0 is a headset,
    /// 1 the right bud, 2 the left, 3 the case and 4 both buds together, which the two sides already say.
    /// </summary>
    public static IReadOnlyList<BatteryReading> Battery(byte[] payload, DateTimeOffset now)
    {
        if (payload is [var only])
        {
            return only <= 100 ? [new(BatteryComponent.Combined, only, now)] : [];
        }

        var parts = payload.Length % 4 == 0 ? payload.Chunk(4).ToList() : [];
        if (parts.Any(p => p[3] is 1 or 2))
        {
            return parts.Where(p => p[3] is >= 1 and <= 3).Select(p => Part(PartOf(p[3]), p[0], now)).ToList();
        }

        // No known model sends part 4 alone, but its level would still be the earbuds' level.
        return parts.Where(p => p[3] is 0 or 4 && p[0] <= 100).Take(1).Select(p => new BatteryReading(BatteryComponent.Combined, p[0], now)).ToList();
    }

    public static NoiseMode? AudioMode(byte index) => index switch
    {
        0 => NoiseMode.NoiseCancelling,
        1 => NoiseMode.Transparency,
        _ => null,
    };

    /// <summary>The mode a level stands for. Every audio mode has one too, so this also names the modes a user made.</summary>
    public static NoiseMode? Level(byte[] payload, bool hasSwitch) => payload switch
    {
        [_, _, var flags, ..] when hasSwitch && (flags & 1) == 0 => NoiseMode.Off,
        [var steps, var step, _, ..] when steps > 1 && step < steps => step == steps - 1 ? NoiseMode.Transparency : NoiseMode.NoiseCancelling,
        _ => null,
    };

    public static NoiseMode? Strength(byte value) => value switch
    {
        0 => NoiseMode.Off,
        1 or 2 or 3 => NoiseMode.NoiseCancelling,
        _ => null,
    };

    private static BatteryComponent PartOf(byte part) => part switch
    {
        1 => BatteryComponent.Right,
        2 => BatteryComponent.Left,
        _ => BatteryComponent.Case,
    };

    private static BatteryReading Part(BatteryComponent part, byte level, DateTimeOffset now) =>
        level <= 100
            ? new(part, level, now)
            : new(part, null, now, ChargingState.Unknown, part == BatteryComponent.Case ? BudStatus.Unknown : BudStatus.Disconnected);
}
