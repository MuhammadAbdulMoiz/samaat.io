// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/karem505/omarchy-oraimo-freepods @ 2a21d85220d1028f96bcbcf74955cbf5bcbf9f85, scripts/freepods-ctl and docs/PROTOCOL.md, Copyright (c) 2026 Abo-Elmakarem Shohoud, MIT.
// Changes: rewritten in C#; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Serial;

/// <summary>One message of Bluetrum's "AB Mate" protocol, its fragments already joined.</summary>
public sealed record AbMateMessage(byte Command, byte Type, byte[] Payload)
{
    internal const byte DeviceInfo = 0x27;
    internal const byte Changed = 0x28;

    /// <summary>The value of one info item, from a device info reply or a change the earbuds announced; null when the message doesn't hold it.</summary>
    internal byte[]? Item(byte id)
    {
        if (Command is not (DeviceInfo or Changed) || Type is not (AbMateFrame.Reply or AbMateFrame.Announcement))
        {
            return null;
        }

        var rest = Payload.AsSpan();
        while (rest.Length >= 2 && rest.Length >= 2 + rest[1])
        {
            if (rest[0] == id)
            {
                return rest.Slice(2, rest[1]).ToArray();
            }

            rest = rest[(2 + rest[1])..];
        }

        return null;
    }
}

/// <summary>AB Mate's frame: <c>number command type fragment length payload</c>, with no check byte. The fragment byte holds the last fragment's index, then this one's.</summary>
internal static class AbMateFrame
{
    public const byte Request = 1;
    public const byte Reply = 2;
    public const byte Announcement = 3;

    /// <summary>Asks for info items: each id is followed by a zero length.</summary>
    public static byte[] AskInfo(byte number, params byte[] ids) =>
        Encode(number, AbMateMessage.DeviceInfo, [.. ids.SelectMany(id => new byte[] { id, 0x00 })]);

    public static byte[] Encode(byte number, byte command, params ReadOnlySpan<byte> payload) =>
        [number, command, Request, 0x00, (byte)payload.Length, .. payload];
}

internal sealed class AbMateReader : IFrameReader<AbMateMessage>
{
    private const int HeaderLength = 5;
    private const int LongestMessage = 1024;

    private readonly List<byte> _buffer = [];
    private readonly List<byte> _joined = [];
    private (byte Command, byte Type, int Next)? _open;

    public IReadOnlyList<AbMateMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<AbMateMessage>();
        var at = 0;
        while (_buffer.Count - at >= HeaderLength)
        {
            var (number, command, type, fragment, length) = (_buffer[at], _buffer[at + 1], _buffer[at + 2], _buffer[at + 3], _buffer[at + 4]);
            var (last, index) = (fragment >> 4, fragment & 0x0F);
            if (number > 0x0F || type is < AbMateFrame.Request or > AbMateFrame.Announcement || index > last)
            {
                at++;
                continue;
            }

            if (_buffer.Count - at < HeaderLength + length)
            {
                break;
            }

            if (Join(command, type, last, index, _buffer.GetRange(at + HeaderLength, length)) is { } message)
            {
                messages.Add(message);
            }

            at += HeaderLength + length;
        }

        _buffer.RemoveRange(0, at);
        return messages;
    }

    /// <summary>Returns the message once its last fragment is here. A fragment out of order drops the whole message.</summary>
    private AbMateMessage? Join(byte command, byte type, int last, int index, List<byte> part)
    {
        if (index == 0)
        {
            _joined.Clear();
        }
        else if (_open != (command, type, index) || _joined.Count + part.Count > LongestMessage)
        {
            _open = null;
            return null;
        }

        _joined.AddRange(part);
        if (index < last)
        {
            _open = (command, type, index + 1);
            return null;
        }

        _open = null;
        return new AbMateMessage(command, type, [.. _joined]);
    }
}

/// <summary>oraimo FreePods 4, on Bluetrum's "AB Mate" protocol: both sides, the case and the noise mode.</summary>
public sealed class AbMateDriver : SerialDriver<AbMateMessage>
{
    public const string DriverId = "ab-mate";

    internal const string FreePods4 = "oraimo.freepods-4";

    private const byte Battery = 0x01;
    private const byte Noise = 0x0C;
    private const byte SetNoiseMode = 0x2C;
    private const byte LargestPacket = 0xFF;

    private static readonly BatteryComponent[] Parts = [BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case];

    public static IReadOnlyCollection<string> EntryIds => [FreePods4];

    public override string Id => DriverId;

    public override string DisplayName => "Bluetrum AB Mate";

    private protected override SerialPlan<AbMateMessage>? PlanFor(string entryId) =>
        !entryId.Equals(FreePods4, StringComparison.OrdinalIgnoreCase) ? null : new(
            [SerialPort],
            () => new AbMateReader(),
            [Ask(1, Battery)],
            (m, now) => m.Item(Battery) is { Length: > 0 } levels ? levels.Zip(Parts, (level, part) => Levels.Packed(part, level, now)).ToList() : null)
        {
            // The earbuds expect this question first; its answer only matters to a client that sends long messages.
            Hello = [Ask(0, LargestPacket)],
            NoiseQuestions = [Ask(2, Noise)],
            Noise = m => m.Item(Noise) switch
            {
                [0] => NoiseMode.Off,
                [1] => NoiseMode.NoiseCancelling,
                [2] => NoiseMode.Transparency,
                _ => null,
            },

            // Answered with 0 when it worked.
            SetNoise = mode =>
            [
                new(AbMateFrame.Encode(3, SetNoiseMode, (byte)(mode switch { NoiseMode.NoiseCancelling => 1, NoiseMode.Transparency => 2, _ => 0 })),
                    m => m is { Command: SetNoiseMode, Type: AbMateFrame.Reply },
                    m => m.Payload is not [0x00, ..]),
            ],
        };

    private static SerialQuestion<AbMateMessage> Ask(byte number, byte item) => new(AbMateFrame.AskInfo(number, item), m => m.Item(item) is not null);
}
