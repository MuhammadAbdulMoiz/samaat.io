// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/spizganed/QuickBuds @ 4c593a31a89005b0e9c334776f374cc2390a06bc, core/src/msg.rs, core/src/cmd.rs and docs/OPPO-PROTOCOL.md sections 6, 8, 10, 11, 13 and 14 (the parts it marks as captured or tested), Copyright (C) 2026 spizganed, GPL-3.0-or-later.
// Changes: rewritten in C# onto Samaat.Transport (IRfcommChannel) and Samaat.Core features; only the battery and the noise mode.

using System.Buffers.Binary;
using Samaat.Core.Battery;
using Samaat.Core.Commands;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Oppo;

/// <summary>The commands Samaat uses. All of them ask or listen, except the one that changes the noise mode.</summary>
internal static class OppoCommands
{
    public const ushort Reply = 0x8000;
    public const ushort Handshake = 0x0100;
    public const ushort Battery = 0x0106;
    public const ushort NoiseMode = 0x010C;
    public const ushort SetNoiseMode = 0x0404;
    public const ushort OfferedEvents = 0x0200;
    public const ushort Event = 0x0204;
    public const ushort Subscribe = 0x0205;

    /// <summary>The device asks for the time. Some models drop the link when it isn't answered.</summary>
    public const ushort TimeRequest = 0x0500;
}

/// <summary>Reads the payloads. Everything returns null for a message it doesn't recognise.</summary>
internal static class OppoMessages
{
    private const byte BatteryEvent = 0x01;
    private const byte NoiseEvent = 0x03;

    /// <summary>The events asked for: battery, wearing and noise mode, the set every model takes when it offers it.</summary>
    private static readonly byte[] WantedEvents = [0x01, 0x02, 0x03];

    public static byte[] ReadNoiseMode => [0x01, 0x01];

    /// <summary>Whether this is the device's answer to <paramref name="command"/>. Some models answer with their own sequence, so only the command counts.</summary>
    public static bool Answers(this OppoMessage message, ushort command) => message.Command == (command | OppoCommands.Reply);

    /// <summary>
    /// The levels in a battery reply (<c>00, count, (part, raw)…</c>) or push (<c>01, count, (part, raw)…</c>). Bit 7 of
    /// raw means charging. Level 0 and anything above 100 means the part isn't known: a closed case, a bud inside it.
    /// </summary>
    public static IReadOnlyList<BatteryReading>? Battery(OppoMessage message, bool single, DateTimeOffset now)
    {
        var isReply = message.Answers(OppoCommands.Battery) && message.Payload is [0, ..];
        var isPush = message is { Command: OppoCommands.Event, Payload: [BatteryEvent, ..] };
        if ((!isReply && !isPush) || message.Payload is not [_, > 0 and var count, ..] || message.Payload.Length < 2 + (2 * count))
        {
            return null;
        }

        var readings = new List<BatteryReading>();
        for (var i = 0; i < count; i++)
        {
            var (part, raw) = (message.Payload[2 + (2 * i)], message.Payload[3 + (2 * i)]);
            BatteryComponent? component = (part, single) switch
            {
                (1, true) => BatteryComponent.Combined,
                (1, false) => BatteryComponent.Left,
                (2, false) => BatteryComponent.Right,
                (3, false) => BatteryComponent.Case,
                _ => null,
            };
            if (component is null)
            {
                continue;
            }

            int? level = (raw & 0x7F) is > 0 and <= 100 and var known ? known : null;
            var charging = level is null ? ChargingState.Unknown : (raw & 0x80) != 0 ? ChargingState.Charging : ChargingState.NotCharging;
            readings.Add(new BatteryReading(component.Value, level, now, charging));
        }

        return readings;
    }

    /// <summary>The mode bits in a noise reply (<c>00 01 01, mask</c>) or push (<c>03 01 01, mask</c>). A push about the button's cycle or the smart level isn't a mode.</summary>
    public static uint? NoiseBits(OppoMessage message)
    {
        var isReply = message.Answers(OppoCommands.NoiseMode) && message.Payload is [0, ..];
        var isPush = message is { Command: OppoCommands.Event, Payload: [NoiseEvent, ..] };
        if ((!isReply && !isPush) || message.Payload is not [_, 0x01, 0x01, ..] || message.Payload.Length is < 4 or > 7)
        {
            return null;
        }

        Span<byte> mask = stackalloc byte[4];
        message.Payload.AsSpan(3).CopyTo(mask);
        return BinaryPrimitives.ReadUInt32LittleEndian(mask);
    }

