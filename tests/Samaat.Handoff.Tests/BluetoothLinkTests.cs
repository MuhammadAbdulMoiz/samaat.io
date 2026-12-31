using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Handoff.Bluetooth;
using Samaat.Handoff.Discovery;
using Samaat.Handoff.Moving;
using Samaat.Handoff.Pairing;
using Samaat.Handoff.Protocol;
using Samaat.Handoff.Storage;

namespace Samaat.Handoff.Tests;

/// <summary>The Wi-Fi between the two, as something a test can cut.</summary>
internal sealed class WiFiCable : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentBag<TcpClient> _open = [];
    private volatile bool _cut;

    public WiFiCable(Func<int> port)
    {
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                var phone = await _listener.AcceptTcpClientAsync();
                if (_cut)
                {
                    phone.Dispose();
                    continue;
                }

                var computer = new TcpClient();
                await computer.ConnectAsync(IPAddress.Loopback, port());
                _open.Add(phone);
                _open.Add(computer);
                _ = phone.GetStream().CopyToAsync(computer.GetStream()).ContinueWith(_ => computer.Dispose(), TaskScheduler.Default);
                _ = computer.GetStream().CopyToAsync(phone.GetStream()).ContinueWith(_ => phone.Dispose(), TaskScheduler.Default);
            }
        });
    }

    public IPEndPoint PhoneDials => (IPEndPoint)_listener.LocalEndpoint;

    public void Cut()
    {
        _cut = true;
        while (_open.TryTake(out var client))
        {
            client.Dispose();
        }
    }

    public void Dispose()
    {
        Cut();
        _listener.Dispose();
    }
}

/// <summary>The computer and the phone linked straight over Bluetooth, alone and next to Wi-Fi, with a simulated radio.</summary>
public sealed class BluetoothLinkTests : IAsyncDisposable
{
    private const string Buds = FakeLinkDevice.DefaultAddress;
    private const string ComputerRadio = "10:00:00:00:00:01";
    private const string PhoneRadio = "20:00:00:00:00:02";

    private readonly FakeAir _air = new();
    private readonly FakeBluetooth _computerBluetooth;
    private readonly FakeBluetooth _phoneBluetooth;
    private readonly InMemoryBeaconBus _bus = new();
    private readonly FakeLinkDevice _buds = new();
    private readonly FakePhoneAudio _phoneAudio = new FakePhoneAudio().With(Buds, connected: false);
    private readonly PeerStore _computerStore = new(null);
    private readonly PeerStore _phoneStore = new(null);
    private readonly PhoneLinkHost _host;
    private readonly PhoneLinkClient _client;
    private WiFiCable? _wifi;

    public BluetoothLinkTests()
    {
        _computerBluetooth = _air.Device(ComputerRadio, tellsItsAddress: true);
        _phoneBluetooth = _air.Device(PhoneRadio, tellsItsAddress: false);
        _host = new PhoneLinkHost(_computerStore,
            new PhoneLinkHostOptions("Desk PC")
            {
                BindAddress = IPAddress.Loopback,
                Port = 0,
                BeaconInterval = TimeSpan.FromMilliseconds(100),
                BluetoothIdle = TimeSpan.FromMilliseconds(1500),
                ReachAgainTimeout = TimeSpan.FromSeconds(1),
            },
            () => [_buds], _bus.CreateSender(), bluetooth: _computerBluetooth);
        _client = new PhoneLinkClient(_phoneStore, "Pixel", new PhoneAgent(_phoneAudio), _bus.CreateListener(),
            options: new PhoneLinkClientOptions
            {
                RetryMin = TimeSpan.FromMilliseconds(50),
                RetryMax = TimeSpan.FromMilliseconds(200),
                BluetoothIdle = TimeSpan.FromMilliseconds(1500),
                WiFiHeadStart = TimeSpan.FromMilliseconds(50),
                TakeBackAfter = TimeSpan.FromSeconds(3),
            },
            bluetooth: _phoneBluetooth);
    }

    private string PhoneId => _phoneStore.SelfId;

