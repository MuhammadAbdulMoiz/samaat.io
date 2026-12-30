// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/maniacx/BudsLink @ 663e7d1428be3d7daaa96fd602c6c38a269cc2eb, src/lib/devices/edifierBuds/edifierBudsSocket.js and edifierBudsConfig.js, Copyright (c) maniacx and contributors, GPL-3.0.
// Changes: rewritten in C#; reading only (battery and the current noise mode), and only the protocol variant the X5 Pro speaks.
// The command that changes the mode is left out: upstream took it from Edifier's app and names nobody who tried it.

using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Serial;

public sealed record EdifierMessage(byte Command, byte[] Payload);

/// <summary>
/// Edifier's version 2 frame: <c>AA EC command length(2) payload sum</c>, answered with <c>BB</c> or <c>CC</c> in
/// front. Every payload byte is XORed with A5; the last byte is the sum of all before it.
/// </summary>
internal static class EdifierFrame
{
    public const byte Mask = 0xA5;

    public static byte[] Ask(byte command)
    {
        byte[] frame = [0xAA, 0xEC, command, 0x00, 0x00];
        return [.. frame, Sum(frame)];
    }

    public static byte Sum(ReadOnlySpan<byte> bytes)
    {
        byte sum = 0;
        foreach (var b in bytes)
        {
            sum += b;
        }

        return sum;
    }
}

internal sealed class EdifierReader : IFrameReader<EdifierMessage>
{
    private const int LongestPayload = 1024;

    private readonly List<byte> _buffer = [];

    public IReadOnlyList<EdifierMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<EdifierMessage>();
        var at = 0;
        while (_buffer.Count - at >= 6)
        {
            var length = (_buffer[at + 3] << 8) | _buffer[at + 4];
            if (_buffer[at] is not (0xBB or 0xCC) || length > LongestPayload)
            {
                at++;
                continue;
            }

            if (_buffer.Count - at < length + 6)
            {
                break;
            }

            var frame = _buffer.GetRange(at, length + 6).ToArray();
            if (EdifierFrame.Sum(frame.AsSpan(..^1)) != frame[^1])
            {
                at++;
                continue;
            }

            messages.Add(new EdifierMessage(frame[2], frame[5..^1].Select(b => (byte)(b ^ EdifierFrame.Mask)).ToArray()));
            at += length + 6;
        }

        _buffer.RemoveRange(0, at);
        return messages;
    }
}

/// <summary>Edifier X5 Pro: left, right and case battery, and the current noise mode.</summary>
public sealed class EdifierDriver : SerialDriver<EdifierMessage>
{
    public const string DriverId = "edifier";

    internal const string X5Pro = "edifier.x5-pro";

    private const byte StateQuery = 0xF2;
    private const byte NoiseQuery = 0xCC;
    private const byte X5ProNoiseGroup = 0x17;

    private static readonly Guid Service = Guid.Parse("edf00000-edfe-dfed-fedf-edfedfedfedf");

    public static IReadOnlyCollection<string> EntryIds => [X5Pro];

    public override string Id => DriverId;

    public override string DisplayName => "Edifier";

    private protected override SerialPlan<EdifierMessage>? PlanFor(string entryId) =>
        !entryId.Equals(X5Pro, StringComparison.OrdinalIgnoreCase) ? null : new([Service], () => new EdifierReader(), [Ask(StateQuery)], Battery)
        {
            NoiseQuestions = [Ask(NoiseQuery)],
            Noise = m => m is { Command: NoiseQuery, Payload: [X5ProNoiseGroup, var mode, ..] }
                ? mode switch { 1 => NoiseMode.NoiseCancelling, 2 => NoiseMode.Transparency, 3 => NoiseMode.Off, _ => null }
                : null,
        };

    // Which earbud holds the link, then left, right and case, then one charging flag for all of them.
    private static IReadOnlyList<BatteryReading>? Battery(EdifierMessage m, DateTimeOffset now) =>
        m is { Command: StateQuery, Payload: [_, var left, var right, var box, var charging, ..] }
            ?
            [
                Levels.Plain(BatteryComponent.Left, left, now, Charging(charging)),
                Levels.Plain(BatteryComponent.Right, right, now, Charging(charging)),
                Levels.Plain(BatteryComponent.Case, box, now),
            ]
            : null;

    private static ChargingState Charging(byte raw) => raw == 1 ? ChargingState.Charging : ChargingState.Unknown;

    private static SerialQuestion<EdifierMessage> Ask(byte command) => new(EdifierFrame.Ask(command), m => m.Command == command);
}
