// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/wasiulhaque/earlink-earfun-earbuds-controller @ d6da038b4d3fedc51e60efb7a97ee7f6c9f62056, src/protocol.rs, Copyright (c) wasiulhaque and contributors, GPL-3.0-or-later.
// Changes: rewritten in C# as an IFrameReader; frame versions 1 to 4; the length is read as 16 bits, as Sennheiser's headphones send it.

using Samaat.Core.Drivers;

namespace Samaat.Protocols.Serial;

/// <summary>One GAIA message: whose command set it belongs to, the command (or its reply), and the payload.</summary>
public sealed record GaiaMessage(ushort Vendor, ushort Command, byte[] Payload);

/// <summary>
/// Qualcomm's GAIA frame, which several brands use with their own commands:
/// <c>FF version length(2) vendor(2) command(2) payload</c>, all big-endian, with no checksum.
/// </summary>
internal static class GaiaFrame
{
    public static byte[] Encode(byte version, ushort vendor, ushort command, params ReadOnlySpan<byte> payload) =>
        [0xFF, version, (byte)(payload.Length >> 8), (byte)payload.Length, (byte)(vendor >> 8), (byte)vendor, (byte)(command >> 8), (byte)command, .. payload];
}

/// <summary>Cuts a byte stream into GAIA messages. Bytes that can't start one are skipped.</summary>
internal sealed class GaiaReader : IFrameReader<GaiaMessage>
{
    private const int HeaderLength = 8;
    private const int LongestPayload = 1024;

    private readonly List<byte> _buffer = [];

    public IReadOnlyList<GaiaMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        _buffer.AddRange(chunk);
        var messages = new List<GaiaMessage>();
        var at = 0;
        while (_buffer.Count - at >= HeaderLength)
        {
            var length = (_buffer[at + 2] << 8) | _buffer[at + 3];
            if (_buffer[at] != 0xFF || _buffer[at + 1] is < 1 or > 4 || length > LongestPayload)
            {
                at++;
                continue;
            }

            if (_buffer.Count - at < HeaderLength + length)
            {
                break;
            }

            messages.Add(new GaiaMessage(
                (ushort)((_buffer[at + 4] << 8) | _buffer[at + 5]),
                (ushort)((_buffer[at + 6] << 8) | _buffer[at + 7]),
                _buffer.GetRange(at + HeaderLength, length).ToArray()));
            at += HeaderLength + length;
        }

        _buffer.RemoveRange(0, at);
        return messages;
    }
}
