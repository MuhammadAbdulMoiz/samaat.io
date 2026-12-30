// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.InteropServices;
using Samaat.Core.Drivers;

namespace Samaat.Protocols.Serial;

/// <summary>
/// Puts messages back together from LE notifications. A message starts at the start of a notification and may run on
/// into the next ones; anything that doesn't start like a message is dropped rather than searched for one.
/// </summary>
internal abstract class NotificationReader<TMessage> : IFrameReader<TMessage>
{
    private const int LongestFrame = 1024;

    private readonly List<byte> _buffer = [];

    /// <summary>The bytes every message starts with.</summary>
    protected abstract ReadOnlySpan<byte> Start { get; }

    /// <summary>The whole length of the message at the front of <paramref name="bytes"/>; null while that can't be told yet.</summary>
    protected abstract int? LengthOf(ReadOnlySpan<byte> bytes);

    protected abstract IEnumerable<TMessage> Parse(byte[] frame);

    public IReadOnlyList<TMessage> Feed(ReadOnlySpan<byte> chunk)
    {
        if (chunk.StartsWith(Start))
        {
            // A new message: whatever was still waiting for its end was cut off.
            _buffer.Clear();
        }

        _buffer.AddRange(chunk);
        var messages = new List<TMessage>();
        while (_buffer.Count >= Start.Length)
        {
            var bytes = CollectionsMarshal.AsSpan(_buffer);
            if (!bytes.StartsWith(Start))
            {
                _buffer.Clear();
                break;
            }

            var length = LengthOf(bytes);
            if (length > LongestFrame)
            {
                _buffer.Clear();
                break;
            }

            if (length is not { } whole || _buffer.Count < whole)
            {
                break;
            }

            var frame = bytes[..whole].ToArray();
            _buffer.RemoveRange(0, whole);
            messages.AddRange(Parse(frame));
        }

        return messages;
    }
}
