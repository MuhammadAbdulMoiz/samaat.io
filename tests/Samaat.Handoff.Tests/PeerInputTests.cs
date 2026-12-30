using System.Net;
using System.Text;
using Samaat.Core.Commands;
using Samaat.Handoff.Discovery;
using Samaat.Handoff.Link;
using Samaat.Handoff.Moving;
using Samaat.Handoff.Pairing;
using Samaat.Handoff.Protocol;
using Samaat.Handoff.Security;
using Samaat.Handoff.Storage;

namespace Samaat.Handoff.Tests;

/// <summary>Everything the other device sends is a stranger's words until it's checked: names, lists, refusals and moves.</summary>
public class PeerInputTests
{
    [Theory]
    [InlineData("Pixel 8", "Pixel 8")]
    [InlineData("  Ayesha's\r\nphone\t2 ", "Ayesha's phone 2")]
    [InlineData("عبدالمعز کا فون", "عبدالمعز کا فون")]
    [InlineData("Zoë’s 📱 👨‍👩‍👧", "Zoë’s 📱 👨‍👩‍👧")]
    [InlineData("safe\u202Egnp.exe", "safegnp.exe")]
    [InlineData("a\u0000b\u001B[31mc", "ab[31mc")]
    [InlineData("\u2066\u2069\u0007 ", "Phone")]
    [InlineData("", "Phone")]
    [InlineData(null, "Phone")]
    public void Name_IsOneReadableLine(string? sent, string shown) => Assert.Equal(shown, PeerText.Name(sent, "Phone"));

    [Fact]
    public void LongNames_AreCut_BetweenWholeCharacters()
    {
        Assert.Equal(PeerText.MaxName, PeerText.Name(new string('n', 250_000)).Length);

        // 11 family emoji are 88 UTF-16 units; the cut keeps whole ones only.
        const string family = "👨‍👩‍👧";
        var cut = PeerText.Name(string.Concat(Enumerable.Repeat(family, 11)));
        Assert.True(cut.Length <= PeerText.MaxName);
        Assert.Equal("", cut.Replace(family, ""));
    }

    [Fact]
    public void DeviceList_IsCapped_AndBrokenEntriesAreDropped()
    {
        var many = Enumerable.Range(0, 1000).Select(i => new PeerDevice($"AA:BB:CC:DD:{i / 256:X2}:{i % 256:X2}", "Buds", true, true, true)).ToList();
        var list = Assert.IsType<DeviceListMessage>(MessageCodec.Decode(MessageCodec.Encode(new DeviceListMessage(many))));
        Assert.Equal(PeerText.MaxDevices, list.Devices.Count);

        var broken = Assert.IsType<DeviceListMessage>(MessageCodec.Decode(
            """{"type":"devices","devices":[null,{"name":"No address"},{"address":"AA","name":null,"connected":true}]}"""u8));
        var only = Assert.Single(broken.Devices);
        Assert.Equal(("AA", "Earbuds", true), (only.Address, only.Name, only.Connected));
    }

    [Theory]
    [InlineData("""{"type":"devices"}""")]
    [InlineData("""{"type":"startHandoff","id":4,"direction":"ToPhone"}""")]
    [InlineData("""{"type":"startHandoff","id":4,"address":"AA","direction":7}""")]
    [InlineData("""{"type":"connectAudio","id":4}""")]
    [InlineData("""{"type":"releaseAudio","id":4,"address":""}""")]
    [InlineData("""{"type":"progress","address":"AA","direction":"ToPhone","stage":99,"text":"x"}""")]
    [InlineData("""{"type":"reply","replyTo":1,"status":42}""")]
    public void MessagesWithoutWhatTheyNeed_AreIgnored(string json) => Assert.Null(MessageCodec.Decode(Encoding.UTF8.GetBytes(json)));

    [Fact]
    public void ProgressFromAnOlderComputer_StillReads()
    {
        var progress = Assert.IsType<HandoffProgressMessage>(MessageCodec.Decode(
            """{"type":"progress","address":"AA","direction":"ToPhone","stage":"Done","text":"Moved."}"""u8));
        Assert.Null(progress.Outcome);
        Assert.False(progress.Failed);
    }

