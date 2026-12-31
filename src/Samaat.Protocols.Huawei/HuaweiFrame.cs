// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/melianmiko/OpenFreebuds @ d362277b14e5be3cebcf654e2d97cd1855717f55, openfreebuds/driver/huawei/package.py, utils.py and driver/generic.py, Copyright (c) melianmiko and contributors, GPL-3.0.
// Changes: rewritten in C# onto Samaat.Transport (IRfcommChannel) and Samaat.Core features; only the battery and the noise mode.

using System.Buffers.Binary;
using Samaat.Core.Drivers;

namespace Samaat.Protocols.Huawei;

/// <summary>One message: a two-byte command and its typed parameters.</summary>
internal sealed record HuaweiMessage(ushort Command, IReadOnlyDictionary<byte, byte[]> Parameters)
{
    public ReadOnlySpan<byte> this[byte type] => Parameters.GetValueOrDefault(type);
}

/// <summary><c>5A, length (BE, everything up to the checksum), 00, command (2), (type, length, value)…, CRC-16/XMODEM (BE)</c>.</summary>
internal static class HuaweiFrame
{
    public const byte Start = 0x5A;

    /// <summary>The bytes before the body: start and length.</summary>
    public const int HeaderLength = 3;

    public const int ChecksumLength = 2;

    /// <summary>A question: the command with the wanted parameters left empty.</summary>
    public static byte[] Read(ushort command, params ReadOnlySpan<byte> types)
    {
        var parameters = new byte[2 * types.Length];
        for (var i = 0; i < types.Length; i++)
        {
            parameters[2 * i] = types[i];
        }

        return Encode(command, parameters);
    }

    /// <summary>A change: the command with one parameter filled in.</summary>
    public static byte[] Change(ushort command, byte type, params ReadOnlySpan<byte> value) => Encode(command, [type, (byte)value.Length, .. value]);

    private static byte[] Encode(ushort command, ReadOnlySpan<byte> parameters)
    {
        var length = 3 + parameters.Length;
        var frame = new byte[HeaderLength + length + ChecksumLength];
        frame[0] = Start;
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(1), (ushort)length);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4), command);
        parameters.CopyTo(frame.AsSpan(6));
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(HeaderLength + length), Crc(frame.AsSpan(0, HeaderLength + length)));
        return frame;
    }

    public static ushort Crc(ReadOnlySpan<byte> data)
    {
        ushort crc = 0;
        foreach (var b in data)
        {
            crc ^= (ushort)(b << 8);
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (ushort)((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1);
            }
        }

        return crc;
    }

    /// <summary>The message in a frame whose checksum was checked, or null when its parameters don't fit it.</summary>
    public static HuaweiMessage? Parse(ReadOnlySpan<byte> frame)
    {
        var parameters = new Dictionary<byte, byte[]>();
        var rest = frame[(HeaderLength + 3)..^ChecksumLength];
        while (!rest.IsEmpty)
        {
            if (rest.Length < 2 || rest.Length < 2 + rest[1])
            {
                return null;
            }

            parameters[rest[0]] = rest.Slice(2, rest[1]).ToArray();
            rest = rest[(2 + rest[1])..];
        }

        return new HuaweiMessage(BinaryPrimitives.ReadUInt16BigEndian(frame[4..]), parameters);
    }
}

/// <summary>Splits the byte stream into messages: skips noise, checks the checksum, and buffers one longest frame at most.</summary>
internal sealed class HuaweiReader : IFrameReader<HuaweiMessage>
{
    private const int MinLength = 3;
    private const int MaxLength = 4096;

    private readonly List<byte> _buffer = [];

    public IReadOnlyList<HuaweiMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<HuaweiMessage>();
        while (true)
        {
            var start = _buffer.IndexOf(HuaweiFrame.Start);
            _buffer.RemoveRange(0, start < 0 ? _buffer.Count : start);
            if (_buffer.Count < HuaweiFrame.HeaderLength)
            {
                return messages;
            }

            var length = (_buffer[1] << 8) | _buffer[2];
            var total = HuaweiFrame.HeaderLength + length + HuaweiFrame.ChecksumLength;
            if (length is >= MinLength and <= MaxLength && _buffer.Count < total)
            {
                return messages;
            }

            if (length is < MinLength or > MaxLength || !TryTake(total, out var frame))
            {
                _buffer.RemoveAt(0);
                continue;
            }

            if (HuaweiFrame.Parse(frame) is { } message)
            {
                messages.Add(message);
            }
        }
    }

    private bool TryTake(int total, out byte[] frame)
    {
        frame = _buffer.GetRange(0, total).ToArray();
        if (HuaweiFrame.Crc(frame.AsSpan(0, total - 2)) != BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(total - 2)))
        {
            return false;
        }

        _buffer.RemoveRange(0, total);
        return true;
    }
}
