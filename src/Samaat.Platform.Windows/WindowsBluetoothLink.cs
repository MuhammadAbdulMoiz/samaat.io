using System.Net.Sockets;
using Samaat.Core.Diagnostics;
using Samaat.Handoff.Bluetooth;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Devices.Radios;
using Windows.Networking.Sockets;

namespace Samaat.Platform.Windows;

/// <summary>
/// The phone link straight over Bluetooth on Windows. The computer offers Samaat's own RFCOMM service and dials the
/// phone's. Neither needs the two paired in Windows settings: Samaat's pairing decides who may talk. Unverified on hardware.
/// </summary>
public sealed class WindowsBluetoothLink : IBluetoothLink
{
    private readonly CancellationTokenSource _disposed = new();
    private readonly Task _ready;
    private Radio? _radio;
    private volatile string? _blocker = "Bluetooth is still starting on this computer.";
    private volatile string? _address;

    public WindowsBluetoothLink() => _ready = Task.Run(FindRadioAsync);

    public string? Blocker => _blocker;

    public string? OwnAddress => _address;

    public IReadOnlyList<BluetoothPeer> KnownComputers => [];

    public event EventHandler? Changed;

    public async Task<Stream> DialAsync(string address, CancellationToken ct)
    {
        await _ready.WaitAsync(ct);
        if (_blocker is { } blocker)
        {
            throw new IOException(blocker);
        }

        var socket = await WinsockRfcommChannel.ConnectAsync(ParseAddress(address), SamaatBluetooth.PhoneService, ct);
        return new NetworkStream(socket, ownsSocket: true);
    }

    public async Task ListenAsync(Action<BluetoothConnection> connected, CancellationToken ct)
    {
        var gone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged(object? sender, EventArgs e)
        {
            if (_blocker is not null)
            {
                gone.TrySetResult();
            }
        }

        Changed += OnChanged;
        RfcommServiceProvider? provider = null;
        var listener = new StreamSocketListener();
        try
        {
            provider = await RfcommServiceProvider.CreateAsync(RfcommServiceId.FromUuid(SamaatBluetooth.ComputerService)).AsTask(ct);
            listener.ConnectionReceived += (_, args) =>
            {
                try
                {
                    // "(AA:BB:CC:DD:EE:FF)"
                    var remote = args.Socket.Information.RemoteHostName.RawName.Trim('(', ')');
                    connected(new BluetoothConnection(new StreamSocketStream(args.Socket), remote));
                }
                catch (Exception ex)
                {
                    SamaatLog.Warn("Phone link", "Taking a Bluetooth connection failed", ex);
                    args.Socket.Dispose();
                }
            };
            // Encrypted by the radios, without asking for a Windows pairing; Samaat's own keys do the proving.
            await listener.BindServiceNameAsync(provider.ServiceId.AsString(), SocketProtectionLevel.BluetoothEncryptionAllowNullAuthentication).AsTask(ct);
            provider.StartAdvertising(listener);
            await gone.Task.WaitAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new IOException("Windows couldn't offer Samaat's Bluetooth service.", ex);
        }
        finally
        {
            Changed -= OnChanged;
            StopAdvertising(provider);
            listener.Dispose();
        }
    }

    private static void StopAdvertising(RfcommServiceProvider? provider)
    {
        try
        {
            provider?.StopAdvertising();
        }
        catch (Exception ex)
        {
            // Bluetooth went away first.
            SamaatLog.Info("Phone link", "Ending the Bluetooth service failed", ex);
        }
    }

    private async Task FindRadioAsync()
    {
        try
        {
            if (await BluetoothAdapter.GetDefaultAsync().AsTask(_disposed.Token) is not { IsClassicSupported: true } adapter)
            {
                Set("This computer has no Bluetooth that Samaat can use.");
                return;
            }

            _address = FormatAddress(adapter.BluetoothAddress);
            _radio = await adapter.GetRadioAsync().AsTask(_disposed.Token);
            if (_radio is not null)
            {
                _radio.StateChanged += OnRadioChanged;
            }

            OnRadioChanged(_radio, null);
        }
        catch (OperationCanceledException)
        {
            // Closing.
        }
        catch (Exception ex)
        {
            SamaatLog.Warn("Phone link", "Couldn't read this computer's Bluetooth", ex);
            Set("Samaat couldn't use this computer's Bluetooth.");
        }
    }

    private void OnRadioChanged(Radio? radio, object? args) => Set(radio is null or { State: RadioState.On } ? null : "Bluetooth is off on this computer.");

    private void Set(string? blocker)
    {
        _blocker = blocker;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal static string FormatAddress(ulong address) =>
        string.Join(':', Enumerable.Range(0, 6).Select(i => ((byte)(address >> (8 * (5 - i)))).ToString("X2")));

    /// <exception cref="IOException">Not a Bluetooth address.</exception>
    internal static ulong ParseAddress(string address) =>
        address.Length == 17 && ulong.TryParse(address.Replace(":", ""), System.Globalization.NumberStyles.HexNumber, null, out var value)
            ? value
            : throw new IOException("That isn't a Bluetooth address.");

    public async ValueTask DisposeAsync()
    {
        await _disposed.CancelAsync();
        await _ready.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (_radio is not null)
        {
            _radio.StateChanged -= OnRadioChanged;
        }

        _disposed.Dispose();
    }

    /// <summary>A WinRT socket as one two-way stream. Whatever WinRT throws when the link drops comes out as an <see cref="IOException"/>.</summary>
    private sealed class StreamSocketStream(StreamSocket socket) : Stream
    {
        private readonly Stream _input = socket.InputStream.AsStreamForRead();
        private readonly Stream _output = socket.OutputStream.AsStreamForWrite();

        public override bool CanRead => true;

        public override bool CanWrite => true;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _input.ReadAsync(buffer, cancellationToken);
            }
            catch (Exception ex) when (IsDrop(ex))
            {
                throw new IOException("The Bluetooth connection dropped.", ex);
            }
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            try
            {
                await _output.WriteAsync(buffer, cancellationToken);
            }
            catch (Exception ex) when (IsDrop(ex))
            {
                throw new IOException("The Bluetooth connection dropped.", ex);
            }
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _output.FlushAsync(cancellationToken);
            }
            catch (Exception ex) when (IsDrop(ex))
            {
                throw new IOException("The Bluetooth connection dropped.", ex);
            }
        }

        public override void Flush() => FlushAsync(CancellationToken.None).GetAwaiter().GetResult();

        public override int Read(byte[] buffer, int offset, int count) =>
            ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override void Write(byte[] buffer, int offset, int count) =>
            WriteAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        private static bool IsDrop(Exception ex) => ex is not (OperationCanceledException or IOException or ObjectDisposedException);

        // The socket first: disposing the write stream flushes it, which would wait on a link that is gone.
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                socket.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
