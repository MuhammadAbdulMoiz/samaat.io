// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/AhmadRun/jbl-control @ cdfedde52dc9e784d5b07aff56b42e680dda1450, bin/jbl/protocol.py, Copyright (c) 2026 Ahmad Elyan, MIT.
// Changes: rewritten in C#; only the battery, the noise mode and the earbuds' own address. The battery
// question of the Tune 230NC family is not in that project: its bytes are the ones jbl-on-mac recorded.

using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Serial;

/// <summary>What both JBL protocols share: the LE service, and an LE name that is the paired name, often with "-LE" behind it.</summary>
internal static class JblGatt
{
    public static readonly LowEnergyPorts Ports = new(
        Guid.Parse("65786365-6c70-6f69-6e74-2e636f6d0000"),
        Guid.Parse("65786365-6c70-6f69-6e74-2e636f6d0002"),
        Guid.Parse("65786365-6c70-6f69-6e74-2e636f6d0001"),
        (advert, paired) => paired.Length > 0
            && (string.Equals(advert.Name, paired, StringComparison.OrdinalIgnoreCase)
                || string.Equals(advert.Name, paired + "-LE", StringComparison.OrdinalIgnoreCase)));

    /// <summary>Six address bytes read in both orders; null when they are all zero.</summary>
    public static IReadOnlyList<ulong>? Address(ReadOnlySpan<byte> bytes)
    {
        ulong forward = 0;
        ulong backward = 0;
        for (var i = 0; i < 6; i++)
        {
            forward = (forward << 8) | bytes[i];
            backward |= (ulong)bytes[i] << (8 * i);
        }

        return forward == 0 ? null : [forward, backward];
    }
}

public sealed record JblMessage(byte Command, byte[] Payload);

/// <summary><c>AA command length payload</c>. The length has two bytes, low one first, in commands 06 and A2, and one byte in all others.</summary>
internal sealed class JblReader : NotificationReader<JblMessage>
{
    protected override ReadOnlySpan<byte> Start => [0xAA];

    protected override int? LengthOf(ReadOnlySpan<byte> bytes) =>
        bytes.Length < 4 ? (bytes.Length == 3 && !IsLong(bytes[1]) ? 3 + bytes[2] : null)
        : IsLong(bytes[1]) ? 4 + bytes[2] + (bytes[3] << 8)
        : 3 + bytes[2];

    protected override IEnumerable<JblMessage> Parse(byte[] frame) => [new JblMessage(frame[1], frame[(IsLong(frame[1]) ? 4 : 3)..])];

    private static bool IsLong(byte command) => command is 0x06 or 0xA2;
}

/// <summary>JBL earbuds from before "Protocol 4": battery per part, and the noise mode.</summary>
public sealed class JblDriver : LowEnergyDriver<JblMessage>
{
    public const string DriverId = "jbl";

    internal const string WaveBuds2 = "jbl.wave-buds-2";
    internal const string TuneBeam2 = "jbl.tune-beam-2";
    internal const string Tune230Nc = "jbl.tune-230nc-tws";
    internal const string TuneBuds = "jbl.tune-buds";

    private const byte Info = 0x06;
    private const byte StatusAnswer = 0x12;
    private const byte Levels3 = 0x25;
    private const byte Noise = 0x91;
    private const byte NoiseAnswer = 0x12;
    private const int LeftLevel = 0x1A;
    private const int RightLevel = 0x1B;
    private const int CaseLevel = 0x1C;

    // Name (16), product (2), colour (1) and one level come before the address in the status answer.
    private const int AddressAt = 20;

    public static IReadOnlyCollection<string> EntryIds => [WaveBuds2, TuneBeam2, Tune230Nc, TuneBuds];

    public override string Id => DriverId;

    public override string DisplayName => "JBL";

    private protected override LowEnergyPorts? PortsFor(string entryId) => EntryIds.Contains(entryId) ? JblGatt.Ports : null;

