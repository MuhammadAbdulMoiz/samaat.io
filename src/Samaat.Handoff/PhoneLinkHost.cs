using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Samaat.Core.Commands;
using Samaat.Core.Connections;
using Samaat.Core.Devices;
using Samaat.Handoff.Bluetooth;
using Samaat.Handoff.Discovery;
using Samaat.Handoff.Link;
using Samaat.Handoff.Moving;
using Samaat.Handoff.Pairing;
using Samaat.Handoff.Protocol;
using Samaat.Handoff.Storage;
using Samaat.Core.Diagnostics;

namespace Samaat.Handoff;

public sealed record PhoneLinkHostOptions(string ComputerName)
{
    public const int DefaultPort = 47821;

    /// <summary>The TCP port to listen on; if it's taken, any free port is used and the beacon says which.</summary>
    public int Port { get; init; } = DefaultPort;

    /// <summary>Any for real use; tests bind to loopback.</summary>
    public IPAddress BindAddress { get; init; } = IPAddress.Any;

    public TimeSpan BeaconInterval { get; init; } = TimeSpan.FromSeconds(3);

    public TimeSpan PairingWindow { get; init; } = TimeSpan.FromMinutes(2);

    public TimeSpan PairingAnswerTimeout { get; init; } = TimeSpan.FromMinutes(2);

    public TimeSpan KeepAlive { get; init; } = PeerChannel.DefaultKeepAlive;

    public const int DefaultMaxPendingHandshakes = 4;

    /// <summary>Connections still in their handshake (not yet a paired session or a pairing prompt) at once; more are refused.</summary>
    public int MaxPendingHandshakes { get; init; } = DefaultMaxPendingHandshakes;

    /// <summary>Decides whether a connecting address may talk to the host at all. Null uses <see cref="LocalNetwork.IsLocal"/>.</summary>
    public Func<IPAddress, bool>? AcceptRemote { get; init; }

    /// <summary>A Bluetooth session closes after this long without a move or news. Longer than any single step of a move.</summary>
    public TimeSpan BluetoothIdle { get; init; } = BluetoothTimes.Idle;

    public TimeSpan BluetoothDialTimeout { get; init; } = BluetoothTimes.Dial;

    /// <summary>How long a move looks for the phone again after the link drops, before the earbuds are taken back.</summary>
    public TimeSpan ReachAgainTimeout { get; init; } = BluetoothTimes.ReachAgain;
}

internal static class BluetoothTimes
{
    public static readonly TimeSpan Idle = TimeSpan.FromSeconds(60);

    /// <summary>Android itself gives up on a Bluetooth connect after about 12 s.</summary>
    public static readonly TimeSpan Dial = TimeSpan.FromSeconds(12);

    public static readonly TimeSpan ReachAgain = TimeSpan.FromSeconds(8);

    /// <summary>A Wi-Fi link that can't answer this fast is as good as gone when Bluetooth is there to use.</summary>
    public static readonly TimeSpan Answer = TimeSpan.FromSeconds(3);
}

/// <summary>A paired phone and what it last reported.</summary>
/// <param name="Link">What the open connection runs over; null while there is none.</param>
/// <param name="BluetoothReady">No connection is open, but a move can open one over Bluetooth.</param>
public sealed record PhoneStatus(
    string Id, string Name, bool Online, IReadOnlyList<PeerDevice> Devices, LinkKind? Link = null, bool BluetoothReady = false)
{
    public PeerDevice? FindDevice(string address)
    {
        var wanted = MessageCodec.NormalizeAddress(address);
        return Devices.FirstOrDefault(d => d.Address == wanted);
    }
}

/// <summary>A phone wants to pair. Show <see cref="Code"/> and let the user accept or decline.</summary>
public sealed class PairingRequest
{
    private readonly PairingSession _session;
    private readonly Func<PairingSession, bool, Task<bool>> _answer;

    internal PairingRequest(PairingSession session, Func<PairingSession, bool, Task<bool>> answer)
    {
        _session = session;
        _answer = answer;
    }

    public string PhoneName => _session.PeerName;

    public string Code => _session.Code;

    /// <summary>True when the computer dropped this request because the pairing window ran out before anyone answered.</summary>
    public bool HasExpired { get; internal set; }

    /// <summary>Completes false when the phone declines or goes away, or the request expires, so the prompt can close.</summary>
    public Task<bool> PhoneDecision => _session.PeerDecision;