    [Fact]
    public async Task RefusalText_IsCleanedBeforeItReachesTheScreen()
    {
        await using var pair = await LoopbackPair.CreateAsync();
        var phone = Handshake.PairAsPhoneAsync(pair.Client, "phone-1", "Pixel");
        await Handshake.ReadStepAsync(pair.Server, default);
        await Handshake.RefuseAsync(pair.Server, "Not\nnow\u202E " + new string('x', 5000));

        var error = await Assert.ThrowsAsync<HandshakeException>(() => phone);
        Assert.StartsWith("Not now x", error.Message);
        Assert.Equal(PeerText.MaxMessage, error.Message.Length);
    }
}

/// <summary>What the two screens show must follow the moves as they happened, in order and with the right ending.</summary>
public sealed class LinkOrderTests : IAsyncDisposable
{
    private readonly InMemoryBeaconBus _bus = new();
    private readonly List<IAsyncDisposable> _owned = [];

    private PhoneLinkHost Host(PeerStore? store = null, PhoneLinkHostOptions? options = null, TimeProvider? time = null)
    {
        var host = new PhoneLinkHost(store ?? new PeerStore(null), options ?? new PhoneLinkHostOptions("Desk PC") { BindAddress = IPAddress.Loopback, Port = 0 },
            () => [], _bus.CreateSender(), time);
        _owned.Add(host);
        return host;
    }

    private PhoneLinkClient Phone(PeerStore? store = null, PhoneLinkClientOptions? options = null)
    {
        var phone = new PhoneLinkClient(store ?? new PeerStore(null), "Pixel", new PhoneAgent(new FakePhoneAudio()), _bus.CreateListener(), options: options);
        _owned.Add(phone);
        return phone;
    }

    [Fact]
    public async Task News_IsHandledInTheOrderItWasSent()
    {
        await using var pair = await LoopbackPair.CreateAsync();
        var secret = new byte[32];
        var phoneSide = Handshake.ConnectAsPhoneAsync(pair.Client, "phone-1", "pc-1", secret, new HelloMessage("Pixel", "android", 1));
        var hello = await Handshake.ReadStepAsync(pair.Server, default);
        await using var computer = await Handshake.AcceptAsComputerAsync(pair.Server, hello, "pc-1", secret, new HelloMessage("Desk PC", "windows", 1));
        await using var phone = await phoneSide;

        const int count = 300;
        var seen = new System.Collections.Concurrent.ConcurrentQueue<string>();
        computer.Start((_, _) => Task.FromResult<ReplyMessage?>(null));
        for (var i = 0; i < count; i++)
        {
            await computer.SendAsync(new HandoffProgressMessage("AA", HandoffDirection.ToPhone, HandoffStage.Connecting, $"{i}"));
        }

        // Started last, so the whole burst is waiting and the messages come off the wire back to back.
        phone.Start((message, _) =>
        {
            if (message is HandoffProgressMessage progress)
            {
                seen.Enqueue(progress.Text);
            }

            return Task.FromResult<ReplyMessage?>(null);
        });

        await Eventually.TrueAsync(() => seen.Count == count, "every message to arrive");
        Assert.Equal(Enumerable.Range(0, count).Select(i => $"{i}"), seen);
    }

