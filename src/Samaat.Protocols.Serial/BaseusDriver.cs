// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/elaxptr/baseus-desktop @ afa90bd436273d9e75af175b10a7871f35b1fb62, docs/protocol/bp1-ultra.md, bp1-pro-anc.md, bowie-mc1.md, bass-bc1.md and their recordings, Copyright (c) 2026 baseus_rebuild contributors, MIT.
// Changes: rewritten in C#; only the battery and, on the BP1 Ultra, the noise mode, over the serial link
// of the paired earbuds. Used only what that project recorded on the air, nothing from its reading of the Baseus app.

using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Serial;

public sealed record BaseusMessage(byte Command, byte[] Payload);

/// <summary>The short frames of most models: <c>AA command payload</c> with no length and no check. Only commands whose length was seen are read.</summary>
internal sealed class BaseusShortReader : IFrameReader<BaseusMessage>
{
    private readonly List<byte> _buffer = [];

    public static byte[] Ask(byte command) => [0xBA, command];

    public IReadOnlyList<BaseusMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<BaseusMessage>();
        while (_buffer.Count >= 2)
        {
            var payload = _buffer[0] == 0xAA ? PayloadLength(_buffer[1]) : null;
            if (payload is not { } length)
            {
                // Where the next frame starts can't be told, so the rest goes; the next chunk starts afresh.
                _buffer.Clear();
                break;
            }

            if (_buffer.Count < 2 + length)
            {
                break;
            }

            messages.Add(new BaseusMessage(_buffer[1], [.. _buffer.GetRange(2, length)]));
            _buffer.RemoveRange(0, 2 + length);
        }

        return messages;
    }

    private static int? PayloadLength(byte command) => command switch
    {
        0x02 => 4,
        0x19 => 5,
        0x21 => 3,
        0x27 => 2,
        0x23 or 0x24 or 0x30 or 0x36 or 0x42 or 0x53 or 0x54 => 1,
        _ => null,
    };
}

/// <summary>The BP1 Ultra's frames: <c>78 9C length(2) 02 kind n command payload check(2)</c>, high byte first; the check is CRC-16/MODBUS.</summary>
internal sealed class BaseusCheckedReader : IFrameReader<BaseusMessage>
{
    private const int Shortest = 10;
    private const int Longest = 512;

    private readonly List<byte> _buffer = [];

    public static byte[] Ask(byte command) => Encode(0x01, command);

    public static byte[] Set(byte command, params ReadOnlySpan<byte> payload) => Encode(0x03, command, payload);

    private static byte[] Encode(byte kind, byte command, params ReadOnlySpan<byte> payload)
    {
        byte[] frame = [0x78, 0x9C, 0x00, (byte)(Shortest + payload.Length), 0x02, kind, (byte)(payload.Length + 1), command, .. payload];
        var check = Check(frame);
        return [.. frame, (byte)(check >> 8), (byte)check];
    }

    public IReadOnlyList<BaseusMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<BaseusMessage>();
        var at = 0;
        while (_buffer.Count - at >= Shortest)
        {
            var length = (_buffer[at + 2] << 8) | _buffer[at + 3];
            if (_buffer[at] != 0x78 || _buffer[at + 1] != 0x9C || length is < Shortest or > Longest)
            {
                at++;
                continue;
            }

            if (_buffer.Count - at < length)
            {
                break;
            }

            var frame = _buffer.GetRange(at, length).ToArray();
            if (Check(frame.AsSpan(..^2)) != ((frame[^2] << 8) | frame[^1]) || frame[6] != length - 9)
            {
                at++;
                continue;
            }

            messages.Add(new BaseusMessage(frame[7], frame[8..^2]));
            at += length;
        }

        _buffer.RemoveRange(0, at);
        return messages;
    }

    private static ushort Check(ReadOnlySpan<byte> bytes)
    {
        ushort crc = 0xFFFF;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
            }
        }

        return crc;
    }
}

/// <summary>
/// Baseus earbuds. They also answer over Bluetooth LE at an address of their own, but the serial link of the paired
/// address says the same and can't lead to someone else's.
/// </summary>
public sealed class BaseusDriver : SerialDriver<BaseusMessage>
{
    public const string DriverId = "baseus";