    /// <summary>True once both sides accepted and the phone is stored.</summary>
    public Task<bool> AcceptAsync() => _answer(_session, true);

    public Task DeclineAsync() => _answer(_session, false);
}

/// <summary>A move under way, wherever it was started. For the computer's UI.</summary>
public sealed record HandoffActivity(string Address, string PhoneId, HandoffDirection Direction, HandoffProgress Progress);

/// <summary>
/// The computer's side of the phone link: listens for paired phones, announces itself, runs pairing,
/// and moves earbuds with <see cref="HandoffCoordinator"/>. It listens only while a phone is paired or pairing is open.
/// </summary>
public sealed class PhoneLinkHost : IAsyncDisposable
{
    private readonly PeerStore _store;
    private readonly PhoneLinkHostOptions _options;
    private readonly Func<IReadOnlyList<IEarbudDevice>> _devices;
    private readonly IBeaconSender _beacons;
    private readonly TimeProvider _time;
    private readonly HandoffCoordinator _coordinator;
    private readonly HandoffTimeouts _timeouts;
    private readonly IBluetoothLink _bluetooth;
    private readonly BluetoothListener _bluetoothListener;
    // One per phone and link: Wi-Fi and Bluetooth can both be open, and Wi-Fi is used first.
    private readonly ConcurrentDictionary<(string PhoneId, LinkKind Link), PhoneSession> _sessions = new();
    // How a move ended, for a phone that wasn't connected to hear it.
    private readonly ConcurrentDictionary<string, (HandoffProgressMessage Ending, DateTimeOffset At)> _unheard = new(StringComparer.Ordinal);
    private static readonly TimeSpan EndingIsNews = TimeSpan.FromMinutes(2);
    private readonly SemaphoreSlim _dialling = new(1, 1);
    private readonly ConcurrentDictionary<string, byte> _moving = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _disposed = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _listening;
    private Task _acceptLoop = Task.CompletedTask;
    private Task _beaconLoop = Task.CompletedTask;
    private ITimer? _pairingTimer;
    private int? _lastPort;
    // The one pairing at a time: null, a reservation while a phone's handshake runs, or the PairingSession waiting for answers.
    // Taken under _gate before the handshake starts, so phones that arrive together can't all get a prompt.
    private object? _pairingSlot;
    private PairingRequest? _pairingRequest;
    private bool _pairingOpen;
    // Counts pairing windows, so a handshake that began in a window that has since closed can't raise a prompt.
    private int _pairingWindow;
    private int _pendingHandshakes;
    private int _pendingBluetooth;
    private bool _started;

    public PhoneLinkHost(
        PeerStore store,
        PhoneLinkHostOptions options,
        Func<IReadOnlyList<IEarbudDevice>> devices,
        IBeaconSender? beacons = null,
        TimeProvider? time = null,
        HandoffTimeouts? timeouts = null,
        IBluetoothLink? bluetooth = null)
    {
        _store = store;
        _options = options;
        _devices = devices;
        _beacons = beacons ?? new UdpBeaconSender();
        _time = time ?? TimeProvider.System;
        _timeouts = timeouts ?? HandoffTimeouts.Default;
        _coordinator = new HandoffCoordinator(_time, _timeouts);
        _bluetooth = bluetooth ?? NoBluetoothLink.Instance;
        _bluetoothListener = new BluetoothListener(_bluetooth, () => _started && (IsPairingOpen || _store.Peers.Count > 0), OnBluetoothConnected, _time);
        _bluetooth.Changed += OnBluetoothChanged;
        _store.Changed += (_, _) => { UpdateListening(); RaiseChanged(); };
    }

    public string ComputerId => _store.SelfId;

    public string ComputerName => _options.ComputerName;

    /// <summary>The port phones dial, while listening.</summary>
    public int? Port { get; private set; }

    public bool IsListening => Port is not null;

    /// <summary>Connections currently in their handshake.</summary>
    public int PendingHandshakes => Volatile.Read(ref _pendingHandshakes);

    /// <summary>Why listening failed (port blocked, no network), or null.</summary>
    public string? ListenError { get; private set; }

    public bool IsPairingOpen
    {
        get
        {
            lock (_gate)
            {
                return _pairingOpen;
            }
        }
    }