    [Fact]
    public async Task ALongRequest_DoesNotHoldUpNews()
    {
        await using var pair = await LoopbackPair.CreateAsync();
        var secret = new byte[32];
        var phoneSide = Handshake.ConnectAsPhoneAsync(pair.Client, "phone-1", "pc-1", secret, new HelloMessage("Pixel", "android", 1));
        var hello = await Handshake.ReadStepAsync(pair.Server, default);
        await using var computer = await Handshake.AcceptAsComputerAsync(pair.Server, hello, "pc-1", secret, new HelloMessage("Desk PC", "windows", 1));
        await using var phone = await phoneSide;

        var release = new TaskCompletionSource();
        var news = new TaskCompletionSource();
        phone.Start(async (message, _) =>
        {
            if (message is ConnectAudioMessage)
            {
                await release.Task;
                return new ReplyMessage(0, CommandStatus.Confirmed);
            }

            news.TrySetResult();
            return null;
        });
        computer.Start((_, _) => Task.FromResult<ReplyMessage?>(null));

        var request = computer.RequestAsync(new ConnectAudioMessage("AA"), TimeSpan.FromSeconds(10));
        await computer.SendAsync(new HandoffProgressMessage("AA", HandoffDirection.ToPhone, HandoffStage.Connecting, "x"));
        await news.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(request.IsCompleted);

        release.SetResult();
        Assert.Equal(CommandStatus.Confirmed, (await request).Status);
    }

    [Fact]
    public async Task APromptNobodyAnswers_EndsWithThePairingWindow_AndFreesItsPlace()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var store = new PeerStore(null);
        store.Add(new PairedPeer("other", "Galaxy", new byte[32], DateTimeOffset.UnixEpoch)); // keeps the listener open after pairing closes
        var host = Host(store, time: time);
        PairingRequest? prompt = null;
        host.PairingRequested += (_, r) => prompt = r;
        host.Start();
        host.OpenPairing();
        var endpoint = new IPEndPoint(IPAddress.Loopback, host.Port!.Value);
        var phone = Phone();
        await using var session = await phone.BeginPairingAsync(endpoint);
        await Eventually.TrueAsync(() => prompt is not null, "the prompt");

        time.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));

        Assert.False(await prompt!.PhoneDecision.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(prompt.HasExpired);
        Assert.False(await session.PeerDecision.WaitAsync(TimeSpan.FromSeconds(5))); // the phone's code goes too
        Assert.False(await prompt.AcceptAsync()); // too late: a click on the old prompt pairs nothing
        Assert.Single(store.Peers);

        var first = prompt;
        host.OpenPairing();
        await using var next = await phone.BeginPairingAsync(endpoint);
        await Eventually.TrueAsync(() => !ReferenceEquals(prompt, first), "the next phone's prompt");
        Assert.False(prompt.HasExpired);
    }

    [Fact]
    public async Task ABeaconWithTheWrongAddress_DoesNotLockAPairedPhoneOut()
    {
        var secret = RandomSecret();
        var computerStore = new PeerStore(null);
        var phoneStore = new PeerStore(null);
        var host = Host(computerStore);
        computerStore.Add(new PairedPeer(phoneStore.SelfId, "Pixel", secret, DateTimeOffset.UnixEpoch));
        host.Start();
        phoneStore.Add(new PairedPeer(computerStore.SelfId, "Desk PC", secret, DateTimeOffset.UnixEpoch, $"127.0.0.1:{host.Port}"));

        // Someone on the network keeps announcing our computer's id with an address where nothing answers.
        using var nothing = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        nothing.Start();
        var deadPort = ((IPEndPoint)nothing.LocalEndpoint).Port;
        nothing.Stop();
        var phone = Phone(phoneStore, new PhoneLinkClientOptions { RetryMin = TimeSpan.FromMilliseconds(20), RetryMax = TimeSpan.FromMilliseconds(50) });
        using var spoofing = new CancellationTokenSource();
        void Spoof() => _bus.Publish(new Beacon(1, computerStore.SelfId, "Desk PC", deadPort, true));
        Spoof();
        phone.Start();
        await using var timer = new Timer(_ => Spoof(), null, 0, 10);

        await Eventually.TrueAsync(() => phone.State == ComputerLinkState.Online, "the phone to reach the real computer");
        Assert.Equal($"127.0.0.1:{host.Port}", phoneStore.Find(computerStore.SelfId)!.Endpoint);
    }

    private static byte[] RandomSecret() => System.Security.Cryptography.RandomNumberGenerator.GetBytes(KeyDerivation.SecretLength);

    public async ValueTask DisposeAsync()
    {
        foreach (var item in _owned)
        {
            await item.DisposeAsync();
        }
    }
}