    internal const string Bp1Pro = "baseus.bass-bp1-pro";
    internal const string Bp1Ultra = "baseus.bass-bp1-ultra";
    internal const string BassBc1 = "baseus.bass-bc1";
    internal const string BowieMc1 = "baseus.bowie-mc1";

    private const byte Everything = 0x01;
    private const byte Buds = 0x02;
    private const byte Case = 0x27;
    private const byte Noise = 0x33;
    private const byte SetNoiseMode = 0x34;
    private const byte UltraEverything = 0xFF;
    private const byte StrongestCancelling = 0x05;
    private const byte AllSound = 0x01;

    public static IReadOnlyCollection<string> EntryIds => [Bp1Pro, Bp1Ultra, BassBc1, BowieMc1];

    public override string Id => DriverId;

    public override string DisplayName => "Baseus";

    private protected override SerialPlan<BaseusMessage>? PlanFor(string entryId) => entryId switch
    {
        // The case tells its level only in the answer to "everything", which these two were seen to give.
        BowieMc1 => new([SerialPort], () => new BaseusShortReader(), [Ask(Buds, Buds), Ask(Everything, Case)], ReadBattery),
        Bp1Ultra => UltraPlan(),
        Bp1Pro or BassBc1 => new([SerialPort], () => new BaseusShortReader(), [Ask(Buds, Buds)], ReadBattery),
        _ => null,
    };

    private static SerialPlan<BaseusMessage> UltraPlan()
    {
        // The answer names the kind of cancelling and of transparency used last, also while they are off.
        byte cancelling = StrongestCancelling;
        byte transparency = AllSound;

        NoiseMode? ReadNoise(BaseusMessage m)
        {
            if (m is not { Command: Noise, Payload: [var mode, var lastCancelling, var lastTransparency, ..] })
            {
                return null;
            }

            cancelling = lastCancelling is >= 0x01 and <= 0x05 or >= 0x65 and <= 0x68 or 0x6C ? lastCancelling : cancelling;
            transparency = lastTransparency is 0x01 or 0x02 ? lastTransparency : transparency;
            return mode switch
            {
                0 => NoiseMode.Off,
                1 => NoiseMode.NoiseCancelling,
                2 => NoiseMode.Transparency,
                _ => null,
            };
        }

        return new([SerialPort], () => new BaseusCheckedReader(), [AskChecked(Buds, Buds), AskChecked(UltraEverything, Case)], ReadBattery)
        {
            NoiseQuestions = [AskChecked(Noise, Noise)],
            Noise = ReadNoise,
            SetNoise = mode =>
            [
                new(mode switch
                {
                    NoiseMode.NoiseCancelling => BaseusCheckedReader.Set(SetNoiseMode, 0x01, cancelling),
                    NoiseMode.Transparency => BaseusCheckedReader.Set(SetNoiseMode, 0x02, transparency),
                    _ => BaseusCheckedReader.Set(SetNoiseMode, 0x00, 0xFF),
                }, m => m.Command == SetNoiseMode),
            ],
        };
    }

    private static SerialQuestion<BaseusMessage> Ask(byte command, byte answer) => new(BaseusShortReader.Ask(command), m => m.Command == answer);

    private static SerialQuestion<BaseusMessage> AskChecked(byte command, byte answer) => new(BaseusCheckedReader.Ask(command), m => m.Command == answer);

    private static IReadOnlyList<BatteryReading>? ReadBattery(BaseusMessage message, DateTimeOffset now) => message switch
    {
        // 00 and 01 say which side a level belongs to. A bud in the case reports 0.
        { Command: Buds, Payload: [var left, 0x00, var right, 0x01] } =>
            [Levels.Plain(BatteryComponent.Left, left, now), Levels.Plain(BatteryComponent.Right, right, now)],
        { Command: Case, Payload: [var level, var charging] } =>
            [Levels.Plain(BatteryComponent.Case, level, now, charging == 0 ? ChargingState.NotCharging : ChargingState.Charging)],
        _ => null,
    };
}