    public IReadOnlyList<PhoneStatus> Phones =>
        [.. _store.Peers.Select(p => OpenSession(p.Id) is { } s
            ? new PhoneStatus(p.Id, p.Name, true, s.Devices, s.Link)
            : new PhoneStatus(p.Id, p.Name, false, [], BluetoothReady: CanDial(p)))];

    /// <summary>The Bluetooth service is on offer to phones.</summary>
    public bool IsListeningOverBluetooth => _bluetoothListener.IsListening;

    /// <summary>Why the Bluetooth link can't be used on this computer, or null.</summary>
    public string? BluetoothBlocker => _bluetooth.Blocker;

    /// <summary>The phone's open session, Wi-Fi before Bluetooth.</summary>
    private PhoneSession? OpenSession(string phoneId) =>
        _sessions.TryGetValue((phoneId, LinkKind.WiFi), out var wifi) && !wifi.Channel.IsClosed ? wifi
        : _sessions.TryGetValue((phoneId, LinkKind.Bluetooth), out var bluetooth) && !bluetooth.Channel.IsClosed ? bluetooth
        : null;

    private bool CanDial(PairedPeer phone) => phone.Bluetooth is not null && _bluetooth.Blocker is null;

    /// <summary>Phones, their connection or their earbud lists changed. Any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>A phone wants to pair while pairing is open. Any thread.</summary>
    public event EventHandler<PairingRequest>? PairingRequested;

    /// <summary>A move made progress, including moves started on the phone. Any thread.</summary>
    public event EventHandler<HandoffActivity>? Activity;

    public void Start()
    {
        _started = true;
        UpdateListening();
    }

    public void OpenPairing()
    {
        lock (_gate)
        {
            _pairingOpen = true;
            _pairingWindow++;
            _pairingTimer?.Dispose();
            _pairingTimer = _time.CreateTimer(_ => ClosePairing(), null, _options.PairingWindow, Timeout.InfiniteTimeSpan);
        }

        UpdateListening();
        RaiseChanged();
        _ = SendBeaconAsync();
    }

    public void ClosePairing()
    {
        PairingSession? unanswered;
        lock (_gate)
        {
            _pairingOpen = false;
            _pairingTimer?.Dispose();
            _pairingTimer = null;
            // A code nobody answered ends with its window: left alone it would stay on screen, still able to pair, and keep
            // the next phone out. One the user has accepted waits for the phone (PairingAnswerTimeout).
            unanswered = _pairingSlot is PairingSession { IsAnswered: false } session ? session : null;
            if (unanswered is not null && _pairingRequest is { } request)
            {
                request.HasExpired = true;
            }
        }

        if (unanswered is not null)
        {
            _ = SamaatLog.Guard("Phone link", "Ending an unanswered pairing", () => EndPairingAsync(unanswered));
        }

        UpdateListening();
        RaiseChanged();
    }

    public void Forget(string phoneId)
    {
        foreach (var link in Enum.GetValues<LinkKind>())
        {
            if (_sessions.TryRemove((phoneId, link), out var session))
            {
                _ = session.Channel.DisposeAsync();
            }
        }

        _unheard.TryRemove(phoneId, out _);
        _store.Remove(phoneId);
    }

    public bool IsMoving(string address) => _moving.ContainsKey(MessageCodec.NormalizeAddress(address));

