// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/Ariazonaa/momentum-control @ d838ebb66ebb1d065144b4d1fb346e27906653a8, src/Momentum4.Protocol (Catalog/CommandCatalog.cs, Features/BatteryCodec.cs, Features/AncCodec.cs), Copyright (c) 2026 Ariazonaa, MIT.
// Ported from https://github.com/maniacx/BudsLink @ 663e7d1428be3d7daaa96fd602c6c38a269cc2eb, src/lib/devices/senhBuds and src/lib/devices/cambridgeBuds, Copyright (c) maniacx and contributors, GPL-3.0.
// Ported from https://github.com/wasiulhaque/earlink-earfun-earbuds-controller @ d6da038b4d3fedc51e60efb7a97ee7f6c9f62056, src/protocol.rs, Copyright (c) wasiulhaque and contributors, GPL-3.0-or-later.
// Ported from https://github.com/hamidriaz1998/peats @ 1b57194fe00763497837ed62b3f3076b0f0e8f0b, proto.go, Copyright (c) 2026 hamidriaz1998, MIT.
// Ported from https://github.com/FEAKEuser/moondrop-control @ 176bca6818ef681df43a0a84a20d6887a041d9ee, docs/PROTOCOL.md and src/deviceprofile.cpp, Copyright (c) FEAKEuser and contributors, GPL-3.0.
// Ported from https://github.com/Luoning77/moondrop-gaia-protocol @ 92843980f31edd4cb119c1e3e6f3bf96efb615bf, docs/PROTOCOL.md (the Pudding's noise values it recorded), Copyright (c) 2026 MOONDROP Pudding Protocol contributors, MIT.
// Ported from https://github.com/herikk04/moondrop-pc @ 4198d9a719d563fa65f6205ef6e7e94b1a67ae4e, analise/PROTOCOLO_SPACE_TRAVEL_2_GAIA.md (the noise command it tried on a Space Travel 2), Copyright (c) 2026 Herik Assis, MIT.
// Changes: rewritten in C# as tables of questions; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Serial;

/// <summary>
/// Headphones and earbuds that use Qualcomm's GAIA frame: Sennheiser, EarFun, SOUNDPEATS, MOONDROP and Cambridge Audio.
/// The frame is the same, the commands are each brand's own.
/// </summary>
public sealed class GaiaDriver : SerialDriver<GaiaMessage>
{
    public const string DriverId = "gaia";

    public override string Id => DriverId;

    public override string DisplayName => "GAIA";

    private protected override SerialPlan<GaiaMessage>? PlanFor(string entryId) => GaiaModels.TryGet(entryId, out var plan) ? plan() : null;
}

/// <summary>The model table, keyed by device catalog entry id. Each value makes a new plan, because a plan belongs to one link.</summary>
internal static class GaiaModels
{
    private const ushort Sennheiser = 0x0495;
    private const ushort QualcommOld = 0x000A;
    private const ushort Qualcomm = 0x001D;
    private const ushort Cambridge = 0x0B9E;

    private static readonly Guid SennheiserService = Guid.Parse("a2129ff3-081b-4c45-8afe-469d9c4842ec");
    private static readonly Guid SerialPort = SerialDriver<GaiaMessage>.SerialPort;
    private static readonly BatteryComponent[] BudsAndCase = [BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case];

    private static readonly Dictionary<string, Func<SerialPlan<GaiaMessage>>> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cambridge-audio.melomania-a100"] = () => CambridgePlan(),
        ["denon.perl-pro"] = () => DenonPlan(),
        ["earfun.air-pro-4"] = () => EarFun(),
        ["earfun.air-pro-4-plus"] = () => EarFun(),
        ["earfun.air-s"] = () => EarFun(hasCase: false),
        ["earfun.free-pro-3"] = () => EarFun(),
        ["moondrop.edge"] = () => Moondrop(4, 0),
        ["moondrop.pill"] = () => QualcommPlan([1, 2]),
        ["moondrop.pudding"] = () => MoondropAdaptive(),
        ["moondrop.space-travel-2"] = () => Moondrop(3, 1, 2),
        ["sennheiser.accentum"] = () => SennheiserPlan(buds: false, noise: false),
        ["sennheiser.accentum-plus"] = () => SennheiserPlan(buds: false, noise: false),
        ["sennheiser.accentum-true-wireless"] = () => SennheiserPlan(buds: true, noise: false),
        ["sennheiser.hdb-630"] = () => SennheiserPlan(buds: false, noise: true),
        ["sennheiser.momentum-4"] = () => SennheiserPlan(buds: false, noise: true),

