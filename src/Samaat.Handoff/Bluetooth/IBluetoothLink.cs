namespace Samaat.Handoff.Bluetooth;

/// <summary>What carries a session between the computer and the phone.</summary>
public enum LinkKind
{
    WiFi,
    Bluetooth,
}

/// <summary>A device in this one's Bluetooth settings.</summary>
public sealed record BluetoothPeer(string Address, string Name);

/// <summary>A connection the other device opened to us. Whoever takes it closes <paramref name="Stream"/>.</summary>
public sealed record BluetoothConnection(Stream Stream, string RemoteAddress);

/// <summary>The Bluetooth services the two apps offer each other. Two ids, so each app only ever finds the other kind.</summary>
public static class SamaatBluetooth
{
    public static readonly Guid ComputerService = new("6f1c2a52-0d0b-4c55-9d0e-5a6d61617431");

    public static readonly Guid PhoneService = new("6f1c2a52-0d0b-4c55-9d0e-5a6d61617432");

    public const string ServiceName = "Samaat";
}

/// <summary>
/// A byte stream between this device and the other one straight over Bluetooth, for when they share no network. It only
/// carries bytes: who the other device is, and keeping the content private, is the job of the same handshake Wi-Fi uses.
/// Listening waits for a connection and sends nothing; nothing here searches for devices.
/// </summary>
public interface IBluetoothLink : IAsyncDisposable
{
    /// <summary>Why Bluetooth can't be used right now (off, not allowed, not there), in words for the screen; null when it can.</summary>
    string? Blocker { get; }

    /// <summary>This device's Bluetooth address, or null where the system hides it (Android).</summary>
    string? OwnAddress { get; }

    /// <summary>Computers already in this phone's Bluetooth settings; empty on a computer.</summary>
    IReadOnlyList<BluetoothPeer> KnownComputers { get; }

    /// <summary><see cref="Blocker"/> or <see cref="KnownComputers"/> may have changed. Any thread.</summary>
    event EventHandler? Changed;

    /// <exception cref="IOException">The other device is out of range, off, or not running Samaat.</exception>
    Task<Stream> DialAsync(string address, CancellationToken ct);

    /// <summary>
    /// Offers this side's service until cancelled, handing over each connection as it comes. Returns early when Bluetooth goes away.
    /// </summary>
    /// <exception cref="IOException">The service couldn't be offered.</exception>
    Task ListenAsync(Action<BluetoothConnection> connected, CancellationToken ct);
}

/// <summary>For devices and builds without a Bluetooth link: everything goes over Wi-Fi.</summary>
public sealed class NoBluetoothLink : IBluetoothLink
{
    public static NoBluetoothLink Instance { get; } = new();

    public string? Blocker => "Bluetooth isn't available here.";

    public string? OwnAddress => null;

    public IReadOnlyList<BluetoothPeer> KnownComputers => [];

    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public Task<Stream> DialAsync(string address, CancellationToken ct) => throw new IOException(Blocker);

    public Task ListenAsync(Action<BluetoothConnection> connected, CancellationToken ct) => Task.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