    /// <summary>Moves <paramref name="device"/> to or from the phone. One move per pair of earbuds at a time.</summary>
    public async Task<HandoffResult> MoveAsync(
        IEarbudDevice device, string phoneId, HandoffDirection direction, IProgress<HandoffProgress>? progress = null, CancellationToken ct = default)
    {
        var phone = _store.Find(phoneId);
        var name = phone?.Name ?? "The phone";
        if (OpenSession(phoneId) is null && (phone is null || !CanDial(phone)))
        {
            return new HandoffResult(HandoffOutcome.NotStarted, NotConnected(name, phone));
        }

        var address = device.Identity.Details?.Address is { } a ? MessageCodec.NormalizeAddress(a) : device.Identity.Id;
        if (!_moving.TryAdd(address, 0))
        {
            return new HandoffResult(HandoffOutcome.NotStarted, $"{device.Identity.Name} are already being moved.");
        }

        try
        {
            var relay = new RelayProgress(this, phoneId, address, direction, progress);
            if (OpenSession(phoneId)?.Link != LinkKind.WiFi && phone is not null && CanDial(phone))
            {
                relay.Report(new HandoffProgress(HandoffStage.Checking, $"Connecting to {name} over Bluetooth…"));
            }

            if (await ReachAsync(phoneId, _options.BluetoothDialTimeout, ct) is { } reached)
            {
                // A session that just opened: the phone's earbud list follows, and the move needs it to know where they are.
                await reached.Listed.WaitAsync(BluetoothTimes.Answer, _time, ct).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
            else
            {
                var failed = new HandoffResult(HandoffOutcome.NotStarted,
                    $"Couldn't reach {name} over Wi-Fi or Bluetooth. Keep the phone near this computer, with Bluetooth on and Samaat open.");
                relay.Report(new HandoffProgress(HandoffStage.Done, failed.Message, failed.Outcome));
                return failed;
            }

            return await _coordinator.RunAsync(device, new PhoneRoute(this, phoneId, name), direction, relay, ct);
        }
        finally
        {
            _moving.TryRemove(address, out _);
            RaiseChanged();
            // Every phone should see where the earbuds ended up, whatever the UI does.
            await PublishDevicesAsync();
        }
    }

    private string NotConnected(string name, PairedPeer? phone) =>
        phone?.Bluetooth is not null && _bluetooth.Blocker is { } blocker
            ? $"{name} isn't connected over Wi-Fi. {blocker}"
            : $"{name} isn't connected. Open Samaat on the phone, on the same Wi-Fi as this computer.";

    /// <summary>
    /// A session the phone answers on: the open one, or a new one over Bluetooth. Null when the phone can't be reached
    /// within <paramref name="limit"/>.
    /// </summary>
    private async Task<PhoneSession?> ReachAsync(string phoneId, TimeSpan limit, CancellationToken ct)
    {
        if (_store.Find(phoneId) is not { } phone || !CanDial(phone))
        {
            return OpenSession(phoneId);
        }

        // With another way to go, an open session must prove itself: a phone that walked off the Wi-Fi looks connected for a while.
        while (OpenSession(phoneId) is { } open)
        {
            if ((await open.Channel.RequestAsync(new PingMessage(), BluetoothTimes.Answer, _time, ct)).Status == CommandStatus.Confirmed)
            {
                return open;
            }

            await open.Channel.DisposeAsync();
        }

        await _dialling.WaitAsync(ct);
        try
        {
            if (OpenSession(phoneId) is { } arrived)
            {
                return arrived;
            }

            return await DialAsync(phone, limit, ct) ?? OpenSession(phoneId);
        }
        finally
        {
            _dialling.Release();
        }
    }

    /// <summary>Opens a session over Bluetooth. The phone still speaks first, so the handshake is the one Wi-Fi uses.</summary>
    private async Task<PhoneSession?> DialAsync(PairedPeer phone, TimeSpan limit, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(limit, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _disposed.Token, timeout.Token);
        FrameStream? frames = null;
        try
        {
            frames = new FrameStream(await _bluetooth.DialAsync(phone.Bluetooth!, linked.Token));
            var hello = await Handshake.ReadStepAsync(frames, linked.Token);
            if (hello.Kind != HandshakeFrame.Hello || hello.PeerId != phone.Id)
            {
                throw new HandshakeException("A different phone answered over Bluetooth.");
            }

            if (await HandleSessionAsync(frames, hello, LinkKind.Bluetooth, null, linked.Token) is { } session)
            {
                return session;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            SamaatLog.Info("Phone link", $"{phone.Name} didn't answer over Bluetooth in time");
        }
        catch (Exception ex) when (ex is IOException or HandshakeException or SocketException or ObjectDisposedException)
        {
            SamaatLog.Info("Phone link", $"Couldn't reach {phone.Name} over Bluetooth", ex);
        }

        if (frames is not null)
        {
            await frames.DisposeAsync();
        }

        ct.ThrowIfCancellationRequested();
        return null;
    }

    private void OnBluetoothConnected(BluetoothConnection connection) =>
        _ = Task.Run(() => HandleConnectionAsync(connection.Stream, LinkKind.Bluetooth, MessageCodec.BluetoothAddress(connection.RemoteAddress), _disposed.Token));

    private void OnBluetoothChanged(object? sender, EventArgs e) => RaiseChanged();

    /// <summary>Tells connected phones that this computer's earbuds changed (connected, added, removed).</summary>
    public async Task PublishDevicesAsync()
    {
        var list = new DeviceListMessage(ListOwnDevices());
        foreach (var session in _sessions.Values)
        {
            try
            {
                await session.Channel.SendAsync(list);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                // That phone just dropped; its session cleans itself up.
            }
        }
    }

    private IReadOnlyList<PeerDevice> ListOwnDevices() =>
        [.. _devices()
            .Where(d => d.Identity.Details?.Address is { Length: > 0 })
            .Select(d =>
            {
                var canLink = d.GetFeature<IPcLinkFeature>() is not null;
                return new PeerDevice(MessageCodec.NormalizeAddress(d.Identity.Details!.Address!), d.Identity.Name,
                    d.Connection == ConnectionState.Connected, canLink, canLink);
            })];

    private void UpdateListening()
    {
        if (_disposed.IsCancellationRequested)
        {
            return;
        }

        _bluetoothListener.Update();
        var wanted = _started && (IsPairingOpen || _store.Peers.Count > 0);
        lock (_gate)
        {
            if (wanted && _listener is null)
            {
                StartListening();
            }
            else if (!wanted && _listener is not null)
            {
                StopListening();
            }
        }
    }

    private void StartListening()
    {
        TcpListener listener;
        try
        {
            // Come back on the same port after a pause, so phones that remember it still find us.
            listener = new TcpListener(_options.BindAddress, _lastPort ?? _options.Port);
            listener.Start();
        }
        catch (SocketException)
        {
            try
            {
                listener = new TcpListener(_options.BindAddress, 0);
                listener.Start();
            }
            catch (SocketException ex)
            {
                ListenError = "Samaat can't wait for your phone on this network right now. Turn the computer's Wi-Fi off and on, then try again.";
                SamaatLog.Error("Phone link", "Couldn't listen for phones", ex);
                return;
            }
        }

        ListenError = null;
        _listener = listener;
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _lastPort = Port;
        _listening = CancellationTokenSource.CreateLinkedTokenSource(_disposed.Token);
        var token = _listening.Token;
        _acceptLoop = Task.Run(() => AcceptLoopAsync(listener, token));
        _beaconLoop = Task.Run(() => BeaconLoopAsync(token));
    }

    private void StopListening()
    {
        _listening?.Cancel();
        _listening?.Dispose();
        _listening = null;
        _listener?.Stop();
        _listener = null;
        Port = null;
        foreach (var session in _sessions.Values)
        {
            _ = session.Channel.DisposeAsync();
        }

        _sessions.Clear();
    }

    private async Task BeaconLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            // The beacon carries the computer's name in the clear, so it only goes out while pairing is open. Paired
            // phones dial the address and port they stored when they paired or last connected.
            if (IsPairingOpen)
            {
                await SendBeaconAsync();
            }

            try
            {
                await Task.Delay(_options.BeaconInterval, _time, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task SendBeaconAsync()
    {
        if (Port is not { } port)
        {
            return;
        }

        try
        {
            await _beacons.SendAsync(new Beacon(MessageCodec.ProtocolVersion, ComputerId, ComputerName, port, IsPairingOpen));
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            // No network right now; the next beacon tries again.
        }
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            // Refused before a byte is read or a handshake place is taken, and not logged, so a flood can't fill the log.
            if (!IsAccepted(client))
            {
                client.Dispose();
                continue;
            }

            client.NoDelay = true;
            _ = Task.Run(() => HandleConnectionAsync(client.GetStream(), LinkKind.WiFi, null, ct), CancellationToken.None);
        }
    }

    private bool IsAccepted(TcpClient client)
    {
        try
        {
            return client.Client.RemoteEndPoint is IPEndPoint remote && (_options.AcceptRemote ?? LocalNetwork.IsLocal)(remote.Address);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private async Task HandleConnectionAsync(Stream stream, LinkKind link, string? remote, CancellationToken ct)
    {
        // Cap connections that haven't finished a handshake, so a flood of silent connections can't tie the host up.
        // The rest are closed at once; that isn't logged, or the flood would fill the log too.
        // Each link has its own count, so strangers within Bluetooth range can't keep the phone off the Wi-Fi link.
        ref var pending = ref (link == LinkKind.WiFi ? ref _pendingHandshakes : ref _pendingBluetooth);
        if (Interlocked.Increment(ref pending) > _options.MaxPendingHandshakes)
        {
            Interlocked.Decrement(ref pending);
            stream.Dispose();
            return;
        }

        await AnswerAsync(stream, link, remote, ct);
    }

    private async Task AnswerAsync(Stream stream, LinkKind link, string? remote, CancellationToken ct)
    {
        var frames = new FrameStream(stream);
        var handedOff = false;
        try
        {
            var first = await Handshake.ReadStepAsync(frames, ct);
            switch (first.Kind)
            {
                case HandshakeFrame.PairStart:
                    handedOff = await HandlePairingAsync(frames, first, remote, ct);
                    break;
                case HandshakeFrame.Hello:
                    handedOff = await HandleSessionAsync(frames, first, link, remote, ct) is not null;
                    break;
                default:
                    await Handshake.RefuseAsync(frames, "Unexpected first message.", ct);
                    break;
            }
        }
        catch (Exception ex) when (ex is HandshakeException or IOException or OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // A failed or abandoned handshake just closes the connection; a refused or broken one is worth a line.
            if (ex is HandshakeException or InvalidDataException)
            {
                SamaatLog.Info("Phone link", "A phone's handshake failed", ex);
            }
        }
        finally
        {
            if (link == LinkKind.WiFi)
            {
                Interlocked.Decrement(ref _pendingHandshakes);
            }
            else
            {
                Interlocked.Decrement(ref _pendingBluetooth);
            }

            if (!handedOff)
            {
                await frames.DisposeAsync();
            }
        }
    }

    private async Task<bool> HandlePairingAsync(FrameStream frames, HandshakeFrame start, string? remote, CancellationToken ct)
    {
        // Check and take the slot in one step: checking, then taking it after the handshake let every phone that
        // arrived during the handshake through, each with its own prompt.
        var reservation = new object();
        string? refusal;
        int window;
        lock (_gate)
        {
            window = _pairingWindow;
            refusal = !_pairingOpen
                ? $"Pairing isn't open on {ComputerName}. In Samaat on the computer, open Settings and choose Pair a phone."
                : _pairingSlot is not null
                    ? $"{ComputerName} is already pairing with another phone. Try again in a moment."
                    : null;
            if (refusal is null)
            {
                _pairingSlot = reservation;
            }
        }

        if (refusal is not null)
        {
            // Awaited, so the phone gets the reason before the connection closes.
            await Handshake.RefuseAsync(frames, refusal, ct);
            return false;
        }

        PairingSession session;
        try
        {
            session = await Handshake.PairAsComputerAsync(frames, start, ComputerId, ComputerName, ct);
        }
        catch
        {
            // The phone hung up or sent something wrong: free the slot for the next phone.
            ReleaseReservation(reservation);
            throw;
        }

        // Pairing may have closed while the handshake ran (the user cancelled, or the window ran out): no prompt then.
        bool stillOpen;
        var request = new PairingRequest(session, (s, accept) => AnswerPairingAsync(s, accept, remote));
        lock (_gate)
        {
            stillOpen = _pairingOpen && _pairingWindow == window && ReferenceEquals(_pairingSlot, reservation);
            _pairingSlot = stillOpen ? session : ReferenceEquals(_pairingSlot, reservation) ? null : _pairingSlot;
            _pairingRequest = stillOpen ? request : _pairingRequest;
        }

        if (!stillOpen)
        {
            SamaatLog.Info("Phone link", $"Dropped {session.PeerName}'s pairing: pairing closed during its handshake");
            await session.DisposeAsync();
            return false;
        }

        _ = session.PeerDecision.ContinueWith(async t =>
        {
            // The phone declined or left before we answered: drop the prompt.
            if (!t.Result)
            {
                await EndPairingAsync(session);
            }
        }, TaskScheduler.Default);

        PairingRequested?.Invoke(this, request);
        return true;
    }

    private async Task<bool> AnswerPairingAsync(PairingSession session, bool accept, string? bluetooth)
    {
        var paired = false;
        try
        {
            paired = await session.CompleteAsync(accept, _options.PairingAnswerTimeout);
            if (paired)
            {
                _store.Add(new PairedPeer(session.PeerId, session.PeerName, session.Secret, _time.GetUtcNow(), Bluetooth: bluetooth));
                ClosePairing();
            }
        }
        catch (InvalidOperationException)
        {
            // Answered twice (two clicks); the first answer stands.
        }
        finally
        {
            await EndPairingAsync(session);
        }

        return paired;
    }

    private void ReleaseReservation(object reservation)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_pairingSlot, reservation))
            {
                _pairingSlot = null;
            }
        }
    }

    private async Task EndPairingAsync(PairingSession session)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_pairingSlot, session))
            {
                return;
            }

            _pairingSlot = null;
            _pairingRequest = null;
        }

        await session.DisposeAsync();
        RaiseChanged();
    }

    private async Task<PhoneSession?> HandleSessionAsync(FrameStream frames, HandshakeFrame hello, LinkKind link, string? remote, CancellationToken ct)
    {
        if (hello.PeerId is not { } phoneId || _store.Find(phoneId) is not { } peer)
        {
            await Handshake.RefuseAsync(frames, $"This phone isn't paired with {ComputerName} any more. Pair it again.", ct);
            return null;
        }

        var channel = await Handshake.AcceptAsComputerAsync(frames, hello, ComputerId, peer.Secret,
            new HelloMessage(ComputerName, "windows", MessageCodec.ProtocolVersion, _bluetooth.OwnAddress, peer.Bluetooth is not null || remote is not null), ct);
        if (remote is not null)
        {
            // The pairing's key just proved this is the phone, so this is its address: the computer can call it from now on.
            _store.UpdateBluetooth(phoneId, remote);
        }

        var session = new PhoneSession(this, peer.Id, link, channel);
        var key = (phoneId, link);
        if (_sessions.TryGetValue(key, out var old))
        {
            // The phone reconnected (new Wi-Fi, app restarted): the new session wins.
            await old.Channel.DisposeAsync();
        }

        _sessions[key] = session;
        channel.Closed += (_, _) =>
        {
            _sessions.TryRemove(new KeyValuePair<(string, LinkKind), PhoneSession>(key, session));
            RaiseChanged();
        };
        channel.Start(session.HandleAsync, _options.KeepAlive, _time, link == LinkKind.Bluetooth ? _options.BluetoothIdle : null);
        await channel.SendAsync(new DeviceListMessage(ListOwnDevices()), ct);
        if (_unheard.TryRemove(phoneId, out var unheard) && _time.GetUtcNow() - unheard.At < EndingIsNews)
        {
            await channel.SendAsync(unheard.Ending, ct);
        }

        RaiseChanged();
        return session;
    }

    private async Task<ReplyMessage?> HandleStartHandoffAsync(PhoneSession session, StartHandoffMessage request)
    {
        var address = MessageCodec.NormalizeAddress(request.Address);
        var device = _devices().FirstOrDefault(d => d.Identity.Details?.Address is { } a && MessageCodec.NormalizeAddress(a) == address);
        if (device is null)
        {
            return new ReplyMessage(request.Id, CommandStatus.Rejected,
                $"{ComputerName} doesn't have these earbuds paired.", HandoffOutcome.NotStarted);
        }

        // Not the session's token: a move the phone started must finish or roll back here even if the phone drops mid-move.
        var result = await MoveAsync(device, session.Id, request.Direction, null, _disposed.Token);
        return new ReplyMessage(request.Id, result.Succeeded ? CommandStatus.Confirmed : CommandStatus.Rejected, result.Message, result.Outcome);
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    public async ValueTask DisposeAsync()
    {
        if (_disposed.IsCancellationRequested)
        {
            return;
        }

        await _disposed.CancelAsync();
        lock (_gate)
        {
            _pairingTimer?.Dispose();
            if (_listener is not null)
            {
                StopListening();
            }
        }

        _bluetooth.Changed -= OnBluetoothChanged;
        foreach (var session in _sessions.Values)
        {
            await session.Channel.DisposeAsync();
        }

        await _bluetoothListener.DisposeAsync();
        await _bluetooth.DisposeAsync();
        await _acceptLoop.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _beaconLoop.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (_pairingSlot is PairingSession pairing)
        {
            await pairing.DisposeAsync();
        }

        await _beacons.DisposeAsync();
    }

    /// <summary>Forwards progress to the caller, the computer's UI and the phone's screen.</summary>
    private sealed class RelayProgress(PhoneLinkHost host, string phoneId, string address, HandoffDirection direction, IProgress<HandoffProgress>? inner)
        : IProgress<HandoffProgress>
    {
        public void Report(HandoffProgress value)
        {
            inner?.Report(value);
            host.Activity?.Invoke(host, new HandoffActivity(address, phoneId, direction, value));
            _ = SendAsync(value);
        }

        private async Task SendAsync(HandoffProgress value)
        {
            var message = new HandoffProgressMessage(address, direction, value.Stage, value.Text, value.Outcome);
            try
            {
                if (host.OpenSession(phoneId) is { } session)
                {
                    await session.Channel.SendAsync(message);
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                // The phone dropped mid-move; the coordinator sees that on its next request.
            }

            if (value is { Stage: HandoffStage.Done, Outcome: not HandoffOutcome.NotStarted } && host._store.Find(phoneId) is not null)
            {
                // It may have let the earbuds go, so it has to hear how that ended when it's back.
                host._unheard[phoneId] = (message, host._time.GetUtcNow());
            }
        }
    }

    /// <summary>
    /// The phone for the length of one move, over whatever reaches it. When the link drops under a request, the phone is
    /// looked for again and asked once more: every request is safe to repeat, and the earbuds are already on their way.
    /// </summary>
    private sealed class PhoneRoute(PhoneLinkHost host, string phoneId, string name) : IPhoneEndpoint
    {
        public string Name { get; } = name;

        public PeerDevice? FindDevice(string address)
        {
            var wanted = MessageCodec.NormalizeAddress(address);
            return host.OpenSession(phoneId)?.Devices.FirstOrDefault(d => d.Address == wanted);
        }

        public Task<CommandResult> PrepareAsync(string address, HandoffDirection direction, TimeSpan timeout, CancellationToken ct) =>
            AskAsync(new PrepareMessage(address, direction), timeout, ct);

        public Task<CommandResult> ConnectAudioAsync(string address, TimeSpan timeout, CancellationToken ct) =>
            AskAsync(new ConnectAudioMessage(address), timeout, ct);

        public Task<CommandResult> ReleaseAudioAsync(string address, TimeSpan timeout, CancellationToken ct) =>
            AskAsync(new ReleaseAudioMessage(address), timeout, ct);

        private async Task<CommandResult> AskAsync(PeerMessage request, TimeSpan timeout, CancellationToken ct)
        {
            var started = host._time.GetTimestamp();
            var result = new CommandResult(CommandStatus.Failed, "The connection to the other device was lost.");
            if (host.OpenSession(phoneId) is { } session)
            {
                result = (await session.Channel.RequestAsync(request, timeout, host._time, ct)).ToResult();
                if (!session.Channel.IsClosed || result.Status != CommandStatus.Failed)
                {
                    return result;
                }
            }

            var left = timeout - host._time.GetElapsedTime(started);
            var limit = left < host._options.ReachAgainTimeout ? left : host._options.ReachAgainTimeout;
            if (limit <= TimeSpan.Zero || await host.ReachAsync(phoneId, limit, ct) is not { } again)
            {
                return result;
            }

            SamaatLog.Info("Phone link", $"Back in touch with {Name} over {(again.Link == LinkKind.WiFi ? "Wi-Fi" : "Bluetooth")} in the middle of a move");
            left = timeout - host._time.GetElapsedTime(started);
            return left <= TimeSpan.Zero ? result : (await again.Channel.RequestAsync(request, left, host._time, ct)).ToResult();
        }
    }

    /// <summary>One open connection to a phone.</summary>
    private sealed class PhoneSession(PhoneLinkHost host, string id, LinkKind link, PeerChannel channel)
    {
        private readonly TaskCompletionSource _listed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private volatile IReadOnlyList<PeerDevice> _devices = [];

        public string Id { get; } = id;

        public LinkKind Link { get; } = link;

        public PeerChannel Channel { get; } = channel;

        public IReadOnlyList<PeerDevice> Devices => _devices;

        /// <summary>Completes when the phone's first earbud list is in.</summary>
        public Task Listed => _listed.Task;

        public async Task<ReplyMessage?> HandleAsync(PeerMessage message, CancellationToken ct)
        {
            switch (message)
            {
                case DeviceListMessage list:
                    _devices = [.. list.Devices.Select(d => d with { Address = MessageCodec.NormalizeAddress(d.Address) })];
                    _listed.TrySetResult();
                    host.RaiseChanged();
                    return null;
                case StartHandoffMessage start:
                    return await host.HandleStartHandoffAsync(this, start);
                default:
                    return null;
            }
        }
    }
}