    /// <summary>What the device says to a change: 0 is fine, 0E means no earbud is in an ear, anything else is a no.</summary>
    public static CommandResult? Refusal(OppoMessage answer) => answer.Payload switch
    {
        [0x00, ..] => null,
        [0x0E, ..] => CommandResult.Rejected("Put an earbud in your ear first, then try again."),
        _ => CommandResult.Rejected("The earbuds refused the change."),
    };

    /// <summary>The subscribe payload for the events the device offers, or null when it offers none Samaat wants.</summary>
    public static byte[]? SubscribeTo(OppoMessage offered)
    {
        if (offered.Payload is not [0, var count, .. var codes])
        {
            return null;
        }

        var wanted = WantedEvents.Intersect(codes.Take(count)).ToArray();
        return wanted.Length == 0 ? null : [(byte)wanted.Length, .. wanted];
    }

    /// <summary>The answer to the device's time request: success, then the Unix time in seconds.</summary>
    public static byte[]? AnswerTimeRequest(OppoMessage message, DateTimeOffset now)
    {
        if (message.Command != OppoCommands.TimeRequest)
        {
            return null;
        }

        var payload = new byte[5];
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(1), (uint)now.ToUnixTimeSeconds());
        return OppoFrame.Encode(OppoCommands.TimeRequest | OppoCommands.Reply, message.Sequence, payload);
    }
}

/// <summary>How a model writes its noise mode as a bit. The two families use the same bits for different modes, so a model without a known family gets no noise mode.</summary>
internal enum OppoNoiseBits
{
    None,

    /// <summary>OnePlus and OPPO: captured on OnePlus Buds 4 and OPPO Enco Air5.</summary>
    OnePlus,

    /// <summary>The OnePlus bits plus adaptive (0x800).</summary>
    OnePlusAdaptive,

    /// <summary>realme: captured on Buds Air Pro and T300, confirmed by an owner on Buds Air7 Pro.</summary>
    Realme,
}

internal static class OppoNoiseModes
{
    public static IReadOnlyList<NoiseMode> Offered(OppoNoiseBits bits) => bits switch
    {
        OppoNoiseBits.None => [],
        OppoNoiseBits.OnePlusAdaptive => [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Adaptive, NoiseMode.Transparency],
        _ => [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency],
    };

    /// <summary>The payload that switches to a mode: one bit, in as few bytes as hold it. It isn't always the bit the device reports afterwards.</summary>
    public static byte[] Set(OppoNoiseBits bits, NoiseMode mode) => (bits, mode) switch
    {
        (OppoNoiseBits.Realme, NoiseMode.NoiseCancelling) => [0x01, 0x01, 0x08],
        (OppoNoiseBits.Realme, NoiseMode.Transparency) => [0x01, 0x01, 0x02],
        (_, NoiseMode.NoiseCancelling) => [0x01, 0x01, 0x02],
        (_, NoiseMode.Transparency) => [0x01, 0x01, 0x04],
        (_, NoiseMode.Adaptive) => [0x01, 0x01, 0x00, 0x08],
        _ => [0x01, 0x01, 0x01],
    };

    public static NoiseMode? ModeOf(OppoNoiseBits bits, uint raw) => (bits, raw) switch
    {
        (OppoNoiseBits.OnePlus or OppoNoiseBits.OnePlusAdaptive, 0x01 or 0x08) => NoiseMode.Off,
        (OppoNoiseBits.OnePlus or OppoNoiseBits.OnePlusAdaptive, 0x02 or 0x10 or 0x20 or 0x40 or 0x80) => NoiseMode.NoiseCancelling,
        (OppoNoiseBits.OnePlus or OppoNoiseBits.OnePlusAdaptive, 0x04 or 0x100 or 0x200) => NoiseMode.Transparency,
        (OppoNoiseBits.OnePlusAdaptive, 0x800) => NoiseMode.Adaptive,
        (OppoNoiseBits.Realme, 0x01) => NoiseMode.Off,
        (OppoNoiseBits.Realme, 0x02) => NoiseMode.Transparency,
        (OppoNoiseBits.Realme, 0x04 or 0x08 or 0x10 or 0x20) => NoiseMode.NoiseCancelling,
        _ => null,
    };
}
