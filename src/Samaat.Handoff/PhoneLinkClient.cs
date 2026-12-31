using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Samaat.Core.Commands;
using Samaat.Handoff.Bluetooth;
using Samaat.Handoff.Discovery;
using Samaat.Handoff.Link;
using Samaat.Handoff.Moving;
using Samaat.Handoff.Pairing;
using Samaat.Handoff.Protocol;
using Samaat.Handoff.Storage;
using Samaat.Core.Diagnostics;

namespace Samaat.Handoff;

public enum ComputerLinkState
{
    /// <summary>No computer paired yet.</summary>
    NotPaired,

    /// <summary>Paired, waiting to hear the computer on the network.</summary>
    Searching,

    Connecting,

    Online,
}

public sealed record PhoneLinkClientOptions
{
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>A computer counts as "nearby" for pairing while its beacons keep coming.</summary>
    public TimeSpan BeaconFreshness { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan RetryMin { get; init; } = TimeSpan.FromSeconds(2);

    public TimeSpan RetryMax { get; init; } = TimeSpan.FromSeconds(30);

    public TimeSpan KeepAlive { get; init; } = PeerChannel.DefaultKeepAlive;

    /// <summary>A phone-started move waits for the whole move on the computer.</summary>
    public TimeSpan MoveTimeout { get; init; } = TimeSpan.FromMinutes(3);

    /// <summary>A Bluetooth session closes after this long without a move or news.</summary>
    public TimeSpan BluetoothIdle { get; init; } = BluetoothTimes.Idle;

    public TimeSpan BluetoothDialTimeout { get; init; } = BluetoothTimes.Dial;

    /// <summary>How long Wi-Fi gets to come up when the app opens, before one look over Bluetooth.</summary>
    public TimeSpan WiFiHeadStart { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// After the link drops in the middle of a move: how long the computer has to finish and say so, before the phone
    /// takes back earbuds it let go. Longer than the computer's own connect.
    /// </summary>
    public TimeSpan TakeBackAfter { get; init; } = TimeSpan.FromSeconds(30);
}

/// <summary>A computer heard on the network.</summary>
public sealed record NearbyComputer(string Id, string Name, IPEndPoint Endpoint, bool PairingOpen);

/// <summary>
/// The phone's side of the link: pairs with one computer, keeps a session to it whenever it's reachable, answers its
/// move requests through <see cref="PhoneAgent"/>, and asks it to move earbuds.
/// </summary>
public sealed class PhoneLinkClient : IAsyncDisposable
{
    private readonly PeerStore _store;
    private readonly string _phoneName;
    private readonly PhoneAgent _agent;
    private readonly IBeaconListener _beacons;
    private readonly TimeProvider _time;
    private readonly PhoneLinkClientOptions _options;
    private const int MaxHeard = 64;
    private readonly ConcurrentDictionary<string, HeardBeacon> _heard = new();
    private readonly Lock _heardGate = new();
    private readonly SemaphoreSlim _wake = new(0);
    private readonly CancellationTokenSource _cts = new();
    // Kept apart from its source, so work that outlives this object can still see that it stopped.
    private readonly CancellationToken _stopping;
    private Task _loop = Task.CompletedTask;
    private PeerChannel? _channel;
    private volatile IReadOnlyList<PeerDevice> _computerDevices = [];
    private ComputerLinkState _state;
    // Where the last attempt failed; the next one tries another address it knows, if there is one.
    private IPEndPoint? _failedEndpoint;
    private readonly IBluetoothLink _bluetooth;
    private readonly BluetoothListener _bluetoothListener;
    private readonly SemaphoreSlim _dialling = new(1, 1);
    private readonly Lock _bluetoothGate = new();
    // Open only while there's something to do; the Wi-Fi session (_channel) comes first when both are open.
    private PeerChannel? _bluetoothChannel;
    // The last move this phone heard the end of, for one whose link dropped before the answer came.
    private readonly ConcurrentDictionary<string, TaskCompletionSource<HandoffProgressMessage>> _endings = new(StringComparer.Ordinal);
    private int _introducing;
    private int _guarding;
    private int _lookingAround;

    public PhoneLinkClient(PeerStore store, string phoneName, PhoneAgent agent, IBeaconListener beacons, TimeProvider? time = null, PhoneLinkClientOptions? options = null,
        IBluetoothLink? bluetooth = null)
    {
        _stopping = _cts.Token;
        _store = store;
        _phoneName = phoneName;
        _agent = agent;
        _beacons = beacons;
        _time = time ?? TimeProvider.System;
        _options = options ?? new PhoneLinkClientOptions();
        _state = Computer is null ? ComputerLinkState.NotPaired : ComputerLinkState.Searching;
        _beacons.Heard += OnBeacon;
        _agent.Audio.Changed += OnAudioChanged;
        _bluetooth = bluetooth ?? NoBluetoothLink.Instance;
        _bluetoothListener = new BluetoothListener(_bluetooth, () => _started && Computer is not null, OnBluetoothConnected, _time);
        _bluetooth.Changed += OnBluetoothChanged;
        _store.Changed += (_, _) =>
        {
            _bluetoothListener.Update();
            Wake();
        };
    }

    private bool _started;

    /// <summary>The paired computer. The phone pairs with one computer at a time.</summary>
    public PairedPeer? Computer => _store.Peers.FirstOrDefault();

    public ComputerLinkState State => Link is not null ? ComputerLinkState.Online : _state == ComputerLinkState.Online ? ComputerLinkState.Searching : _state;

    /// <summary>What the open connection runs over; null while there is none.</summary>
    public LinkKind? Link =>
        _channel is { IsClosed: false } ? LinkKind.WiFi
        : _bluetoothChannel is { IsClosed: false } ? LinkKind.Bluetooth
        : null;

    /// <summary>No connection is open, but a move can open one over Bluetooth.</summary>
    public bool IsBluetoothReady => Link is null && CanDial;

    /// <summary>
    /// The computer could be reached over Bluetooth, were it not for this (Bluetooth is off, not allowed); or null. On a phone
    /// whose apps can never do it (the iPhone) there is nothing to put right, so nothing to say.
    /// </summary>
    public string? BluetoothBlocker => Computer?.Bluetooth is null || _bluetooth is NoBluetoothLink ? null : _bluetooth.Blocker;

    private bool CanDial => Computer?.Bluetooth is not null && _bluetooth.Blocker is null;

    private PeerChannel? OpenChannel => _channel is { IsClosed: false } wifi ? wifi : _bluetoothChannel is { IsClosed: false } bluetooth ? bluetooth : null;

    /// <summary>Computers in the phone's Bluetooth settings, to pair with when there's no shared Wi-Fi.</summary>
    public IReadOnlyList<BluetoothPeer> BluetoothComputers => _bluetooth.Blocker is null ? _bluetooth.KnownComputers : [];

    /// <summary>The computer's earbuds as it last reported them, while online.</summary>
    public IReadOnlyList<PeerDevice> ComputerDevices => _computerDevices;

    /// <summary>Why the last connection attempt failed, in words for the screen; null once online.</summary>
    public string? LastError { get; private set; }

    internal int HeardCount => _heard.Count;

    /// <summary>Computers heard recently that have pairing open.</summary>
    public IReadOnlyList<NearbyComputer> PairableComputers
    {
        get
        {
            var fresh = _time.GetUtcNow() - _options.BeaconFreshness;
            return [.. _heard.Values
                .Where(h => h.Beacon.Pairing && h.HeardAt >= fresh)
                .OrderBy(h => h.Beacon.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(h => new NearbyComputer(h.Beacon.Id, h.Beacon.Name, h.Endpoint, true))];
        }
    }

    /// <summary>State, the computer's earbuds or nearby computers changed. Any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>The computer reported progress on a move. Any thread.</summary>
    public event EventHandler<HandoffProgressMessage>? Progress;

    public void Start()
    {
        _started = true;
        _bluetoothListener.Update();
        _beacons.Start();
        if (_loop.IsCompleted)
        {
            _loop = Task.Run(() => RunAsync(_stopping));
        }
    }

    /// <summary>Dials a computer with pairing open and exchanges keys. Show the session's code; then call <see cref="FinishPairingAsync"/>.</summary>
    /// <exception cref="HandshakeException">The computer refused or the connection failed; the message is for the screen.</exception>
    public async Task<PairingSession> BeginPairingAsync(IPEndPoint computer, CancellationToken ct = default) =>
        await BeginPairingAsync(await DialAsync(computer, ct), ct);

    /// <summary>The same over Bluetooth, with a computer from <see cref="BluetoothComputers"/>.</summary>
    /// <exception cref="HandshakeException">The computer refused or couldn't be reached; the message is for the screen.</exception>
    public async Task<PairingSession> BeginPairingAsync(BluetoothPeer computer, CancellationToken ct = default)
    {
        await _dialling.WaitAsync(ct);
        try
        {
            return await BeginPairingAsync(await DialBluetoothAsync(computer.Address, computer.Name, _options.BluetoothDialTimeout, ct), ct);
        }
        catch (HandshakeException ex) when (ex.InnerException is not null)
        {
            // A computer with no phones offers nothing until pairing is open, so that's the likeliest reason.
            throw new HandshakeException($"Couldn't reach {computer.Name} over Bluetooth. In Samaat on the computer, open Settings and choose Pair a phone, then try again near it.");
        }
        finally
        {
            _dialling.Release();
        }
    }

    private async Task<PairingSession> BeginPairingAsync(FrameStream frames, CancellationToken ct)
    {
        try
        {
            return await Handshake.PairAsPhoneAsync(frames, _store.SelfId, _phoneName, ct);
        }
        catch
        {
            await frames.DisposeAsync();
            throw;
        }
    }

    /// <summary>Sends this side's answer. When both accepted, the computer replaces any earlier one and the phone connects to it.</summary>
    public async Task<bool> FinishPairingAsync(PairingSession session, bool accept, TimeSpan? timeout = null, IPEndPoint? endpoint = null, CancellationToken ct = default,
        string? bluetooth = null)
    {
        await using (session)
        {
            var paired = await session.CompleteAsync(accept, timeout ?? TimeSpan.FromMinutes(2), ct);
            if (!paired)
            {
                return false;
            }

            foreach (var old in _store.Peers.Where(p => p.Id != session.PeerId))
            {
                _store.Remove(old.Id);
            }

            _store.Add(new PairedPeer(session.PeerId, session.PeerName, session.Secret, _time.GetUtcNow(), endpoint?.ToString(), MessageCodec.BluetoothAddress(bluetooth)));
            LastError = null;
            Wake();
            return true;
        }
    }

    public async Task ForgetAsync()
    {
        foreach (var peer in _store.Peers)
        {
            _store.Remove(peer.Id);
        }

        foreach (var channel in new[] { _channel, _bluetoothChannel })
        {
            if (channel is not null)
            {
                await channel.DisposeAsync();
            }
        }
    }

    /// <summary>Asks the computer to move earbuds. The computer runs the move and reports progress on <see cref="Progress"/>.</summary>
    public async Task<HandoffResult> RequestMoveAsync(string address, HandoffDirection direction, CancellationToken ct = default)
    {
        var name = Computer?.Name ?? "the computer";
        if (await ReachAsync(ct) is not { } channel)
        {
            return new HandoffResult(HandoffOutcome.NotStarted, CantReach(name));
        }

        address = MessageCodec.NormalizeAddress(address);
        var ending = new TaskCompletionSource<HandoffProgressMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _endings[address] = ending;
        ReplyMessage reply;
        try
        {
            reply = await channel.RequestAsync(new StartHandoffMessage(address, direction), _options.MoveTimeout, _time, ct);
            if (reply.Outcome is null && channel.IsClosed)
            {
                return await HearHowItEndedAsync(name, address, direction, ending.Task, ct);
            }
        }
        finally
        {
            _endings.TryRemove(new KeyValuePair<string, TaskCompletionSource<HandoffProgressMessage>>(address, ending));
        }

        var outcome = reply.Outcome ?? (reply.Status == CommandStatus.Confirmed ? HandoffOutcome.Moved : HandoffOutcome.NotStarted);
        return new HandoffResult(outcome, reply.Message ?? reply.ToResult().UserMessage ?? "Moved.");
    }

    private string CantReach(string name) =>
        BluetoothBlocker is { } blocker ? $"Can't reach {name} on this Wi-Fi. {blocker}"
        : CanDial ? $"Can't reach {name} over Wi-Fi or Bluetooth. Make sure Samaat is running there and that this phone is near it."
        : $"Can't reach {name}. Make sure Samaat is running there and both are on the same Wi-Fi.";

    /// <summary>
    /// The link dropped while the computer was moving the earbuds. The computer finishes or undoes the move by itself, so
    /// look for it again and hear how that went; without word, go by where the earbuds are.
    /// </summary>
    private async Task<HandoffResult> HearHowItEndedAsync(
        string name, string address, HandoffDirection direction, Task<HandoffProgressMessage> ending, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stopping);
        ct = linked.Token;
        var deadline = Task.Delay(_options.TakeBackAfter, _time, ct);
        while (!ending.IsCompleted && !deadline.IsCompleted)
        {
            if (OpenChannel is null)
            {
                Wake();
                await ReachAsync(ct);
            }

            await Task.WhenAny(ending, deadline, Task.Delay(_options.RetryMin, _time, ct));
        }

        ct.ThrowIfCancellationRequested();
        if (ending.IsCompletedSuccessfully)
        {
            var heard = await ending;
            return new HandoffResult(heard.Outcome ?? HandoffOutcome.Moved, heard.Text);
        }

        var isHere = _agent.Audio.Devices.Any(d => d.Connected && MessageCodec.NormalizeAddress(d.Address) == address);
        var isThere = Link is not null && _computerDevices.Any(d => d.Connected && d.Address == address);
        return direction == HandoffDirection.ToPhone && isHere ? new HandoffResult(HandoffOutcome.Moved, "The earbuds are on this phone.")
            : direction == HandoffDirection.ToComputer && isThere ? new HandoffResult(HandoffOutcome.Moved, $"The earbuds are on {name}.")
            : new HandoffResult(isHere ? HandoffOutcome.RolledBack : HandoffOutcome.Stranded, isHere
                ? $"The link to {name} dropped during the move. The earbuds are on this phone."
                : $"The link to {name} dropped during the move. If the earbuds went quiet, connect them in Bluetooth settings.");
    }

    /// <summary>
    /// The app came to the front: connect now. Wi-Fi goes first; if it isn't up in a moment, look once over Bluetooth, so the
    /// screen shows where the earbuds are. That session closes by itself when nothing happens on it.
    /// </summary>
    public void LookForComputer()
    {
        Wake();
        if (!CanDial || Interlocked.Exchange(ref _lookingAround, 1) != 0)
        {
            return;
        }

        _ = SamaatLog.Guard("Phone link", "Looking for the computer over Bluetooth", async () =>
        {
            try
            {
                await Task.Delay(_options.WiFiHeadStart, _time, _stopping);
                if (OpenChannel is null)
                {
                    await ReachAsync(_stopping);
                }
            }
            catch (OperationCanceledException)
            {
                // Disposing.
            }
            finally
            {
                Volatile.Write(ref _lookingAround, 0);
            }
        });
    }

    /// <summary>A session the computer answers on: the open one, or a new one over Bluetooth. Null when it can't be reached.</summary>
    private async Task<PeerChannel?> ReachAsync(CancellationToken ct)
    {
        if (!CanDial)
        {
            return OpenChannel;
        }

        // With another way to go, an open session must prove itself: after leaving the Wi-Fi it looks connected for a while.
        while (OpenChannel is { } open)
        {
            if ((await open.RequestAsync(new PingMessage(), BluetoothTimes.Answer, _time, ct)).Status == CommandStatus.Confirmed)
            {
                return open;
            }

            await open.DisposeAsync();
        }

        await _dialling.WaitAsync(ct);
        try
        {
            if (OpenChannel is null && Computer is { Bluetooth: { } address } computer)
            {
                await OpenBluetoothAsync(await DialBluetoothAsync(address, computer.Name, _options.BluetoothDialTimeout, ct), computer, ct);
            }
        }
        catch (HandshakeException ex)
        {
            LastError = ex.Words;
            SamaatLog.Info("Phone link", "Connecting over Bluetooth failed", ex);
            Changed?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _dialling.Release();
        }

        return OpenChannel;
    }

    private async Task<FrameStream> DialBluetoothAsync(string address, string name, TimeSpan limit, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(limit, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stopping, timeout.Token);
        try
        {
            return new FrameStream(await _bluetooth.DialAsync(address, linked.Token));
        }
        catch (Exception ex) when (ex is IOException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            SamaatLog.Info("Phone link", "The computer didn't answer over Bluetooth", ex);
            throw new HandshakeException($"Couldn't reach {name} over Bluetooth. Make sure Samaat is running there and that this phone is near it.", ex);
        }
    }

    /// <summary>The handshake and the start of a Bluetooth session, whichever side opened the connection.</summary>
    private async Task<PeerChannel> OpenBluetoothAsync(FrameStream frames, PairedPeer computer, CancellationToken ct)
    {
        PeerChannel channel;
        try
        {
            channel = await Handshake.ConnectAsPhoneAsync(frames, _store.SelfId, computer.Id, computer.Secret, Hello, ct);
        }
        catch (Exception ex)
        {
            await frames.DisposeAsync();
            if (ex is IOException)
            {
                throw new HandshakeException("The connection dropped.");
            }

            throw;
        }

        PeerChannel? old;
        lock (_bluetoothGate)
        {
            old = _bluetoothChannel;
            _bluetoothChannel = channel;
        }

        if (old is not null)
        {
            await old.DisposeAsync();
        }

        channel.Closed += (_, _) =>
        {
            lock (_bluetoothGate)
            {
                if (ReferenceEquals(_bluetoothChannel, channel))
                {
                    _bluetoothChannel = null;
                }
            }

            OnSessionEnded();
        };
        LastError = null;
        channel.Start(HandleAsync, _options.KeepAlive, _time, _options.BluetoothIdle);
        await SendDevicesAsync(channel);
        Changed?.Invoke(this, EventArgs.Empty);
        return channel;
    }

    private HelloMessage Hello => new(_phoneName, "android", MessageCodec.ProtocolVersion, _bluetooth.OwnAddress, Computer?.Bluetooth is not null);

    private void OnBluetoothConnected(BluetoothConnection connection)
    {
        // Only the paired computer gets an answer: to anyone else in range the phone says nothing, not even its id.
        if (Computer is not { Bluetooth: { } known } computer || MessageCodec.BluetoothAddress(connection.RemoteAddress) != known)
        {
            connection.Stream.Dispose();
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await OpenBluetoothAsync(new FrameStream(connection.Stream), computer, _stopping);
            }
            catch (Exception ex) when (ex is HandshakeException or OperationCanceledException or ObjectDisposedException)
            {
                SamaatLog.Info("Phone link", "A connection from the computer over Bluetooth failed", ex);
            }
        });
    }

