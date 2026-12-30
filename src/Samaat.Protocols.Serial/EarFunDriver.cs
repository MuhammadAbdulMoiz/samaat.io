// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/khajiitvaper2017/earfun-tune-pro @ 4a73304f71ff1b4cf9ba606b4d05b2aea452b33c, controller.py, Copyright (c) khajiitvaper2017, GPL-3.0-or-later.
// Ported from https://github.com/xue-yuki/earfun-linux @ 02f730dbca3f9d1d55ea980e6148d7c0370e849e, earfun_cli/protocol.py and PROTOCOL.md, Copyright (c) 2026 elamgah, MIT.
// Changes: rewritten in C#; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Serial;

/// <summary>One message of EarFun's second protocol. A reply carries the same command as the question.</summary>
public sealed record EarFunMessage(ushort Command, byte[] Payload);

/// <summary>EarFun's second frame: <c>EF command(2) length(1) payload check FE</c>. The check byte is the length plus the payload bytes.</summary>
internal static class EarFunFrame
{
    public static byte[] Ask(ushort command) => [0xEF, (byte)(command >> 8), (byte)command, 0x00, 0x00, 0xFE];

    public static byte[] Set(ushort command, byte value) => [0xEF, (byte)(command >> 8), (byte)command, 0x01, value, Check([0x01, value]), 0xFE];

    public static byte Check(ReadOnlySpan<byte> lengthAndPayload)
    {
        byte sum = 0;
        foreach (var b in lengthAndPayload)
        {
            sum += b;
        }

        return sum;
    }
}

internal sealed class EarFunReader : IFrameReader<EarFunMessage>
{
    private readonly List<byte> _buffer = [];

    public IReadOnlyList<EarFunMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<EarFunMessage>();
        var at = 0;
        while (_buffer.Count - at >= 4)
        {
            if (_buffer[at] != 0xEF)
            {
                at++;
                continue;
            }

            var length = _buffer[at + 3];
            if (_buffer.Count - at < length + 6)
            {
                break;
            }

            var body = _buffer.GetRange(at + 3, length + 1).ToArray();
            if (_buffer[at + length + 5] != 0xFE || _buffer[at + length + 4] != EarFunFrame.Check(body))
            {
                at++;
                continue;
            }

            messages.Add(new EarFunMessage((ushort)((_buffer[at + 1] << 8) | _buffer[at + 2]), body[1..]));
            at += length + 6;
        }

        _buffer.RemoveRange(0, at);
        return messages;
    }
}

/// <summary>EarFun models that don't use GAIA: battery and noise mode.</summary>
public sealed class EarFunDriver : SerialDriver<EarFunMessage>
{
    public const string DriverId = "earfun";

    private static readonly Dictionary<string, Func<SerialPlan<EarFunMessage>>> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        // One level; five noise modes, three of them noise cancelling presets.
        ["earfun.tune-pro"] = () => Plan(
            [Ask(0x1014)],
            (m, now) => m is { Command: 0x1014, Payload: [<= 100 and var level] } ? [new(BatteryComponent.Combined, level, now)] : null,
            raw => raw switch { 1 => NoiseMode.Off, 2 => NoiseMode.Transparency, 3 or 4 or 5 => NoiseMode.NoiseCancelling, _ => null },
            firstCancelling: 5),

        // Left and right in one answer, the case in another.
        ["earfun.air-pro-4i"] = () => Plan(
            [Ask(0x1014), Ask(0x1018)],
            (m, now) => m switch
            {
                { Command: 0x1014, Payload: [var left, var right] } => [Levels.Plain(BatteryComponent.Left, left, now), Levels.Plain(BatteryComponent.Right, right, now)],
                { Command: 0x1018, Payload: [var box] } => [Levels.Plain(BatteryComponent.Case, box, now)],
                _ => null,
            },
            raw => raw switch { 1 => NoiseMode.Off, 2 => NoiseMode.Transparency, 3 => NoiseMode.NoiseCancelling, _ => null },
            firstCancelling: 3),
    };

    public static IReadOnlyCollection<string> EntryIds => Table.Keys;

    public override string Id => DriverId;

    public override string DisplayName => "EarFun";

    private protected override SerialPlan<EarFunMessage>? PlanFor(string entryId) => Table.TryGetValue(entryId, out var plan) ? plan() : null;

    private static SerialPlan<EarFunMessage> Plan(SerialQuestion<EarFunMessage>[] battery, Func<EarFunMessage, DateTimeOffset, IReadOnlyList<BatteryReading>?> levels, Func<byte, NoiseMode?> mode, byte firstCancelling)
    {
        // Noise cancelling goes back to the preset the earbuds were last on.
        var cancelling = firstCancelling;
        return new([SerialPort], () => new EarFunReader(), battery, levels)
        {
            NoiseQuestions = [Ask(0x2080)],
            Noise = m =>
            {
                if (m is not { Command: 0x2080, Payload: [var raw] })
                {
                    return null;
                }

                var now = mode(raw);
                cancelling = now == NoiseMode.NoiseCancelling ? raw : cancelling;
                return now;
            },
            SetNoise = wanted => [new(EarFunFrame.Set(0x2085, wanted switch { NoiseMode.NoiseCancelling => cancelling, NoiseMode.Transparency => 2, _ => 1 }))],
        };
    }

    private static SerialQuestion<EarFunMessage> Ask(ushort command) => new(EarFunFrame.Ask(command), m => m.Command == command);
}
