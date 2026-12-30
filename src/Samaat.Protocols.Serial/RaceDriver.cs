// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/vaaibhavsharma/BoatBar @ fb2816b6015b45ee3a6a0c2d845ee353af3f64e9, Sources/Race.swift and Sources/Earbuds.swift, Copyright (c) 2026 Vaibhav Sharma, MIT.
// Ported from https://github.com/benk7557/technics-az100-windows-app @ fe4ce85ccee60565e6f37767e865b856afa7a7c2, tool/technics.py, Copyright (c) 2026 technics-az100 contributors, MIT.
// Changes: rewritten in C#; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Serial;

/// <summary>One RACE message. <see cref="Type"/> is 5A for a question, 5B for its answer and 5C or 5D for news.</summary>
public sealed record RaceMessage(byte Type, ushort Command, byte[] Payload);

/// <summary>Airoha's RACE frame: <c>05 type length(2) command(2) payload</c>, little-endian; the length counts the command too. There is no checksum.</summary>
internal static class RaceFrame
{
    public const byte Question = 0x5A;
    public const byte Answer = 0x5B;
    public const byte News = 0x5D;

    private const int HeaderLength = 6;
    private const int LongestBody = 1024;

    public static byte[] Ask(ushort command, params ReadOnlySpan<byte> payload)
    {
        var length = payload.Length + 2;
        return [0x05, Question, (byte)length, (byte)(length >> 8), (byte)command, (byte)(command >> 8), .. payload];
    }

    /// <summary>Reads one message off the front. Length 0 means more bytes are needed, -1 that no message starts here.</summary>
    public static (RaceMessage? Message, int Length) Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 1 && (bytes[0] & 0x0F) != 0x05 || bytes.Length >= 2 && bytes[1] is < Question or > News)
        {
            return (null, -1);
        }

        if (bytes.Length < HeaderLength)
        {
            return (null, 0);
        }

        var body = bytes[2] | (bytes[3] << 8);
        if (body is < 2 or > LongestBody)
        {
            return (null, -1);
        }

        return bytes.Length < 4 + body
            ? (null, 0)
            : (new RaceMessage(bytes[1], (ushort)(bytes[4] | (bytes[5] << 8)), bytes[HeaderLength..(4 + body)].ToArray()), 4 + body);
    }
}

internal sealed class RaceReader : IFrameReader<RaceMessage>
{
    private byte[] _buffer = [];

    public IReadOnlyList<RaceMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer = [.. _buffer, .. chunk];
        var messages = new List<RaceMessage>();
        var at = 0;
        while (at < _buffer.Length)
        {
            var (message, length) = RaceFrame.Read(_buffer.AsSpan(at));
            if (length == 0)
            {
                break;
            }

            if (message is not null)
            {
                messages.Add(message);
            }

            at += Math.Max(length, 1);
        }

        _buffer = _buffer[at..];
        return messages;
    }
}

/// <summary>
/// Earbuds on an Airoha chip, whatever their brand: the chip maker's own control service answers the same battery
/// question everywhere. Models in the table also have a case level or a noise mode that somebody read on real earbuds;
/// any other earbuds with the service get the battery alone.
/// </summary>
public sealed class RaceDriver : SerialDriver<RaceMessage>
{
    public const string DriverId = "airoha-race";

    internal const string GenericEntry = "generic.race";

    /// <summary>The service Airoha's earbuds list for this protocol.</summary>
    internal static readonly Guid Service = Guid.Parse("00000000-0000-0000-0099-aabbccddeeff");

    private const ushort LeaderSide = 0x0CD4;
    private const ushort BatteryLevel = 0x0CD6;
    private const ushort Partners = 0x0D00;
    private const ushort Relay = 0x0D01;
    private const ushort SetFilter = 0x0E06;
    private const byte OtherEarbud = 0x05;