    private void OnBluetoothChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// What the computer said about itself over Wi-Fi: its Bluetooth address, for when there's no shared Wi-Fi. If it doesn't
    /// know this phone's yet, connect over Bluetooth once; Android won't tell an app its own address, but the computer sees it.
    /// </summary>
    private void Introduce(PairedPeer computer, HelloMessage hello)
    {
        if (hello.Bluetooth is not { } address)
        {
            return;
        }

        _store.UpdateBluetooth(computer.Id, address);
        if (hello.KnowsBluetooth != false || _bluetooth.Blocker is not null || Interlocked.Exchange(ref _introducing, 1) != 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await _dialling.WaitAsync(_stopping);
                try
                {
                    var frames = await DialBluetoothAsync(address, computer.Name, _options.BluetoothDialTimeout, _stopping);
                    var channel = await OpenBluetoothAsync(frames, computer, _stopping);
                    await channel.DisposeAsync();
                }
                finally
                {
                    _dialling.Release();
                }
            }
            catch (Exception ex) when (ex is HandshakeException or OperationCanceledException or ObjectDisposedException)
            {
                // Not near it, or its Bluetooth is off: the next Wi-Fi session tries again.
                SamaatLog.Info("Phone link", "Couldn't introduce this phone over Bluetooth", ex);
            }
            finally
            {
                Volatile.Write(ref _introducing, 0);
            }
        });
    }

    /// <summary>A session ended, on either link. If it was the last one and earbuds were on their way to the computer, see that they arrive.</summary>
    private void OnSessionEnded()
    {
        if (OpenChannel is null)
        {
            _computerDevices = [];
            if (_agent.HandedOver.Count > 0 && !_cts.IsCancellationRequested && Interlocked.Exchange(ref _guarding, 1) == 0)
            {
                _ = SamaatLog.Guard("Phone link", "Following up on a move whose link dropped", GuardAsync);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The phone let earbuds go for the computer and the link dropped before the computer said it has them. Ask it again over
    /// any link; if nobody has them once the computer's time is up, connect them here, so they never end up on neither.
    /// </summary>
    private async Task GuardAsync()
    {
        try
        {
            var deadline = Task.Delay(_options.TakeBackAfter, _time, _stopping);
            while (_agent.HandedOver.Count > 0 && !deadline.IsCompleted)
            {
                if (OpenChannel is null)
                {
                    Wake();
                    await ReachAsync(_stopping);
                }

                SettleWhatTheComputerHas();
                await Task.WhenAny(deadline, Task.Delay(_options.RetryMin, _time, _stopping));
            }

            _stopping.ThrowIfCancellationRequested();
            SettleWhatTheComputerHas();
            foreach (var address in _agent.HandedOver)
            {
                SamaatLog.Info("Phone link", "The computer doesn't have the earbuds this phone let go; taking them back");
                await _agent.TakeBackAsync(address, _stopping);
                _agent.Settle(address);
            }
        }
        catch (OperationCanceledException)
        {
            // Disposing.
        }
        finally
        {
            Volatile.Write(ref _guarding, 0);
        }
    }

    private void SettleWhatTheComputerHas()
    {
        foreach (var device in _computerDevices.Where(d => d.Connected))
        {
            _agent.Settle(device.Address);
        }
    }

    /// <summary>Wakes the connect loop now (the app came to the foreground, Wi-Fi changed).</summary>
    public void Wake()
    {
        if (!_stopping.IsCancellationRequested && _wake.CurrentCount == 0)
        {
            _wake.Release();
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        var retry = _options.RetryMin;
        while (!ct.IsCancellationRequested)
        {
            var computer = Computer;
            if (computer is null)
            {
                SetState(ComputerLinkState.NotPaired);
                await WaitAsync(Timeout.InfiniteTimeSpan, ct);
                continue;
            }

            var endpoint = FindEndpoint(computer);
            if (endpoint is null)
            {
                SetState(ComputerLinkState.Searching);
                await WaitAsync(_options.RetryMax, ct);
                continue;
            }

            SetState(ComputerLinkState.Connecting);
            PeerChannel? channel = null;
            try
            {
                var frames = await DialAsync(endpoint, ct);
                try
                {
                    channel = await Handshake.ConnectAsPhoneAsync(frames, _store.SelfId, computer.Id, computer.Secret,
                        Hello, ct);
                }
                catch
                {
                    await frames.DisposeAsync();
                    throw;
                }
            }
            catch (HandshakeException ex)
            {
                // With Bluetooth to fall back on, no shared Wi-Fi is not a fault worth showing.
                LastError = CanDial && !ex.Refused ? LastError : ex.Words;
                SamaatLog.Info("Phone link", "Connecting to the computer failed", ex);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }

            if (channel is null)
            {
                _failedEndpoint = endpoint;
                SetState(ComputerLinkState.Searching);
                await WaitAsync(retry, ct);
                retry = TimeSpan.FromTicks(Math.Min(retry.Ticks * 2, _options.RetryMax.Ticks));
                continue;
            }

            retry = _options.RetryMin;
            LastError = null;
            _failedEndpoint = null;
            _store.UpdateEndpoint(computer.Id, endpoint.ToString());
            Introduce(computer, channel.PeerHello);
            await RunSessionAsync(channel, ct);
        }
    }

    private async Task RunSessionAsync(PeerChannel channel, CancellationToken ct)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.Closed += (_, _) => closed.TrySetResult();
        _channel = channel;
        channel.Start(HandleAsync, _options.KeepAlive, _time);
        SetState(ComputerLinkState.Online);
        await SendDevicesAsync(channel);
        try
        {
            await closed.Task.WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            // Disposing.
        }

        _channel = null;
        await channel.DisposeAsync();
        OnSessionEnded();
        if (!ct.IsCancellationRequested)
        {
            SetState(ComputerLinkState.Searching);
        }
    }

    private async Task<ReplyMessage?> HandleAsync(PeerMessage message, CancellationToken ct)
    {
        switch (message)
        {
            case DeviceListMessage list:
                _computerDevices = [.. list.Devices.Select(d => d with { Address = MessageCodec.NormalizeAddress(d.Address) })];
                Changed?.Invoke(this, EventArgs.Empty);
                return null;
            case HandoffProgressMessage progress:
                if (progress.Stage == HandoffStage.Done)
                {
                    // Neither side got them while this phone was out of touch: the follow-up still has to take them back.
                    if (progress.Outcome != HandoffOutcome.Stranded || Volatile.Read(ref _guarding) == 0)
                    {
                        _agent.Settle(progress.Address);
                    }

                    if (_endings.TryGetValue(MessageCodec.NormalizeAddress(progress.Address), out var ending))
                    {
                        ending.TrySetResult(progress);
                    }
                }

                Progress?.Invoke(this, progress);
                return null;
            default:
                // Not the session's token: a connect the computer asked for goes on when the link drops. The computer has let
                // the earbuds go by then, and it asks again, or takes them back, when it finds the phone gone.
                return await _agent.HandleAsync(message, _stopping);
        }
    }

    private async Task SendDevicesAsync()
    {
        foreach (var channel in new[] { _channel, _bluetoothChannel })
        {
            if (channel is { IsClosed: false })
            {
                await SendDevicesAsync(channel);
            }
        }
    }

    private async Task SendDevicesAsync(PeerChannel channel)
    {
        try
        {
            await channel.SendAsync(new DeviceListMessage(_agent.ListDevices()));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // Dropped; the loop reconnects and sends the list again.
        }
    }

    private void OnAudioChanged(object? sender, EventArgs e) => _ = SendDevicesAsync();

    /// <summary>
    /// The newest beacon first, then the address that last worked, then an old beacon. A beacon isn't signed, so one with
    /// the computer's id and a wrong address must not lock the phone out: after a failure the next known address gets its turn.
    /// </summary>
    private IPEndPoint? FindEndpoint(PairedPeer computer)
    {
        _heard.TryGetValue(computer.Id, out var heard);
        var isFresh = heard is not null && heard.HeardAt >= _time.GetUtcNow() - _options.BeaconFreshness;
        var stored = IPEndPoint.TryParse(computer.Endpoint ?? "", out var parsed) ? parsed : null;
        IPEndPoint?[] known = isFresh ? [heard!.Endpoint, stored] : [stored, heard?.Endpoint];
        return known.FirstOrDefault(e => e is not null && !e.Equals(_failedEndpoint)) ?? known.FirstOrDefault(e => e is not null);
    }

    private void OnBeacon(object? sender, HeardBeacon heard)
    {
        HeardBeacon? previous;
        lock (_heardGate)
        {
            previous = _heard.TryGetValue(heard.Beacon.Id, out var old) ? old : null;
            if (previous is null && _heard.Count >= MaxHeard)
            {
                // Beacons are unauthenticated: random ids from the LAN must not grow this forever.
                _heard.TryRemove(_heard.MinBy(h => h.Value.HeardAt).Key, out _);
            }

            _heard[heard.Beacon.Id] = heard;
        }

        if (previous is null || (heard.Beacon.Id == Computer?.Id && _state != ComputerLinkState.Online && !Equals(previous.Endpoint, heard.Endpoint)))
        {
            Wake();
        }

        if (previous is null || previous.Beacon.Pairing != heard.Beacon.Pairing || previous.Beacon.Name != heard.Beacon.Name
            || !Equals(previous.Endpoint, heard.Endpoint))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>What the phone shows when it can't open a connection to the computer.</summary>
    internal static string DialError(SocketError error) => error == SocketError.ConnectionRefused
        ? "The computer refused the connection. Check that Samaat is running on it."
        : "Couldn't reach the computer. Check that both are on the same Wi-Fi.";

    private async Task<FrameStream> DialAsync(IPEndPoint endpoint, CancellationToken ct)
    {
        var client = new TcpClient(endpoint.AddressFamily) { NoDelay = true };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.ConnectTimeout);
        try
        {
            await client.ConnectAsync(endpoint, timeout.Token);
            return new FrameStream(client.GetStream());
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            client.Dispose();
            throw new HandshakeException("The computer didn't answer. Check that both are on the same Wi-Fi.");
        }
        catch (SocketException ex)
        {
            client.Dispose();
            throw new HandshakeException(DialError(ex.SocketErrorCode));
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private async Task WaitAsync(TimeSpan timeout, CancellationToken ct)
    {
        try
        {
            await _wake.WaitAsync(timeout, ct);
        }
        catch (OperationCanceledException)
        {
            // Disposing; the loop checks the token.
        }
    }

    private void SetState(ComputerLinkState state)
    {
        if (_state == state)
        {
            return;
        }

        _state = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async ValueTask DisposeAsync()
    {
        _beacons.Heard -= OnBeacon;
        _agent.Audio.Changed -= OnAudioChanged;
        await _cts.CancelAsync();
        await _loop.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _bluetooth.Changed -= OnBluetoothChanged;
        foreach (var channel in new[] { _channel, _bluetoothChannel })
        {
            if (channel is not null)
            {
                await channel.DisposeAsync();
            }
        }

        await _bluetoothListener.DisposeAsync();
        await _bluetooth.DisposeAsync();
        await _beacons.DisposeAsync();
        _cts.Dispose();
        _wake.Dispose();
    }
}