        // Read only: the project that has one lets nobody write to it on firmware it hasn't tried.
        ["sennheiser.momentum-5"] = () => SennheiserPlan(buds: false, noise: true) with { SetNoise = null },
        ["sennheiser.momentum-true-wireless-3"] = () => SennheiserPlan(buds: true, noise: false),
        ["sennheiser.momentum-true-wireless-4"] = () => SennheiserPlan(buds: true, noise: false),
        ["soundpeats.air4-pro"] = () => Soundpeats(noise: true),
        ["soundpeats.air5"] = () => Soundpeats(noise: true),
        ["soundpeats.air5-pro-plus"] = () => Soundpeats(noise: true),
        ["soundpeats.aura-nebula"] = () => Soundpeats(noise: true),
        ["soundpeats.c30"] = () => Soundpeats(noise: true),
        ["soundpeats.clip1"] = () => Soundpeats(noise: false),
        ["soundpeats.h3"] = () => Soundpeats(noise: true),
        ["soundpeats.pop-clip2"] = () => Soundpeats(noise: false),
        ["soundpeats.t3-pro"] = () => Soundpeats(noise: true),
        ["soundpeats.truefree-clip-c10"] = () => Soundpeats(noise: false),
    };

    public static IReadOnlyCollection<string> Ids => Table.Keys;

    public static bool TryGet(string entryId, out Func<SerialPlan<GaiaMessage>> plan) => Table.TryGetValue(entryId, out plan!);

    /// <summary>
    /// Sennheiser: replies are the command + 0100, announcements the command + 0080. Battery 0603 is one level, or left,
    /// right and case; 0602 says which of them are charging. The noise mode is in two switches, 1A05 noise cancelling
    /// and 1805 transparent hearing, and transparent hearing wins while it is on.
    /// </summary>
    private static SerialPlan<GaiaMessage> SennheiserPlan(bool buds, bool noise)
    {
        BatteryComponent[] parts = buds ? BudsAndCase : [BatteryComponent.Combined];
        byte[] levels = [], charging = [];
        bool? cancelling = null, transparent = null;

        SerialQuestion<GaiaMessage> Ask(ushort command) => Question(3, Sennheiser, command, (ushort)(command | 0x0100));

        IReadOnlyList<BatteryReading>? Battery(GaiaMessage m, DateTimeOffset now)
        {
            switch (m)
            {
                case { Vendor: Sennheiser, Command: 0x0703 or 0x0683, Payload.Length: > 0 }:
                    levels = m.Payload;
                    break;
                case { Vendor: Sennheiser, Command: 0x0702 or 0x0682, Payload.Length: > 0 }:
                    charging = m.Payload;
                    break;
                default:
                    return null;
            }

            return parts.Take(levels.Length)
                .Select((part, i) => Levels.Plain(part, levels[i], now, i >= charging.Length ? ChargingState.Unknown : charging[i] == 1 ? ChargingState.Charging : ChargingState.NotCharging))
                .ToList();
        }

        NoiseMode? Noise(GaiaMessage m)
        {
            switch (m)
            {
                case { Vendor: Sennheiser, Command: 0x1B05 or 0x1A85, Payload: [<= 1 and var on] }:
                    cancelling = on == 1;
                    break;
                case { Vendor: Sennheiser, Command: 0x1905 or 0x1885, Payload: [<= 1 and var on] }:
                    transparent = on == 1;
                    break;
                default:
                    return null;
            }

            // With noise cancelling off, transparent hearing stays set but does nothing.
            return (cancelling, transparent) switch
            {
                (false, _) => NoiseMode.Off,
                (true, true) => NoiseMode.Transparency,
                (true, false) => NoiseMode.NoiseCancelling,
                _ => null,
            };
        }

        // An answer is the command + 0100, a refusal the command + 0180.
        SerialCommand<GaiaMessage> Set(ushort command, byte value) => new(
            GaiaFrame.Encode(3, Sennheiser, command, value),
            m => m.Vendor == Sennheiser && (m.Command == (command | 0x0100) || m.Command == (command | 0x0180)),
            m => m.Command == (command | 0x0180));

        // Turning noise cancelling on ends transparent hearing, which only works while noise cancelling is on.
        IReadOnlyList<SerialCommand<GaiaMessage>> SetNoise(NoiseMode mode) => (mode, cancelling) switch
        {
            (NoiseMode.Off, _) => [Set(0x1A04, 0)],
            (NoiseMode.Transparency, true) => [Set(0x1804, 1)],
            (NoiseMode.Transparency, _) => [Set(0x1A04, 1), Set(0x1804, 1)],
            (_, true) => [Set(0x1804, 0)],
            _ => [Set(0x1A04, 1)],
        };

        return new([SennheiserService], () => new GaiaReader(), [Ask(0x0603), Ask(0x0602)], Battery)
        {
            NoiseQuestions = noise ? [Ask(0x1A05), Ask(0x1805)] : [],
            Noise = Noise,
            SetNoise = noise ? SetNoise : null,

            // Announcements for battery (3) and, where shown, transparency (12) and noise cancelling (13).
            Listen = (noise ? new byte[] { 3, 12, 13 } : [3]).Select(feature => GaiaFrame.Encode(3, Sennheiser, 0x0007, feature)).ToList(),
        };
    }

    /// <summary>
    /// EarFun and SOUNDPEATS: replies are the command + 8000 and start with a status byte, 0 when it worked. Left 0306,
    /// right 0307, a case question, a noise question and a noise command that differ per brand; the noise mode is 0 off,
    /// 1 noise cancelling, 2 transparency.
    /// </summary>
    private static SerialPlan<GaiaMessage> OldQualcommPlan(ushort? caseCommand, ushort? noiseCommand, ushort setNoiseCommand)
    {
        SerialQuestion<GaiaMessage> Ask(ushort command) => Question(4, QualcommOld, command, (ushort)(command | 0x8000));

        BatteryComponent? PartOf(ushort command) => command switch
        {
            0x8306 => BatteryComponent.Left,
            0x8307 => BatteryComponent.Right,
            _ when command == (caseCommand | 0x8000) => BatteryComponent.Case,
            _ => null,
        };

        return new(
            [SerialPort],
            () => new GaiaReader(),
            [Ask(0x0306), Ask(0x0307), .. caseCommand is { } c ? [Ask(c)] : Array.Empty<SerialQuestion<GaiaMessage>>()],
            (m, now) => m is { Vendor: QualcommOld, Payload: [0x00, var level, ..] } && PartOf(m.Command) is { } part ? [Levels.Packed(part, level, now)] : null)
        {
            NoiseQuestions = noiseCommand is { } n ? [Ask(n)] : [],
            Noise = m => m is { Vendor: QualcommOld, Payload: [0x00, var mode, ..] } && m.Command == (noiseCommand | 0x8000) ? ModeOf(mode) : null,
            SetNoise = noiseCommand is null ? null : mode =>
            [
                new(GaiaFrame.Encode(4, QualcommOld, setNoiseCommand, RawOf(mode)),
                    m => m.Vendor == QualcommOld && m.Command == (setNoiseCommand | 0x8000),
                    m => m.Payload is [not 0x00, ..]),
            ],
        };
    }

    private static SerialPlan<GaiaMessage> EarFun(bool hasCase = true) => OldQualcommPlan(hasCase ? (ushort)0x0317 : null, 0x0315, 0x0314);

    private static SerialPlan<GaiaMessage> Soundpeats(bool noise) => OldQualcommPlan(0x0323, noise ? (ushort)0x0310 : null, 0x0311);

    /// <summary>
    /// Qualcomm's own battery question (feature 13): <c>1A01</c> with the parts asked for, answered by <c>1B01</c> and
    /// announced by <c>1A81</c> as pairs of part and level. Part 0 is a headset, 1 left, 2 right, 3 the case.
    /// </summary>
    private static SerialPlan<GaiaMessage> QualcommPlan(byte[] parts, SerialQuestion<GaiaMessage>? noiseQuestion = null, Func<GaiaMessage, NoiseMode?>? noise = null)
    {
        static IReadOnlyList<BatteryReading>? Battery(GaiaMessage m, DateTimeOffset now)
        {
            if (m is not { Vendor: Qualcomm, Command: 0x1B01 or 0x1A81 } || m.Payload.Length < 2)
            {
                return null;
            }

            var readings = new List<BatteryReading>();
            for (var i = 0; i + 1 < m.Payload.Length; i += 2)
            {
                BatteryComponent? part = m.Payload[i] switch { 0 => BatteryComponent.Combined, 1 => BatteryComponent.Left, 2 => BatteryComponent.Right, 3 => BatteryComponent.Case, _ => null };
                if (part is { } known)
                {
                    readings.Add(Levels.Plain(known, m.Payload[i + 1], now));
                }
            }

            return readings.Count > 0 ? readings : null;
        }

        return new([SerialPort], () => new GaiaReader(), [Question(4, Qualcomm, 0x1A01, 0x1B01, parts)], Battery)
        {
            // Qualcomm's opening question, in the old numbering; the brands' own apps ask it first.
            Hello = [Question(1, QualcommOld, 0x0300, 0x8300)],
            NoiseQuestions = noiseQuestion is null ? [] : [noiseQuestion],
            Noise = noise ?? (_ => null),
        };
    }

    /// <summary>
    /// MOONDROP models with Qualcomm's "audio curation" (feature 8): 1003 reads 0 off, 1 noise cancelling, 2
    /// transparency; 1004 sets it with a bit for each instead (1, 2, 4) and is never acknowledged. The earbuds hear
    /// nothing for about two seconds after a change. <paramref name="version"/> is the frame version it was tried with.
    /// </summary>
    private static SerialPlan<GaiaMessage> Moondrop(byte version, params byte[] parts) => QualcommPlan(
        parts,
        Question(4, Qualcomm, 0x1003, 0x1103),
        m => m is { Vendor: Qualcomm, Command: 0x1103, Payload: [var mode, ..] } ? ModeOf(mode) : null) with
    {
        SetNoise = mode => [new(GaiaFrame.Encode(version, Qualcomm, 0x1004, (byte)(1 << RawOf(mode))))],
        NoiseWaits = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1)],
    };

    /// <summary>MOONDROP Pudding and MIRAGE have the brand's own noise feature (32) instead: 0 off, 1 adaptive, 2 transparency, 3 wind, 4 noise cancelling.</summary>
    private static SerialPlan<GaiaMessage> MoondropAdaptive() => QualcommPlan(
        [1, 2, 3],
        Question(4, Qualcomm, 0x4003, 0x4103),
        m => m is { Vendor: Qualcomm, Command: 0x4103 or 0x4081, Payload: [var mode, ..] }
            ? mode switch { 0 => NoiseMode.Off, 1 => NoiseMode.Adaptive, 2 => NoiseMode.Transparency, 3 or 4 => NoiseMode.NoiseCancelling, _ => null }
            : null) with
    {
        NoiseModes = [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Adaptive, NoiseMode.Transparency],

        // 4 brings back the kind of noise cancelling used last, so the earbuds may answer with adaptive.
        SetNoise = mode =>
        [
            new(GaiaFrame.Encode(4, Qualcomm, 0x4004, (byte)(mode switch { NoiseMode.Adaptive => 1, NoiseMode.Transparency => 2, NoiseMode.NoiseCancelling => 4, _ => 0 })),
                m => m is { Vendor: Qualcomm, Command: 0x4104 or 0x4084 },
                m => m.Command == 0x4084),
        ],
    };

    /// <summary>Cambridge Audio: Qualcomm's battery question, and the brand's own noise question <c>000D</c> and command <c>000E</c>.</summary>
    private static SerialPlan<GaiaMessage> CambridgePlan() => QualcommPlan(
        [3, 1, 2],
        Question(4, Cambridge, 0x000D, 0x010D),
        m => m is { Vendor: Cambridge, Command: 0x010D, Payload: [var mode, ..] } ? ModeOf(mode) : null) with
    {
        // The second one agrees on frame version 4 for this link; it isn't a setting of the earbuds.
        Hello = [Question(1, QualcommOld, 0x0300, 0x8300), Question(3, Qualcomm, 0x000D, 0x010D, 0x07, 0x00, 0x00, 0x00, 0x04)],
        SetNoise = mode => [new(GaiaFrame.Encode(4, Cambridge, 0x000E, RawOf(mode)))],
    };

    /// <summary>
    /// Denon PerL Pro: Qualcomm's battery question, in the longer frame it is known to answer (bit 1 of the flags: a
    /// two-byte length).
    /// </summary>
    private static SerialPlan<GaiaMessage> DenonPlan() => QualcommPlan([1, 2, 3]) with
    {
        BatteryQuestions = [new([0xFF, 0x04, 0x02, 0x00, 0x03, 0x00, 0x1D, 0x1A, 0x01, 0x01, 0x02, 0x03], m => m is { Vendor: Qualcomm, Command: 0x1B01 })],
    };

    private static NoiseMode? ModeOf(byte raw) => raw switch
    {
        0 => NoiseMode.Off,
        1 => NoiseMode.NoiseCancelling,
        2 => NoiseMode.Transparency,
        _ => null,
    };

    private static byte RawOf(NoiseMode mode) => mode switch
    {
        NoiseMode.NoiseCancelling => 1,
        NoiseMode.Transparency => 2,
        _ => 0,
    };

    private static SerialQuestion<GaiaMessage> Question(byte version, ushort vendor, ushort command, ushort reply, params ReadOnlySpan<byte> payload) =>
        new(GaiaFrame.Encode(version, vendor, command, payload), m => m.Vendor == vendor && m.Command == reply);
}