    private protected override SerialPlan<JblMessage>? PlanFor(string entryId) => entryId switch
    {
        WaveBuds2 or TuneBeam2 => Plan(
        [
            new([0xAA, Info, 0x05, 0x00, 0x01, 0x00, LeftLevel, 0x00, RightLevel], m => Entries(m).ContainsKey(LeftLevel) || Entries(m).ContainsKey(RightLevel)),
            new([0xAA, Info, 0x03, 0x00, 0x01, 0x00, CaseLevel], m => Entries(m).ContainsKey(CaseLevel)),
        ],
        FromEntries),
        Tune230Nc or TuneBuds => Plan([new([0xAA, Levels3, 0x01, 0x00], IsLevels)], FromLevels),
        _ => null,
    };

    private static SerialPlan<JblMessage> Plan(IReadOnlyList<SerialQuestion<JblMessage>> questions, Func<JblMessage, DateTimeOffset, IReadOnlyList<BatteryReading>?> battery) =>
        new([], () => new JblReader(), questions, battery)
        {
            WhoAreYou = new([0xAA, 0x11, 0x00], m => m.Command == StatusAnswer),
            Address = m => m.Command == StatusAnswer && m.Payload.Length >= AddressAt + 6 ? JblGatt.Address(m.Payload.AsSpan(AddressAt, 6)) : null,
            NoiseQuestions = [new([0xAA, Noise, 0x01, 0x11], m => ReadNoise(m) is not null)],
            Noise = ReadNoise,

            // Ambient Aware for transparency: TalkThru also turns the music down.
            SetNoise = mode =>
            [
                new([0xAA, Noise, 0x07, 0x10,
                    0x01, (byte)(mode == NoiseMode.NoiseCancelling ? 1 : 0),
                    0x02, (byte)(mode == NoiseMode.Transparency ? 1 : 0),
                    0x03, 0x00]),
            ],
        };

    /// <summary>The entries of an info answer: <c>02</c>, then <c>id(2) length value</c> until the end. Empty for anything else.</summary>
    private static Dictionary<int, byte[]> Entries(JblMessage message)
    {
        var entries = new Dictionary<int, byte[]>();
        if (message is not { Command: Info, Payload: [0x02, .. var rest] })
        {
            return entries;
        }

        for (var at = 0; at + 3 <= rest.Length && at + 3 + rest[at + 2] <= rest.Length; at += 3 + rest[at + 2])
        {
            entries[(rest[at] << 8) | rest[at + 1]] = rest[(at + 3)..(at + 3 + rest[at + 2])];
        }

        return entries;
    }

    private static IReadOnlyList<BatteryReading>? FromEntries(JblMessage message, DateTimeOffset now)
    {
        var entries = Entries(message);
        var levels = new List<BatteryReading>();
        foreach (var (id, part) in new[] { (LeftLevel, BatteryComponent.Left), (RightLevel, BatteryComponent.Right), (CaseLevel, BatteryComponent.Case) })
        {
            // The byte before the level is 00 in every recording; what else it can say isn't known.
            if (entries.TryGetValue(id, out var value) && value.Length == 2)
            {
                levels.Add(Levels.Plain(part, value[1], now));
            }
        }

        return levels.Count == 0 ? null : levels;
    }

    private static bool IsLevels(JblMessage message) => message is { Command: Levels3, Payload: [0x01, _, _, _, _, _, _, ..] };

    private static IReadOnlyList<BatteryReading>? FromLevels(JblMessage message, DateTimeOffset now) =>
        IsLevels(message)
            ?
            [
                Levels.Plain(BatteryComponent.Left, message.Payload[3], now),
                Levels.Plain(BatteryComponent.Right, message.Payload[4], now),
                Levels.Plain(BatteryComponent.Case, message.Payload[6], now),
            ]
            : null;

    /// <summary><c>12</c>, then pairs of mode and on: 1 noise cancelling, 2 Ambient Aware, 3 TalkThru (both let sound in). All off is off.</summary>
    private static NoiseMode? ReadNoise(JblMessage message)
    {
        if (message is not { Command: Noise, Payload: [NoiseAnswer, 0x01, var cancelling, 0x02, var ambient, 0x03, var talk, ..] })
        {
            return null;
        }

        return (cancelling, ambient, talk) switch
        {
            (0, 0, 0) => NoiseMode.Off,
            (1, 0, 0) => NoiseMode.NoiseCancelling,
            (0, 1, 0) or (0, 0, 1) => NoiseMode.Transparency,
            _ => null,
        };
    }
}
