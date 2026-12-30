// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.CompilerServices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Drivers;
using Samaat.Transport;

namespace Samaat.Protocols.Serial;

/// <summary>
/// Where a model's questions go over Bluetooth LE. <see cref="LooksLike"/> gets an advert and the paired device's
/// name; <see cref="Names"/> says whether the advert itself carries the paired address.
/// </summary>
internal sealed record LowEnergyPorts(Guid Service, Guid Write, Guid Notify, Func<LowEnergyAdvert, string, bool> LooksLike)
{
    public bool WriteWithoutResponse { get; init; }

    public Func<LowEnergyAdvert, ulong, bool> Names { get; init; } = (_, _) => false;

    /// <summary>A battery value the earbuds keep beside the command channel, and the frame it is turned into.</summary>
    public GattValue? Value { get; init; }
}

/// <summary>A readable characteristic that stands in for a command: writing <paramref name="Ask"/> reads it instead, and what it holds arrives as <paramref name="Frame"/>.</summary>
internal sealed record GattValue(Guid Characteristic, byte[] Ask, Func<byte[], byte[]> Frame);

/// <summary>
/// A <see cref="SerialDriver{TMessage}"/> for earbuds that answer over Bluetooth LE, many of them only at an LE address
/// of their own. It tries the paired address first, then listens for that address.
///
/// Other people's earbuds advertise too, so what it finds has to be shown to be the paired pair: the advert carries the
/// paired address, or the earbuds answer with it. When a model tells neither, only a single one close by is taken.
/// </summary>
public abstract class LowEnergyDriver<TMessage> : SerialDriver<TMessage>
    where TMessage : class
{
    /// <summary>Weaker than this is more likely across the room than in someone's ears. A rule of thumb, used only when nothing better tells.</summary>
    internal const int CloseBy = -75;

    // Windows can wait much longer than this for an address nobody answers at.
    private static readonly TimeSpan ConnectLimit = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ListenFor = TimeSpan.FromSeconds(3);

    // Each try takes the control link away from whoever has it, so not every pair in a full train is tried.
    private const int MostTries = 3;

    private protected LowEnergyDriver()
    {
    }

    public override TimeSpan? OpenBudget => TimeSpan.FromSeconds(14);

    /// <summary>Null when the driver doesn't know the entry.</summary>
    private protected abstract LowEnergyPorts? PortsFor(string entryId);

    private protected override async IAsyncEnumerable<SerialWay> WaysAsync(DriverContext context, SerialPlan<TMessage> plan, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (PortsFor(context.Entry.Id) is not { } ports)
        {
            yield break;
        }

        if (context.Transports.Gatt is { } gatt
            && await WithinLimitAsync(ct => GattChannel.OpenAsync(gatt, null, ports, ct), context.Time, cancellationToken) is { } direct)
        {
            yield return new SerialWay(direct, Ownership.Paired);
        }

        // Without the paired address nothing found nearby could be told from a stranger's.
        if (context.Transports.Address is not { } paired)
        {
            yield break;
        }

        var name = context.Signals.Name;
        bool IsNamed(LowEnergyAdvert advert) => ports.LooksLike(advert, name) && ports.Names(advert, paired);
        var heard = await QuietlyAsync(() => ListenAsync(context.Transports, IsNamed, cancellationToken), cancellationToken);
        var candidates = (heard ?? []).Where(a => ports.LooksLike(a, name)).OrderByDescending(IsNamed).ThenByDescending(a => a.SignalStrength).ToList();
        SamaatLog.Info(Id, $"Listening found {candidates.Count} of this model among {heard?.Count ?? 0} devices nearby");
        if (candidates.Exists(IsNamed))
        {
            candidates.RemoveAll(a => !IsNamed(a));
        }

        foreach (var advert in candidates.Take(MostTries))
        {
            var ownership = IsNamed(advert) ? Ownership.Paired
                : candidates.Count == 1 && advert.SignalStrength >= CloseBy ? Ownership.OnlyOneClose
                : Ownership.Unknown;
            if (ownership == Ownership.Unknown && plan.WhoAreYou is null)
            {
                SamaatLog.Info(Id, "Couldn't tell whether the earbuds nearby are the paired ones, so they were left alone");
                yield break;
            }

            if (await WithinLimitAsync(ct => ConnectAsync(context.Transports, advert, ports, ct), context.Time, cancellationToken) is { } channel)
            {
                yield return new SerialWay(channel, ownership);
            }
        }
    }

    private static async Task<IReadOnlyList<LowEnergyAdvert>?> ListenAsync(IDeviceTransports transports, Func<LowEnergyAdvert, bool> enough, CancellationToken cancellationToken) =>
        await transports.ListenAsync(ListenFor, enough, cancellationToken);

    private static async Task<GattChannel?> ConnectAsync(IDeviceTransports transports, LowEnergyAdvert advert, LowEnergyPorts ports, CancellationToken cancellationToken)
    {
        if (await transports.ConnectAsync(advert, cancellationToken) is not { } link)
        {
            return null;
        }

        try
        {
            if (await GattChannel.OpenAsync(link, link, ports, cancellationToken) is { } channel)
            {
                return channel;
            }
        }
        catch (Exception)
        {
            await link.DisposeAsync();
            throw;
        }

        await link.DisposeAsync();
        return null;
    }

    private async Task<GattChannel?> WithinLimitAsync(Func<CancellationToken, Task<GattChannel?>> open, TimeProvider time, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(ConnectLimit, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        return await QuietlyAsync(() => open(linked.Token), cancellationToken);
    }
}

/// <summary>A pair of LE characteristics, one to write to and one that notifies, used as if they were a serial link. Each notification is one chunk.</summary>
internal sealed class GattChannel : IRfcommChannel
{
    private readonly IGattCharacteristic _write;
    private readonly LowEnergyPorts _ports;
    private readonly IAsyncDisposable? _link;
    private readonly RfcommReceiveBuffer _received;
    private readonly List<IAsyncDisposable> _subscriptions = [];
    private IGattCharacteristic? _value;
    private int _disposed;

    private GattChannel(IGattCharacteristic write, LowEnergyPorts ports, IAsyncDisposable? link)
    {
        _write = write;
        _ports = ports;
        _link = link;
        _received = new RfcommReceiveBuffer(this);
    }

    public Guid ServiceUuid => _ports.Service;

    // LE stacks here don't report a dropped link; the next question then simply gets no answer.
    public bool IsClosed => Volatile.Read(ref _disposed) == 1;

    public event EventHandler<ReadOnlyMemory<byte>>? Received
    {
        add => _received.Add(value!);
        remove => _received.Remove(value!);
    }

    public event EventHandler? Closed;

    /// <summary>Null when the device doesn't have the model's service. On success the channel owns <paramref name="link"/>.</summary>
    public static async Task<GattChannel?> OpenAsync(IGattClient gatt, IAsyncDisposable? link, LowEnergyPorts ports, CancellationToken cancellationToken)
    {
        if ((await gatt.GetServicesAsync(ports.Service, cancellationToken)).FirstOrDefault() is not { } service)
        {
            return null;
        }

        var write = (await service.GetCharacteristicsAsync(ports.Write, cancellationToken)).FirstOrDefault(c => c.CanWrite);
        var notify = (await service.GetCharacteristicsAsync(ports.Notify, cancellationToken)).FirstOrDefault(c => c.CanNotify);
        if (write is null || notify is null)
        {
            return null;
        }

        var channel = new GattChannel(write, ports, link);
        try
        {
            channel._subscriptions.Add(await notify.SubscribeAsync(value => channel._received.Publish(value), cancellationToken));
            if (ports.Value is { } kept && (await service.GetCharacteristicsAsync(kept.Characteristic, cancellationToken)).FirstOrDefault(c => c.CanRead) is { } value)
            {
                channel._value = value;
                if (value.CanNotify)
                {
                    channel._subscriptions.Add(await value.SubscribeAsync(bytes => channel._received.Publish(kept.Frame(bytes)), cancellationToken));
                }
            }

            return channel;
        }
        catch (Exception)
        {
            await channel.UnsubscribeAsync();
            throw;
        }
    }

    public async Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        if (_value is not null && _ports.Value is { } kept && data.Span.SequenceEqual(kept.Ask) && await _value.ReadAsync(cancellationToken) is { Length: > 0 } bytes)
        {
            _received.Publish(kept.Frame(bytes));
            return;
        }

        if (!await _write.WriteAsync(data, _ports.WriteWithoutResponse, cancellationToken))
        {
            throw new IOException("The earbuds didn't take the message.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        await UnsubscribeAsync();
        if (_link is not null)
        {
            await _link.DisposeAsync();
        }

        Closed?.Invoke(this, EventArgs.Empty);
    }

    private async Task UnsubscribeAsync()
    {
        foreach (var subscription in _subscriptions)
        {
            try
            {
                await subscription.DisposeAsync();
            }
            catch (Exception ex)
            {
                // The earbuds may be gone already.
                SamaatLog.Info("Bluetooth LE", "Couldn't unsubscribe", ex);
            }
        }

        _subscriptions.Clear();
    }
}
