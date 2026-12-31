using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Samaat.Handoff.Bluetooth;

namespace Samaat.Handoff.Tests;

/// <summary>The air between the two devices: who listens where, and whether they're in range. Bytes run over loopback.</summary>
internal sealed class FakeAir
{
    private readonly ConcurrentDictionary<string, Action<BluetoothConnection>> _listening = new();
    private readonly ConcurrentBag<Stream> _open = [];

    public bool InRange { get; set; } = true;

    public int Connections { get; private set; }

    public FakeBluetooth Device(string address, bool tellsItsAddress) => new(this, address, tellsItsAddress);

    public bool IsListening(string address) => _listening.ContainsKey(address);

    /// <summary>Walks out of range: every open connection drops, and new ones fail.</summary>
    public void WalkAway()
    {
        InRange = false;
        DropConnections();
    }

    public void DropConnections()
    {
        while (_open.TryTake(out var stream))
        {
            stream.Dispose();
        }
    }

    public async Task<Stream> ConnectAsync(string from, string to, CancellationToken ct)
    {
        await Task.Delay(20, ct);
        if (!InRange || !_listening.TryGetValue(to, out var connected))
        {
            throw new IOException("read failed, socket might closed or timeout");
        }

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var client = new TcpClient();
        var accept = listener.AcceptTcpClientAsync(ct);
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint, ct);
        var server = await accept;
        _open.Add(client.GetStream());
        _open.Add(server.GetStream());
        Connections++;
        connected(new BluetoothConnection(server.GetStream(), from));
        return client.GetStream();
    }

    public async Task ListenAsync(string address, Action<BluetoothConnection> connected, CancellationToken ct)
    {
        _listening[address] = connected;
        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        finally
        {
            _listening.TryRemove(address, out _);
        }
    }
}

internal sealed class FakeBluetooth(FakeAir air, string address, bool tellsItsAddress) : IBluetoothLink
{
    private string? _blocker;

    public string? Blocker
    {
        get => _blocker;
        set
        {
            _blocker = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? OwnAddress => tellsItsAddress ? address : null;

    public IReadOnlyList<BluetoothPeer> KnownComputers { get; set; } = [];

    public int Dials { get; private set; }

    public event EventHandler? Changed;

    public Task<Stream> DialAsync(string to, CancellationToken ct)
    {
        Dials++;
        return Blocker is { } blocker ? throw new IOException(blocker) : air.ConnectAsync(address, to, ct);
    }

    public Task ListenAsync(Action<BluetoothConnection> connected, CancellationToken ct) => air.ListenAsync(address, connected, ct);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