    private static readonly Dictionary<string, Func<SerialPlan<RaceMessage>>> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        [GenericEntry] = () => Plan(),
        ["boat.nirvana-lucid"] = Lucid,
        ["jbl.live-buds-3"] = () => Plan(caseCommand: 0x000B),
        ["jbl.wave-beam-2"] = () => Plan(caseCommand: 0x000B),
        ["technics.eah-az100"] = Az100,
    };

    public static IReadOnlyCollection<string> EntryIds => Table.Keys;

    public override string Id => DriverId;

    public override string DisplayName => "Airoha";

    private protected override SerialPlan<RaceMessage>? PlanFor(string entryId) => Table.TryGetValue(entryId, out var plan) ? plan() : null;

    /// <summary>
    /// boAt Nirvana Lucid: module 5 of the status question says 0 off, 1 to 4 noise cancelling, 0A ambient. The
    /// command changes only the earbud that gets it, so it goes to the leader and, through it, to the other one.
    /// </summary>
    private static SerialPlan<RaceMessage> Lucid()
    {
        var plan = Plan(null, out var partner);

        // Never anything from 5 to 7: those make the Lucid restart. 3 is what boAt's own app calls ANC.
        byte cancelling = 3;
        NoiseMode? Noise(RaceMessage m)
        {
            if (m is not { Type: RaceFrame.Answer, Command: 0x0901, Payload: [0x05, 0x00, 0x00, var filter, ..] })
            {
                return null;
            }

            cancelling = filter is >= 1 and <= 4 ? filter : cancelling;
            return filter switch { 0 => NoiseMode.Off, <= 4 => NoiseMode.NoiseCancelling, 0x0A => NoiseMode.Transparency, _ => null };
        }

        IReadOnlyList<SerialCommand<RaceMessage>> SetNoise(NoiseMode mode)
        {
            byte[] payload = mode switch
            {
                NoiseMode.NoiseCancelling => [0x00, 0x0A, cancelling, 0x01],
                NoiseMode.Transparency => [0x00, 0x0A, 0x0A, 0x04],
                _ => [0x00, 0x0B],
            };
            var frame = RaceFrame.Ask(SetFilter, payload);
            return partner() is { } number
                ? [new(frame), new(RaceFrame.Ask(Relay, [OtherEarbud, number, .. frame]))]
                : [new(frame)];
        }

        return plan with
        {
            NoiseQuestions = [Ask(0x0901, m => m.Payload is [0x05, 0x00, ..], 0x05, 0x00)],
            Noise = Noise,
            SetNoise = SetNoise,
        };
    }

    /// <summary>Technics EAH-AZ100: the mode comes with a strength for each side of it, which a change sends back as they were.</summary>
    private static SerialPlan<RaceMessage> Az100()
    {
        const byte strongest = 100;
        byte cancelling = strongest, ambient = strongest;
        NoiseMode? Noise(RaceMessage m)
        {
            if (m is not { Type: RaceFrame.Answer, Command: 0x000A, Payload: [0x00, var mode, var cancelLevel, var ambientLevel, ..] })
            {
                return null;
            }

            cancelling = cancelLevel is >= 1 and <= strongest ? cancelLevel : cancelling;
            ambient = ambientLevel is >= 1 and <= strongest ? ambientLevel : ambient;
            return mode switch { 0 => NoiseMode.Off, 1 => NoiseMode.NoiseCancelling, 2 => NoiseMode.Transparency, _ => null };
        }

        return Plan(caseCommand: 0x0040) with
        {
            NoiseQuestions = [Ask(0x000A, _ => true)],
            Noise = Noise,
            SetNoise = mode =>
            [
                new(RaceFrame.Ask(0x000B, (byte)(mode switch { NoiseMode.NoiseCancelling => 1, NoiseMode.Transparency => 2, _ => 0 }), cancelling, ambient),
                    m => m is { Type: RaceFrame.Answer, Command: 0x000B },
                    m => m.Payload is not [0x00, ..]),
            ],
        };
    }

    /// <summary>
    /// One earbud leads and holds the link; it tells its own level (role 0) and, on some models, the other's (role 1).
    /// On the rest the question goes to the other earbud through the leader. Only some models say which side leads:
    /// without that the lower of the two levels is shown as one, since guessing a side would be wrong half the time.
    /// </summary>
    private static SerialPlan<RaceMessage> Plan(ushort? caseCommand = null) => Plan(caseCommand, out _);

    /// <param name="partner">Gives the other earbud's number, once the battery questions have asked for it.</param>
    private static SerialPlan<RaceMessage> Plan(ushort? caseCommand, out Func<byte?> partner)
    {
        bool? leaderIsRight = null;
        byte? other = null;
        var otherAnswered = false;
        byte askedRole = 0;
        byte leaderLevel = 0, otherLevel = 0;

        IReadOnlyList<BatteryReading>? Battery(RaceMessage m, DateTimeOffset now)
        {
            if (caseCommand is not null && m.Type == RaceFrame.Answer && m.Command == caseCommand && m.Payload is [0x00, var box, ..])
            {
                return [Levels.Packed(BatteryComponent.Case, box, now)];
            }

            if (m is { Type: RaceFrame.Answer, Command: Partners })
            {
                // Without a partner in the list, the other earbud is in the case or out of reach.
                otherLevel = PartnerIn(m) is null ? (byte)0 : otherLevel;
            }
            else if (m is { Type: RaceFrame.Answer, Command: BatteryLevel, Payload: [not 0x00, ..] })
            {
                if (askedRole == 0 || !otherAnswered)
                {
                    return null;
                }

                otherLevel = 0;
            }
            else if (m is { Type: RaceFrame.News, Command: Relay, Payload.Length: > 2 })
            {
                // The other earbud's own message, which it sends as if it were the leader.
                if (RaceFrame.Read(m.Payload.AsSpan(2)).Message is not { Type: RaceFrame.News, Command: BatteryLevel, Payload: [0x00, _, var relayed, ..] })
                {
                    return null;
                }

                otherLevel = relayed;
            }
            else if (m is { Type: RaceFrame.News, Command: BatteryLevel, Payload: [0x00, var role, var level, ..] })
            {
                if (role == 0)
                {
                    leaderLevel = level;
                }
                else
                {
                    otherLevel = level;
                    otherAnswered = true;
                }
            }
            else
            {
                return null;
            }

            if (leaderIsRight is not { } right)
            {
                var known = new[] { leaderLevel, otherLevel }.Where(l => l is > 0 and <= 100).ToList();
                return [Levels.Plain(BatteryComponent.Combined, known.Count > 0 ? known.Min() : (byte)0, now)];
            }

            return
            [
                Levels.Plain(BatteryComponent.Left, right ? otherLevel : leaderLevel, now),
                Levels.Plain(BatteryComponent.Right, right ? leaderLevel : otherLevel, now),
            ];
        }

        partner = () => other;
        var questions = new List<SerialQuestion<RaceMessage>>
        {
            AskLevel(0, () => askedRole = 0),
            AskLevel(1, () => askedRole = 1),
            new(() => otherAnswered ? null : RaceFrame.Ask(Partners), m =>
            {
                if (m is not { Type: RaceFrame.Answer, Command: Partners })
                {
                    return false;
                }

                other = PartnerIn(m);
                return true;
            }),
            new(() => otherAnswered || other is not { } number ? null : RaceFrame.Ask(Relay, [OtherEarbud, number, .. RaceFrame.Ask(BatteryLevel, 0)]),
                m => m is { Type: RaceFrame.News, Command: Relay, Payload.Length: > 2 } && RaceFrame.Read(m.Payload.AsSpan(2)).Message is { Type: RaceFrame.News, Command: BatteryLevel }),
        };
        if (caseCommand is { } command)
        {
            questions.Add(Ask(command, _ => true));
        }

        return new([Service], () => new RaceReader(), questions, Battery)
        {
            Hello =
            [
                Ask(LeaderSide, m =>
                {
                    leaderIsRight = m.Payload is [0x00, <= 1 and var side, ..] ? side == 1 : null;
                    return true;
                }),
            ],
        };
    }

    /// <summary>The other earbud's number in a list of pairs, kind and number. It changes each time that earbud comes back.</summary>
    private static byte? PartnerIn(RaceMessage list)
    {
        for (var i = 0; i + 1 < list.Payload.Length; i += 2)
        {
            if (list.Payload[i] == OtherEarbud)
            {
                return list.Payload[i + 1];
            }
        }

        return null;
    }

    // The answer only says the question was accepted; the level follows as news. A refusal (status not 0) ends the wait.
    private static SerialQuestion<RaceMessage> AskLevel(byte role, Action asked) => new(
        () =>
        {
            asked();
            return RaceFrame.Ask(BatteryLevel, role);
        },
        m => m.Command == BatteryLevel && (m is { Type: RaceFrame.News, Payload: [_, var r, _, ..] } && r == role || m is { Type: RaceFrame.Answer, Payload: [not 0x00, ..] }));

    private static SerialQuestion<RaceMessage> Ask(ushort command, Func<RaceMessage, bool> isReply, params ReadOnlySpan<byte> payload) =>
        new(RaceFrame.Ask(command, payload), m => m.Type == RaceFrame.Answer && m.Command == command && isReply(m));
}
