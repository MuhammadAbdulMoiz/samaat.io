namespace Samaat.Transport;

/// <summary>
/// A Bluetooth Classic RFCOMM channel to a vendor service on a paired device. Most earbud control
/// protocols run over one of these (docs/PLAN.md §1). Codecs only see bytes.
/// </summary>
public interface IRfcommChannel : IAsyncDisposable
{
    Guid ServiceUuid { get; }

    /// <summary>True once <see cref="Closed"/> has been raised, so a late subscriber can tell it missed the event.</summary>
    bool IsClosed { get; }

    Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default);

    /// <summary>
    /// Raised for each chunk read from the channel. Chunks aren't frames: codecs reassemble. Any thread.
    /// Chunks that arrived before the first subscriber are replayed to it, in order, before any later chunk
    /// (see <see cref="RfcommReceiveBuffer"/>); handlers are never called concurrently.
    /// </summary>
    event EventHandler<ReadOnlyMemory<byte>>? Received;

    /// <summary>Raised once when the remote side closes or the link drops.</summary>
    event EventHandler? Closed;
}

/// <summary>Opens transports to one device. Platforms implement it; drivers ask for what their protocol needs.</summary>
public interface IDeviceTransports
{
    /// <summary>Returns null when the device doesn't expose that service or it can't be opened.</summary>
    Task<IRfcommChannel?> OpenRfcommAsync(Guid serviceUuid, CancellationToken cancellationToken = default);

    /// <summary>Opens RFCOMM by channel number, for services with no SDP record the platform lists. Null when the platform can't or the channel won't open.</summary>
    Task<IRfcommChannel?> OpenRfcommChannelAsync(byte channel, CancellationToken cancellationToken = default) => Task.FromResult<IRfcommChannel?>(null);

    /// <summary>The BLE side of the same physical device, if there is one.</summary>
    IGattClient? Gatt { get; }

    /// <summary>The paired device's own Bluetooth address, to check that something found nearby is really it. Null when unknown.</summary>
    ulong? Address => null;

    /// <summary>
    /// Listens for LE devices nearby, for at most <paramref name="duration"/>, and returns one advert per address.
    /// <paramref name="enough"/> sees each advert as it fills up and ends the listening when it returns true.
    /// Empty when the platform can't listen, may not, or the paired device isn't connected.
    /// </summary>
    Task<IReadOnlyList<LowEnergyAdvert>> ListenAsync(TimeSpan duration, Func<LowEnergyAdvert, bool> enough, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<LowEnergyAdvert>>([]);

    /// <summary>Connects to a device <see cref="ListenAsync"/> found. Null when it doesn't answer.</summary>
    Task<ILowEnergyLink?> ConnectAsync(LowEnergyAdvert advert, CancellationToken cancellationToken = default) => Task.FromResult<ILowEnergyLink?>(null);
}
