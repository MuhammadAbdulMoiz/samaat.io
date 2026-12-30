// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/NeoHBz/JBLProtocol4 @ e7a5a503630a3cb727ece2dbba92cf802d2e8337, notes/protocol.md, Copyright (c) 2026 NeoHBz, MIT.
// Changes: rewritten in C#; only the battery, the noise mode and the headphones' address. Used only what those notes
// mark as seen in their recording of the headphones, nothing they mark as read from the app.

using System.Buffers.Binary;
using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Serial;

public sealed record JblTagMessage(ushort Command, IReadOnlyDictionary<ushort, byte[]> Tags);

/// <summary><c>00 DD command(2) count index length(2) payload</c>, low byte first. An answer's payload is a status (0 is fine) and then <c>tag(2) length(2) value</c>.</summary>
internal sealed class JblTagReader : NotificationReader<JblTagMessage>
{
    private const int HeaderLength = 8;

    protected override ReadOnlySpan<byte> Start => [0x00, 0xDD];

    protected override int? LengthOf(ReadOnlySpan<byte> bytes) =>
        bytes.Length < HeaderLength ? null : HeaderLength + BinaryPrimitives.ReadUInt16LittleEndian(bytes[6..]);

    protected override IEnumerable<JblTagMessage> Parse(byte[] frame)
    {
        // Only the equalizer comes in several parts.
        if (frame[4] != 1 || frame.Length < HeaderLength + 2 || frame[8] != 0 || frame[9] != 0)
        {
            return [];
        }

        var tags = new Dictionary<ushort, byte[]>();
        for (var at = HeaderLength + 2; at + 4 <= frame.Length;)
        {
            var length = BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(at + 2));
            if (at + 4 + length > frame.Length)
            {
                return [];
            }

            tags[BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(at))] = frame[(at + 4)..(at + 4 + length)];
            at += 4 + length;
        }

        return [new JblTagMessage(BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(2)), tags)];
    }
}

/// <summary>JBL's newer headphones ("Protocol 4"): one battery level and the noise mode.</summary>
public sealed class JblProtocol4Driver : LowEnergyDriver<JblTagMessage>
{
    public const string DriverId = "jbl-protocol4";

    internal const string Tune780Nc = "jbl.tune-780nc";

    private const byte Read = 0x01;
    private const byte Write = 0x02;
    private const byte OnBit = 0x80;
    private const byte On = 0xFF;
    private const byte Off = 0x7F;
    private const ushort Address6 = 0x000A;
    private const ushort Level = 0x000D;
    private const ushort Cancelling = 0x0018;
    private const ushort Ambient = 0x0019;
    private const ushort TalkThru = 0x001A;

    public static IReadOnlyCollection<string> EntryIds => [Tune780Nc];

    public override string Id => DriverId;

    public override string DisplayName => "JBL Protocol 4";

    private protected override LowEnergyPorts? PortsFor(string entryId) => EntryIds.Contains(entryId) ? JblGatt.Ports : null;

    private protected override SerialPlan<JblTagMessage>? PlanFor(string entryId) => EntryIds.Contains(entryId)
        ? new([], () => new JblTagReader(), [Ask(Level)], ReadBattery)
        {
            WhoAreYou = Ask(Address6),
            Address = m => m.Tags.TryGetValue(Address6, out var value) && value.Length == 6 ? JblGatt.Address(value) : null,
            NoiseQuestions = [Ask(Cancelling, Ambient, TalkThru)],
            Noise = ReadNoise,

            // The three modes are one group: turning one on turns the others off, and off is cancelling switched off.
            SetNoise = mode => [mode == NoiseMode.Transparency ? Set(Ambient, On) : Set(Cancelling, mode == NoiseMode.NoiseCancelling ? On : Off)],
        }
        : null;

    private static SerialQuestion<JblTagMessage> Ask(params ushort[] tags) =>
        new([0x00, 0xDD, Read, 0x00, 0x01, 0x00, (byte)(tags.Length * 2), 0x00, .. tags.SelectMany(t => new[] { (byte)t, (byte)(t >> 8) })],
            m => m.Command == Read && tags.All(m.Tags.ContainsKey));

    private static SerialCommand<JblTagMessage> Set(ushort tag, byte value) =>
        new([0x00, 0xDD, Write, 0x00, 0x01, 0x00, 0x05, 0x00, (byte)tag, (byte)(tag >> 8), 0x01, 0x00, value], m => m.Command == Write);

    // Bit 7 is some status; the recordings hold only 0 there, so it isn't shown as charging.
    private static IReadOnlyList<BatteryReading>? ReadBattery(JblTagMessage message, DateTimeOffset now) =>
        message.Tags.TryGetValue(Level, out var value) && value.Length == 1
            ? [Levels.Plain(BatteryComponent.Combined, (byte)(value[0] & 0x7F), now)]
            : null;

    private static NoiseMode? ReadNoise(JblTagMessage message)
    {
        bool? IsOn(ushort tag) => message.Tags.TryGetValue(tag, out var value) && value.Length == 1 ? (value[0] & OnBit) != 0 : null;

        return (IsOn(Cancelling), IsOn(Ambient), IsOn(TalkThru)) switch
        {
            (false, false, false) => NoiseMode.Off,
            (true, false, false) => NoiseMode.NoiseCancelling,
            (false, true, false) or (false, false, true) => NoiseMode.Transparency,
            _ => null,
        };
    }
}
