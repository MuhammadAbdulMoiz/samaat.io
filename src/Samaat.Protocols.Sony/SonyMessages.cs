// SPDX-License-Identifier: GPL-3.0-or-later
// Protocol v1 is written for Samaat from docs/protocols/sony.md (clean-room: behaviour learned from Gadgetbridge, no code copied).
// Ported from https://github.com/AmitRajput-Dev/SonyBridge @ d4d1cdb9e6dedaefba0db904a2038a6c0e302a76, Client/Constants.h and Client/Headphones.cpp, MIT.
// Changes: rewritten in C#; the protocol v2 battery and noise reads only.

using Samaat.Core.Battery;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Sony;

/// <summary>Command payloads (first byte says what it is) and their replies.</summary>
internal static class SonyCommands
{
    public static readonly byte[] Init = [0x00, 0x00];
    public static readonly byte[] NoiseQuery = [0x66, 0x02];

    public const byte InitReply = 0x01;
    public const byte BatteryReply = 0x11;
    public const byte BatteryPush = 0x13;
    public const byte NoiseReply = 0x67;
    public const byte NoisePush = 0x69;

    /// <summary>Protocol v2 only. On a v1 headset 0x22 turns the power off, so the session refuses it there.</summary>
    public const byte BatteryQueryV2 = 0x22;
    public const byte BatteryReplyV2 = 0x23;
    public const byte BatteryPushV2 = 0x25;

    /// <summary>The init reply of protocol v1 is 4 bytes; v2 sends 8.</summary>
    public const int InitReplyLengthV1 = 4;
    public const int InitReplyLengthV2 = 8;

    public static byte[] BatteryQuery(byte type) => [0x10, type];
}

/// <summary>
/// A battery message: <c>11|13 t</c> then level and charging, for both buds when <c>t</c> is 1. Protocol v2 sends
/// <c>23|25 s</c> with the same layout, where <c>s</c> 0 is a headset, 1 or 9 both buds and 0A the case; it may add
/// bytes at the end. <see cref="Type"/> is always the v1 number: 0 headset, 1 buds, 2 case.
/// </summary>
internal sealed record SonyBatteryReport(byte Type, int Level, ChargingState Charging, int? RightLevel, ChargingState RightCharging)
{
    public static SonyBatteryReport? TryParse(byte[] payload, bool v2 = false)
    {
        byte? known = (v2, payload) switch
        {
            (false, [SonyCommands.BatteryReply or SonyCommands.BatteryPush, <= 2 and var t, ..]) => t,
            (true, [SonyCommands.BatteryReplyV2 or SonyCommands.BatteryPushV2, 0x00, ..]) => 0,
            (true, [SonyCommands.BatteryReplyV2 or SonyCommands.BatteryPushV2, 0x01 or 0x09, ..]) => 1,
            (true, [SonyCommands.BatteryReplyV2 or SonyCommands.BatteryPushV2, 0x0A, ..]) => 2,
            _ => null,
        };
        if (known is not { } type || payload.Length < (type == 1 ? 6 : 4))
        {
            return null;
        }

        return type == 1
            ? new(type, payload[2], ChargingOf(payload[3]), payload[4], ChargingOf(payload[5]))
            : new(type, payload[2], ChargingOf(payload[3]), null, ChargingState.Unknown);
    }

    private static ChargingState ChargingOf(byte raw) => raw == 1 ? ChargingState.Charging : ChargingState.NotCharging;
}

/// <summary>
/// A noise message (<c>67|69 02</c>, 8 bytes): the mode we show, plus the focus-on-voice and ambient level bytes.
/// Protocol v2 sends <c>67|69 t 01 on ambient … voice level</c>, where <c>t</c> depends on the model.
/// </summary>
internal sealed record SonyNoiseReport(NoiseMode Mode, byte Voice, byte AmbientLevel)
{
    /// <summary>v1: how the headset counts noise cancelling and ambient sound; the command repeats both.</summary>
    public byte CancellingType { get; init; }

    public byte AmbientType { get; init; }

    /// <summary>v2: the message type the headset answered in.</summary>
    public byte TypeV2 { get; init; }

    public static SonyNoiseReport? TryParse(byte[] payload, bool v2) => v2 ? TryParseV2(payload) : TryParse(payload);

    public static SonyNoiseReport? TryParseV2(byte[] payload)
    {
        // Byte 2 is 01 in every real state report; a model that doesn't use this type answers with zeros.
        if (payload is not [SonyCommands.NoiseReply or SonyCommands.NoisePush, 0x15 or 0x17 or 0x19, 0x01, var on, var ambient, _, _, ..])
        {
            return null;
        }

        NoiseMode? mode = (on, ambient) switch
        {
            (0, _) => NoiseMode.Off,
            (1, 0) => NoiseMode.NoiseCancelling,
            (1, 1) => NoiseMode.Transparency,
            _ => null,
        };

        // Only type 17 is known to keep the voice and level bytes here; it is also the only one that is written to.
        var known = payload[1] == SonyNoiseCommand.TypeV2;
        return mode is { } m ? new(m, known ? payload[5] : (byte)0, known ? payload[6] : (byte)0) { TypeV2 = payload[1] } : null;
    }

    public static SonyNoiseReport? TryParse(byte[] payload)
    {
        if (payload is not [SonyCommands.NoiseReply or SonyCommands.NoisePush, 0x02, var on, var type, var sub, var ambientType, var voice, var level])
        {
            return null;
        }

        NoiseMode? mode = (on, type, sub) switch
        {
            (0, _, _) => NoiseMode.Off,
            (1, 0, 0) or (1, 2, 0) => NoiseMode.Transparency,
            (1, 0, 1) or (1, 2, 1) or (1, 2, 2) => NoiseMode.NoiseCancelling,
            _ => null,
        };
        return mode is { } m ? new(m, voice, level) { CancellingType = type, AmbientType = ambientType } : null;
    }
}