    /// <summary>Paired earlier. Without <paramref name="wifi"/> the two share no network at all.</summary>
    private async Task StartPairedAsync(bool wifi = false, bool addressesKnown = true)
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        _wifi = wifi ? new WiFiCable(() => _host.Port!.Value) : null;
        _computerStore.Add(new PairedPeer(PhoneId, "Pixel", secret, DateTimeOffset.UnixEpoch, Bluetooth: addressesKnown ? PhoneRadio : null));
        _phoneStore.Add(new PairedPeer(_computerStore.SelfId, "Desk PC", secret, DateTimeOffset.UnixEpoch, _wifi?.PhoneDials.ToString(),
            addressesKnown ? ComputerRadio : null));
        _host.Start();
        _client.Start();
        await Eventually.TrueAsync(() => _air.IsListening(ComputerRadio) && _air.IsListening(PhoneRadio), "both to offer their Bluetooth service");
        if (wifi)
        {
            await Eventually.TrueAsync(() => _client.Link == LinkKind.WiFi && _host.Phones.Single().Link == LinkKind.WiFi, "the Wi-Fi link");
            await Eventually.TrueAsync(() => _host.Phones.Single().FindDevice(Buds) is not null, "the phone's list");
        }
    }

    private void OnPhone()
    {
        _buds.Connection = ConnectionState.Disconnected;
        _phoneAudio.With(Buds, connected: true);
    }

    private bool IsOnPhone => _phoneAudio.Devices.Single().Connected;

    private bool IsOnComputer => _buds.Connection == ConnectionState.Connected;

    [Fact]
    public async Task NoSharedWiFi_NothingIsOpen_UntilAMoveNeedsIt()
    {
        await StartPairedAsync();

        await Task.Delay(300);

        Assert.Equal(0, _air.Connections);
        Assert.True(_client.IsBluetoothReady);
        Assert.Null(_client.Link);
        var phone = _host.Phones.Single();
        Assert.False(phone.Online);
        Assert.True(phone.BluetoothReady);
    }

    [Fact]
    public async Task ComputerStarts_MovesBothWaysOverBluetooth_ThenCloses()
    {
        await StartPairedAsync();
        var seen = new ConcurrentQueue<string>();
        _host.Activity += (_, a) => seen.Enqueue(a.Progress.Text);

        var there = await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone);

        Assert.True(there.Succeeded, there.Message);
        Assert.True(IsOnPhone);
        Assert.False(IsOnComputer);
        Assert.Contains("Connecting to Pixel over Bluetooth…", seen);
        Assert.Equal(LinkKind.Bluetooth, _host.Phones.Single().Link);

        var back = await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToComputer);

        Assert.True(back.Succeeded, back.Message);
        Assert.True(IsOnComputer);
        Assert.False(IsOnPhone);
        Assert.Equal(1, _air.Connections);
        await Eventually.TrueAsync(() => _client.Link is null && !_host.Phones.Single().Online, "the unused link to close");
        Assert.True(_client.IsBluetoothReady);
    }

    [Fact]
    public async Task PhoneStarts_MovesBothWaysOverBluetooth()
    {
        await StartPairedAsync();

        var here = await _client.RequestMoveAsync(Buds, HandoffDirection.ToPhone);

        Assert.Equal(HandoffOutcome.Moved, here.Outcome);
        Assert.True(IsOnPhone);

        var back = await _client.RequestMoveAsync(Buds, HandoffDirection.ToComputer);

        Assert.Equal(HandoffOutcome.Moved, back.Outcome);
        Assert.True(IsOnComputer);
        Assert.False(IsOnPhone);
    }

    [Fact]
    public async Task AMoveSlowerThanTheIdleLimit_KeepsTheLinkOpen()
    {
        await StartPairedAsync();
        _phoneAudio.ConnectGate = new TaskCompletionSource();

        var move = _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone);
        await Eventually.TrueAsync(() => _phoneAudio.Calls.Count == 1, "the phone to start connecting");
        await Task.Delay(2200);
        Assert.Equal(LinkKind.Bluetooth, _client.Link);
        _phoneAudio.ConnectGate.SetResult();

        Assert.Equal(HandoffOutcome.Moved, (await move).Outcome);
        Assert.Equal(1, _air.Connections);
    }

    [Fact]
    public async Task OpeningTheApp_LooksOnce_AndShowsWhereTheEarbudsAre()
    {
        await StartPairedAsync();

        _client.LookForComputer();
        _client.LookForComputer();

        await Eventually.TrueAsync(() => _client.Link == LinkKind.Bluetooth && _client.ComputerDevices.Any(d => d.Address == Buds && d.Connected), "the computer's list");
        Assert.Equal(ComputerLinkState.Online, _client.State);
        await Eventually.TrueAsync(() => _client.Link is null, "the unused link to close");
        await Task.Delay(300);
        Assert.Equal(1, _air.Connections);
    }

    [Fact]
    public async Task PairingWithoutWiFi_SameCodeOnBoth_ThenEitherSideCanMove()
    {
        _host.Start();
        _client.Start();
        PairingRequest? request = null;
        _host.PairingRequested += (_, r) => request = r;
        _host.OpenPairing();
        await Eventually.TrueAsync(() => _air.IsListening(ComputerRadio), "the computer's Bluetooth service");
        _phoneBluetooth.KnownComputers = [new BluetoothPeer(ComputerRadio, "Desk PC")];

        var session = await _client.BeginPairingAsync(_client.BluetoothComputers.Single());
        await Eventually.TrueAsync(() => request is not null, "the prompt on the computer");
        Assert.Equal(session.Code, request!.Code);
        var results = await Task.WhenAll(_client.FinishPairingAsync(session, true, bluetooth: ComputerRadio), request.AcceptAsync());

        Assert.Equal([true, true], results);
        Assert.Equal(PhoneRadio, _computerStore.Peers.Single().Bluetooth);
        Assert.Equal(ComputerRadio, _phoneStore.Peers.Single().Bluetooth);
        await Eventually.TrueAsync(() => _air.IsListening(PhoneRadio), "the phone's Bluetooth service");
        Assert.True((await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone)).Succeeded);
        Assert.True((await _client.RequestMoveAsync(Buds, HandoffDirection.ToComputer)).Succeeded);
    }

    [Fact]
    public async Task PairingClosed_IsRefusedOverBluetoothToo()
    {
        await StartPairedAsync();

        var error = await Assert.ThrowsAsync<HandshakeException>(() => _client.BeginPairingAsync(new BluetoothPeer(ComputerRadio, "Desk PC")));

        Assert.True(error.Refused);
        Assert.Contains("Pair a phone", error.Message);
    }

    [Fact]
    public async Task PairedOverWiFi_BothLearnTheOthersBluetoothAddress_AndWiFiStaysTheLink()
    {
        await StartPairedAsync(wifi: true, addressesKnown: false);

        await Eventually.TrueAsync(() => _phoneStore.Peers.Single().Bluetooth == ComputerRadio, "the phone to learn the computer's address");
        await Eventually.TrueAsync(() => _computerStore.Peers.Single().Bluetooth == PhoneRadio, "the computer to learn the phone's address");
        Assert.Equal(1, _air.Connections);
        Assert.Equal(LinkKind.WiFi, _client.Link);
        Assert.Equal(LinkKind.WiFi, _host.Phones.Single().Link);
    }

    [Fact]
    public async Task BothPossible_WiFiIsUsed_AndBluetoothStaysClosed()
    {
        await StartPairedAsync(wifi: true);

        Assert.True((await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone)).Succeeded);
        Assert.True((await _client.RequestMoveAsync(Buds, HandoffDirection.ToComputer)).Succeeded);

        Assert.Equal(0, _air.Connections);
    }

    [Fact]
    public async Task WiFiDropsWhileThePhoneIsConnecting_TheMoveFinishesOverBluetooth()
    {
        await StartPairedAsync(wifi: true);
        _phoneAudio.ConnectGate = new TaskCompletionSource();

        var move = _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone);
        await Eventually.TrueAsync(() => _phoneAudio.Calls.Count == 1, "the phone to start connecting");
        _wifi!.Cut();
        await Eventually.TrueAsync(() => _air.Connections > 0, "Bluetooth to take over");
        await Task.Delay(100);
        _phoneAudio.ConnectGate.SetResult();
        var result = await move;

        Assert.Equal(HandoffOutcome.Moved, result.Outcome);
        Assert.True(IsOnPhone);
        Assert.False(IsOnComputer);
        // Asked twice, connected once.
        Assert.Single(_phoneAudio.Calls);
        Assert.Equal(["pc.disconnect"], _buds.Calls);
    }

    [Fact]
    public async Task PhoneStarts_AndTheLinkDropsForGood_ComputerTakesThemBack_AndThePhoneSaysWhatItKnows()
    {
        await StartPairedAsync();
        _phoneAudio.HangConnect = true;

        var move = _client.RequestMoveAsync(Buds, HandoffDirection.ToPhone);
        await Eventually.TrueAsync(() => _phoneAudio.Calls.Count == 1, "the phone to start connecting");
        _air.WalkAway();

        await Eventually.TrueAsync(() => IsOnComputer, "the computer to take the earbuds back");
        var result = await move;
        Assert.False(result.Succeeded);
        Assert.Contains("dropped during the move", result.Message);
    }

    [Fact]
    public async Task LinkDropsAfterThePhoneLetGo_ComputerHasThem_PhoneLeavesThemThereAndHearsIt()
    {
        await StartPairedAsync();
        OnPhone();
        _host.Activity += (_, a) =>
        {
            if (a.Progress is { Stage: HandoffStage.Connecting })
            {
                _air.DropConnections();
            }
        };

        var result = await _client.RequestMoveAsync(Buds, HandoffDirection.ToComputer);

        Assert.Equal(HandoffOutcome.Moved, result.Outcome);
        Assert.True(IsOnComputer);
        await Task.Delay(3500); // past the time the phone would take them back
        Assert.False(IsOnPhone);
        Assert.DoesNotContain(_phoneAudio.Calls, c => c.StartsWith("connect"));
    }

    [Fact]
    public async Task LinkDropsAfterThePhoneLetGo_ComputerCantConnect_PhoneTakesThemBack()
    {
        await StartPairedAsync();
        OnPhone();
        _buds.ConnectResults.Enqueue(CommandResult.Rejected("no"));
        _buds.ConnectResults.Enqueue(CommandResult.Rejected("still no"));
        _host.Activity += (_, a) =>
        {
            if (a.Progress is { Stage: HandoffStage.Connecting })
            {
                _air.WalkAway();
            }
        };

        var result = await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToComputer);

        Assert.Equal(HandoffOutcome.Stranded, result.Outcome);
        await Eventually.TrueAsync(() => IsOnPhone, "the phone to take the earbuds back");
    }

    [Fact]
    public async Task ThePhonesAnswerToLettingGoIsLost_ComputerStillConnectsThem()
    {
        await StartPairedAsync();
        OnPhone();
        // The phone lets go, and the link drops before it can say so.
        _phoneAudio.Changed += (_, _) =>
        {
            if (!IsOnPhone)
            {
                _air.WalkAway();
            }
        };

        var result = await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToComputer);

        Assert.Equal(HandoffOutcome.Moved, result.Outcome);
        Assert.True(IsOnComputer);
    }

    [Fact]
    public async Task OutOfRange_NothingChanges_AndTheReasonIsPlain()
    {
        await StartPairedAsync();
        _air.WalkAway();

        var fromComputer = await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone);
        var fromPhone = await _client.RequestMoveAsync(Buds, HandoffDirection.ToPhone);

        Assert.Equal(HandoffOutcome.NotStarted, fromComputer.Outcome);
        Assert.Contains("Couldn't reach Pixel over Wi-Fi or Bluetooth", fromComputer.Message);
        Assert.Equal(HandoffOutcome.NotStarted, fromPhone.Outcome);
        Assert.Contains("Can't reach Desk PC over Wi-Fi or Bluetooth", fromPhone.Message);
        Assert.True(IsOnComputer);
        Assert.Empty(_buds.Calls);
    }

    [Fact]
    public async Task BluetoothOff_SaysSo_StopsOffering_AndComesBackByItself()
    {
        await StartPairedAsync();

        _phoneBluetooth.Blocker = "Bluetooth is off on the phone.";
        await Eventually.TrueAsync(() => !_air.IsListening(PhoneRadio), "the phone to stop offering its service");
        var fromPhone = await _client.RequestMoveAsync(Buds, HandoffDirection.ToPhone);
        _computerBluetooth.Blocker = "Bluetooth is off on this computer.";
        var fromComputer = await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone);

        Assert.Equal("Can't reach Desk PC on this Wi-Fi. Bluetooth is off on the phone.", fromPhone.Message);
        Assert.Equal("Pixel isn't connected over Wi-Fi. Bluetooth is off on this computer.", fromComputer.Message);
        Assert.False(_client.IsBluetoothReady);
        Assert.False(_host.Phones.Single().BluetoothReady);

        _phoneBluetooth.Blocker = null;
        _computerBluetooth.Blocker = null;
        await Eventually.TrueAsync(() => _air.IsListening(ComputerRadio) && _air.IsListening(PhoneRadio), "both to offer their service again");
        Assert.True((await _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone)).Succeeded);
    }

    [Fact]
    public async Task APhoneThatCanNeverLinkOverBluetooth_TalksOfWiFiOnly()
    {
        _phoneStore.Add(new PairedPeer("pc", "Desk PC", RandomNumberGenerator.GetBytes(32), DateTimeOffset.UnixEpoch, Bluetooth: ComputerRadio));
        await using var iPhone = new PhoneLinkClient(_phoneStore, "iPhone", new PhoneAgent(_phoneAudio), _bus.CreateListener());

        Assert.Null(iPhone.BluetoothBlocker);
        Assert.False(iPhone.IsBluetoothReady);
        Assert.Empty(iPhone.BluetoothComputers);
        var move = await iPhone.RequestMoveAsync(Buds, HandoffDirection.ToPhone);
        Assert.Equal("Can't reach Desk PC. Make sure Samaat is running there and both are on the same Wi-Fi.", move.Message);
    }

    [Fact]
    public async Task AStrangerInRange_GetsNothingFromThePhone_AndNoSessionFromTheComputer()
    {
        await StartPairedAsync();

        await using var toPhone = await _air.ConnectAsync("66:66:66:66:66:66", PhoneRadio, default);
        Assert.Equal(0, await toPhone.ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));

        await using var toComputer = new FrameStream(await _air.ConnectAsync("66:66:66:66:66:66", ComputerRadio, default));
        var error = await Assert.ThrowsAsync<HandshakeException>(() => Handshake.ConnectAsPhoneAsync(
            toComputer, "stranger", _computerStore.SelfId, RandomNumberGenerator.GetBytes(32), new HelloMessage("X", "android", 1)));
        Assert.True(error.Refused);
        Assert.Equal(PhoneRadio, _computerStore.Peers.Single().Bluetooth);
    }

    [Fact]
    public async Task AStrangerWithThePhonesId_ButNotItsKey_DoesNotReplaceItsAddress()
    {
        await StartPairedAsync();

        await using var frames = new FrameStream(await _air.ConnectAsync("66:66:66:66:66:66", ComputerRadio, default));
        await Assert.ThrowsAsync<HandshakeException>(() => Handshake.ConnectAsPhoneAsync(
            frames, PhoneId, _computerStore.SelfId, RandomNumberGenerator.GetBytes(32), new HelloMessage("Pixel", "android", 1)));

        await Task.Delay(200);
        Assert.Equal(PhoneRadio, _computerStore.Peers.Single().Bluetooth);
        Assert.False(_host.Phones.Single().Online);
    }

    [Fact]
    public async Task AlreadyBeingMoved_TheSecondAskIsRefused()
    {
        await StartPairedAsync();
        _phoneAudio.ConnectGate = new TaskCompletionSource();
        var first = _host.MoveAsync(_buds, PhoneId, HandoffDirection.ToPhone);
        await Eventually.TrueAsync(() => _phoneAudio.Calls.Count == 1, "the first move");

        var second = await _client.RequestMoveAsync(Buds, HandoffDirection.ToComputer);
        _phoneAudio.ConnectGate.SetResult();

        Assert.Equal(HandoffOutcome.NotStarted, second.Outcome);
        Assert.Contains("already being moved", second.Message);
        Assert.Equal(HandoffOutcome.Moved, (await first).Outcome);
    }

    [Fact]
    public async Task NothingIsOffered_UntilPairedOrPairing_AndForgettingEndsIt()
    {
        _host.Start();
        _client.Start();
        await Task.Delay(100);
        Assert.False(_host.IsListeningOverBluetooth);
        Assert.False(_air.IsListening(PhoneRadio));

        await StartPairedAsync();
        _host.Forget(PhoneId);
        await _client.ForgetAsync();

        await Eventually.TrueAsync(() => !_air.IsListening(ComputerRadio) && !_air.IsListening(PhoneRadio), "both services to stop");
        Assert.False(_client.IsBluetoothReady);
    }

    [Theory]
    [InlineData("aa-bb-cc-dd-ee-0f", "AA:BB:CC:DD:EE:0F")]
    [InlineData("AA:BB:CC:DD:EE:0F", "AA:BB:CC:DD:EE:0F")]
    [InlineData("02:00:00:00:00:00", null)]
    [InlineData("00:00:00:00:00:00", null)]
    [InlineData("AA:BB:CC:DD:EE:0G", null)]
    [InlineData("AA:BB:CC:DD:EE", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void OnlyARealAddress_IsKept(string? sent, string? kept) => Assert.Equal(kept, MessageCodec.BluetoothAddress(sent));

    [Fact]
    public void TheBluetoothAddress_SurvivesARestart_AndOldFilesStillLoad()
    {
        var path = Path.Combine(Path.GetTempPath(), $"samaat-{Guid.NewGuid():N}.json");
        try
        {
            var store = new PeerStore(path);
            store.Add(new PairedPeer("pc", "Desk PC", [1, 2, 3], DateTimeOffset.UnixEpoch));
            Assert.Null(new PeerStore(path).Peers.Single().Bluetooth);

            Assert.True(store.UpdateBluetooth("pc", ComputerRadio));
            Assert.False(store.UpdateBluetooth("pc", ComputerRadio));

            Assert.Equal(ComputerRadio, new PeerStore(path).Peers.Single().Bluetooth);
        }
        finally
        {
            File.Delete(path);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _host.DisposeAsync();
        _wifi?.Dispose();
    }
}
