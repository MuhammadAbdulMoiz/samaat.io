// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/spizganed/QuickBuds @ 4c593a31a89005b0e9c334776f374cc2390a06bc, core/src/wire.rs and docs/OPPO-PROTOCOL.md sections 2 and 3, Copyright (C) 2026 spizganed, GPL-3.0-or-later.
// Changes: rewritten in C# onto Samaat.Transport (IRfcommChannel) and Samaat.Core features; reading only.

using System.Buffers.Binary;
using Samaat.Core.Drivers;

namespace Samaat.Protocols.Oppo;

/// <summary>One message, whole or joined from slices. A reply's command is the request's with bit 15 set.</summary>
internal sealed record OppoMessage(ushort Command, byte Sequence, byte[] Payload);

/// <summary>
/// <c>AA, length (LEB128, everything after it), slice, 00, command (LE), sequence, payload length (LE), payload</c>. No
/// checksum.
/// </summary>
internal static class OppoFrame
{
    public const byte Start = 0xAA;

    /// <summary>Encodes a message that fits one frame; everything Samaat sends is far shorter than the limit.</summary>
    public static byte[] Encode(ushort command, byte sequence, ReadOnlySpan<byte> payload)
    {
        const int header = 7;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(payload.Length, 0x7F - header);

        var frame = new byte[2 + header + payload.Length];
        frame[0] = Start;
        frame[1] = (byte)(header + payload.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(4), command);
        frame[6] = sequence;
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(7), (ushort)payload.Length);
        payload.CopyTo(frame.AsSpan(9));
        return frame;
    }
}

/// <summary>Splits the byte stream into messages: skips noise, joins slices, and never buffers more than one longest frame plus its slices.</summary>
internal sealed class OppoReader : IFrameReader<OppoMessage>
{
    private const int MaxLength = 4096;
    private const int MaxLengthBytes = 3;
    private const byte First = 1;
    private const byte Middle = 2;
    private const byte Last = 3;

    /// <summary>Set on a whole message the device sends unasked; bytes after the payload are then a trailer.</summary>
    private const byte PushFlag = 0x08;

    private readonly List<byte> _buffer = [];
    private List<byte>? _slices;

    public IReadOnlyList<OppoMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<OppoMessage>();
        while (true)
        {
            var start = _buffer.IndexOf(OppoFrame.Start);
            _buffer.RemoveRange(0, start < 0 ? _buffer.Count : start);
            if (_buffer.Count < 2)
            {
                return messages;
            }

            var (length, lengthBytes) = ReadLength();
            if (lengthBytes == 0)
            {
                if (_buffer.Count <= MaxLengthBytes)
                {
                    return messages;
                }

                _buffer.RemoveAt(0);
                continue;
            }

            if (length is < 2 or > MaxLength)
            {
                _buffer.RemoveAt(0);
                continue;
            }

            var end = 1 + lengthBytes + length;
            if (_buffer.Count < end)
            {
                return messages;
            }

            var body = _buffer.GetRange(1 + lengthBytes, length);
            _buffer.RemoveRange(0, end);
            if (Read(body) is { } message)
            {
                messages.Add(message);
            }
        }
    }

    /// <summary>The length and the bytes it takes, or zero bytes while it is incomplete.</summary>
    private (int Length, int Bytes) ReadLength()
    {
        var length = 0;
        for (var i = 0; i < MaxLengthBytes && i + 1 < _buffer.Count; i++)
        {
            length |= (_buffer[i + 1] & 0x7F) << (7 * i);
            if ((_buffer[i + 1] & 0x80) == 0)
            {
                return (length, i + 1);
            }
        }

        return (0, 0);
    }

    /// <summary>One frame after its length: slice, 00, then the message, or in a slice a counter and a part of the message.</summary>
    private OppoMessage? Read(List<byte> body)
    {
        switch (body[0])
        {
            case 0 or PushFlag:
                return Parse(body.Skip(2).ToArray());
            case First when body.Count >= 3:
                _slices = body.GetRange(3, body.Count - 3);
                return null;
            case Middle when body.Count >= 3 && _slices?.Count <= ushort.MaxValue:
                _slices.AddRange(body.Skip(3));
                return null;
            case Last when body.Count >= 3 && _slices is not null:
                var whole = _slices.Concat(body.Skip(3)).ToArray();
                _slices = null;
                return Parse(whole);
            default:
                return null;
        }
    }

    private static OppoMessage? Parse(byte[] message)
    {
        const int header = 5;
        if (message.Length < header)
        {
            return null;
        }

        var length = Math.Min(BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(3)), message.Length - header);
        return new OppoMessage(BinaryPrimitives.ReadUInt16LittleEndian(message), message[2], message.AsSpan(header, length).ToArray());
    }
}
