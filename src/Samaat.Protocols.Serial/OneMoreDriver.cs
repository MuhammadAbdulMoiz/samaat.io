// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/jfexyz/1MAS @ a942999a96a36dff875ff0aceb591310864126b4, Sources/UnoMasKit/Frame.swift and Command.swift, Copyright (c) 2026 J. Felix Etcetera, MIT.
// Changes: rewritten in C#; reading only (battery and the current noise mode).

using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Serial;

public sealed record OneMoreMessage(ushort Command, byte[] Payload);

/// <summary>1MORE's frame: <c>11 01 command(2) length(2) number(2) check payload</c>, answered with <c>01 01</c> in front. The check byte is the XOR of the eight before it.</summary>
internal static class OneMoreFrame
{
    public static byte[] Ask(ushort command, ushort number)
    {
        byte[] header = [0x11, 0x01, (byte)(command >> 8), (byte)command, 0x00, 0x00, (byte)(number >> 8), (byte)number];
        return [.. header, Check(header)];
    }

    public static byte Check(ReadOnlySpan<byte> header)
    {
        byte check = 0;
        foreach (var b in header)
        {
            check ^= b;
        }

        return check;
    }
}

internal sealed class OneMoreReader : IFrameReader<OneMoreMessage>
{
    private const int HeaderLength = 9;
    private const int LongestPayload = 1024;

    private readonly List<byte> _buffer = [];

    public IReadOnlyList<OneMoreMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<OneMoreMessage>();
        var at = 0;
        while (_buffer.Count - at >= HeaderLength)
        {
            var header = _buffer.GetRange(at, 8).ToArray();
            var length = (header[4] << 8) | header[5];
            if (header[0] is not (0x01 or 0x11) || length > LongestPayload || OneMoreFrame.Check(header) != _buffer[at + 8])
            {
                at++;
                continue;
            }

            if (_buffer.Count - at < HeaderLength + length)
            {
                break;
            }

            messages.Add(new OneMoreMessage((ushort)((header[2] << 8) | header[3]), _buffer.GetRange(at + HeaderLength, length).ToArray()));
            at += HeaderLength + length;
        }

        _buffer.RemoveRange(0, at);
        return messages;
    }
}

/// <summary>1MORE SonoFlow and SonoFlow S: one battery level and the current noise mode.</summary>
public sealed class OneMoreDriver : SerialDriver<OneMoreMessage>
{
    public const string DriverId = "1more";

    /// <summary>The SonoFlow, and the SonoFlow S, which answers the same two questions.</summary>
    private static readonly string[] Models = ["1more.sonoflow", "1more.sonoflow-s"];

    private const ushort DeviceInfo = 0x004E;
    private const ushort NoiseQuery = 0x005F;

    public static IReadOnlyCollection<string> EntryIds => Models;

    public override string Id => DriverId;

    public override string DisplayName => "1MORE";

    private protected override SerialPlan<OneMoreMessage>? PlanFor(string entryId) =>
        !Models.Contains(entryId, StringComparer.OrdinalIgnoreCase) ? null : new(
            [SerialPort],
            () => new OneMoreReader(),
            [Ask(DeviceInfo, 1)],
            // Which side leads, a three-part version, then the level; headphones use the left earbud's fields.
            (m, now) => m is { Command: DeviceInfo, Payload: [_, _, _, _, var level, ..] } ? [Levels.Plain(BatteryComponent.Combined, level, now)] : null)
        {
            NoiseQuestions = [Ask(NoiseQuery, 2)],
            Noise = m => m is { Command: NoiseQuery, Payload: [var mode, ..] }
                ? mode switch { 0 => NoiseMode.Off, 1 => NoiseMode.NoiseCancelling, 3 => NoiseMode.Transparency, _ => null }
                : null,
        };

    private static SerialQuestion<OneMoreMessage> Ask(ushort command, ushort number) => new(OneMoreFrame.Ask(command, number), m => m.Command == command);
}
