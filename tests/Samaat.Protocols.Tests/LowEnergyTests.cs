// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Drivers;
using Samaat.Protocols.Serial;
using Samaat.Transport;

namespace Samaat.Protocols.Tests;

/// <summary>
/// Earbuds that answer over Bluetooth LE at an address of their own (JBL, QCY). Two things matter: that what real ones
/// sent is read right, and that somebody else's pair nearby is never talked to beyond the question who it is, and never
/// shown or changed. The answers are recordings of the project named beside them; the Bluetooth addresses are made up.
/// </summary>
public sealed class LowEnergyTests
{
    private const ulong Mine = 0x112233445566;
    private const string MineInAFrame = "66 55 44 33 22 11";
    private const string TheirsInAFrame = "0F 0E 0D 0C 0B 0A";

    private static byte[] Hex(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    /// <summary>One pair of earbuds nearby: what its advert says and what it answers.</summary>
    private sealed class Nearby
    {
        private readonly Dictionary<string, string> _answers;
        private readonly FakeJieliCharacteristic _notify;

        public Nearby(LowEnergyAdvert advert, Guid service, Guid write, Guid notify, Dictionary<string, string> answers)
        {
            Advert = advert;
            _answers = answers.ToDictionary(p => p.Key.Replace(" ", ""), p => p.Value);
            _notify = new FakeJieliCharacteristic(notify, canWrite: false, canNotify: true);
            var writer = new FakeJieliCharacteristic(write, canWrite: true, canNotify: false)
            {
                OnWrite = frame =>
                {
                    var asked = Convert.ToHexString(frame);
                    Written.Add(asked);
                    foreach (var answer in OnWrite?.Invoke(asked) ?? (_answers.TryGetValue(asked, out var known) ? known : "").Split('|', StringSplitOptions.RemoveEmptyEntries))
                    {
                        _notify.Notify(Hex(answer));
                    }

                    return true;
                },
            };
            Gatt = new FakeJieliGatt(new FakeJieliService(service, writer, _notify));
        }

        public LowEnergyAdvert Advert { get; }

        public IGattClient Gatt { get; }

        public List<string> Written { get; } = [];

        public Func<string, string[]?>? OnWrite { get; set; }

        public int Connections { get; set; }

        public int Open { get; set; }

        public void Answer(string question, string answer) => _answers[question.Replace(" ", "")] = answer;

        public void Emit(string frame) => _notify.Notify(Hex(frame));
    }

    private sealed class Room(ulong? address, params Nearby[] nearby) : IDeviceTransports
    {
        public int Listened { get; private set; }

        public IGattClient? Gatt { get; init; }

        public ulong? Address => address;

        public Task<IRfcommChannel?> OpenRfcommAsync(Guid serviceUuid, CancellationToken cancellationToken = default) => Task.FromResult<IRfcommChannel?>(null);

        public Task<IReadOnlyList<LowEnergyAdvert>> ListenAsync(TimeSpan duration, Func<LowEnergyAdvert, bool> enough, CancellationToken cancellationToken = default)
        {
            Listened++;
            return Task.FromResult<IReadOnlyList<LowEnergyAdvert>>(nearby.Select(n => n.Advert).ToList());
        }

        public Task<ILowEnergyLink?> ConnectAsync(LowEnergyAdvert advert, CancellationToken cancellationToken = default)
        {
            var found = nearby.Single(n => n.Advert == advert);
            found.Connections++;
            found.Open++;
            return Task.FromResult<ILowEnergyLink?>(new Link(found));
        }

        private sealed class Link(Nearby owner) : ILowEnergyLink
        {
            public Task<IReadOnlyList<IGattService>> GetServicesAsync(Guid serviceUuid, CancellationToken cancellationToken = default) => owner.Gatt.GetServicesAsync(serviceUuid, cancellationToken);

            public ValueTask DisposeAsync()
            {
                owner.Open--;
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed record Opened(IReadOnlyList<IFeature> Features, FakeTimeProvider Time)
    {
        public IBatteryFeature Battery => Assert.Single(Features.OfType<IBatteryFeature>());

        public INoiseControlFeature Noise => Assert.Single(Features.OfType<INoiseControlFeature>());

        public (int?, int?, int?) Percents => (Percent(BatteryComponent.Left), Percent(BatteryComponent.Right), Percent(BatteryComponent.Case));

        public int? Percent(BatteryComponent part) => Battery.Current.Get(part)?.Percent;
    }

    private static async Task<Opened> OpenAsync(string entry, string name, IDeviceTransports transports)
    {
        var catalog = DeviceCatalog.FromDirectory(ShippedDevices.Path).Entries.Single(e => e.Id == entry);
        var driver = BuiltInDrivers.Create().Single(d => d.Id == catalog.Driver);
        var time = new FakeTimeProvider();
        return new Opened(await DriveAsync(driver.OpenAsync(new DriverContext(new DeviceSignals(name), catalog, transports, time)), time), time);
    }

    private static async Task<T> DriveAsync<T>(Task<T> task, FakeTimeProvider time)
    {
        for (var i = 0; i < 400 && !task.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(1);
        }

        return await task;
    }

    // ---- JBL ----

    private static readonly Guid JblService = Guid.Parse("65786365-6c70-6f69-6e74-2e636f6d0000");
    private static readonly Guid JblNotify = Guid.Parse("65786365-6c70-6f69-6e74-2e636f6d0001");
    private static readonly Guid JblWrite = Guid.Parse("65786365-6c70-6f69-6e74-2e636f6d0002");

    private static LowEnergyAdvert JblAdvert(string name, int signal = -50, ulong address = 0x4A0000000001) => new(address, true, name, new HashSet<Guid>(), new Dictionary<ushort, byte[]>(), signal);

    /// <summary>jbl-control's recording of the status answer: name, product, colour, a level, the earbuds' address and more.</summary>
    private static string Status(string name, string address) =>
        "AA 12 25 " + Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes(name.PadRight(16, '\0'))[..16]) + " 21 00 64 00 " + address + " 02 07 00 64 00 00 00 00 00 00 00";

    private static Nearby Jbl(string name, string address, Dictionary<string, string> answers, int signal = -50, ulong at = 0x4A0000000001) =>
        new(JblAdvert(name, signal, at), JblService, JblWrite, JblNotify, new(answers) { ["AA 11 00"] = Status(name, address) });

    // Wave Buds 2 (jbl-control): 100 % on both sides, no case (FF), noise cancelling off.
    private static Dictionary<string, string> WaveBuds2 => new()
    {
        ["AA 06 05 00 01 00 1A 00 1B"] = "AA 06 0B 00 02 00 1A 02 00 64 00 1B 02 00 64",
        ["AA 06 03 00 01 00 1C"] = "AA 06 06 00 02 00 1C 02 00 FF",
        ["AA 91 01 11"] = "AA 91 07 12 01 00 02 01 03 00",
    };

    [Fact]
    public async Task WaveBuds2_AreFoundNearby_AndRead()
    {
        var buds = Jbl("JBL Wave Buds 2", MineInAFrame, WaveBuds2);
        var opened = await OpenAsync("jbl.wave-buds-2", "JBL Wave Buds 2", new Room(Mine, buds));

        Assert.Equal((100, 100, null), opened.Percents);
        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);
        Assert.Equal((CapabilityAccess.ReadWrite, Verification.Unverified), (opened.Noise.Access, opened.Noise.Verification));
        Assert.Equal(1, buds.Open);

        await ((IAsyncDisposable)opened.Battery).DisposeAsync();
        Assert.Equal(0, buds.Open);
    }

    [Theory]

    // jbl-control's recorded commands.
    [InlineData(NoiseMode.Off, "AA910710010002000300", "AA 91 07 12 01 00 02 00 03 00")]
    [InlineData(NoiseMode.NoiseCancelling, "AA910710010102000300", "AA 91 07 12 01 01 02 00 03 00")]
    public async Task WaveBuds2_ChangeTheirMode_AndAreReadBack(NoiseMode mode, string sent, string after)
    {
        var buds = Jbl("JBL Wave Buds 2", MineInAFrame, WaveBuds2);
        var opened = await OpenAsync("jbl.wave-buds-2", "JBL Wave Buds 2", new Room(Mine, buds));
        buds.OnWrite = asked =>
        {
            if (asked == sent)
            {
                buds.Answer("AA 91 01 11", after);
                return [];
            }

            return null;
        };
        var before = buds.Written.Count;

        var result = await DriveAsync(opened.Noise.SetModeAsync(mode), opened.Time);

        Assert.Equal(CommandResult.Confirmed, result);
        Assert.Equal(mode, opened.Noise.Current.Mode);
        Assert.Equal([sent, "AA910111"], buds.Written.Skip(before));
    }

    [Fact]
    public async Task TuneBeam2_ReadsWhatItsEarbudsSent()
    {
        // jbl-on-mac, TuneBeam2Tests: 80 and 75 %, the case full.
        var opened = await OpenAsync("jbl.tune-beam-2", "JBL Tune Beam 2", new Room(Mine, Jbl("JBL Tune Beam 2-LE", MineInAFrame, new()
        {
            ["AA 06 05 00 01 00 1A 00 1B"] = "AA 06 0B 00 02 00 1A 02 00 50 00 1B 02 00 4B",
            ["AA 06 03 00 01 00 1C"] = "AA 06 06 00 02 00 1C 02 00 64",
        })));

        Assert.Equal((80, 75, 100), opened.Percents);
        Assert.Empty(opened.Features.OfType<INoiseControlFeature>());
    }

    [Theory]
    [InlineData("jbl.tune-230nc-tws", "JBL TUNE230NC TWS", "AA 25 0D 01 00 00 3C 32 00 02 5B 0F 0A 0F 54 00", 60, 50, 2)]
    [InlineData("jbl.tune-buds", "JBL TUNE BUDS", "AA 25 0D 01 FF 00 FF 50 00 46 FF FF 27 10 86 01", null, 80, 70)]
    public async Task OlderTuneModels_ReadWhatTheirEarbudsSent(string entry, string name, string answer, int? left, int? right, int? box)
    {
        // jbl-on-mac's recordings.
        var opened = await OpenAsync(entry, name, new Room(Mine, Jbl(name, MineInAFrame, new() { ["AA 25 01 00"] = answer })));

        Assert.Equal((left, right), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right)));
        Assert.Equal(box, opened.Percent(BatteryComponent.Case));
    }

    // Tune 780NC (JBLProtocol4): 48 %, its own address in tag 0A, noise cancelling off.
    private static Nearby Tune780(string address) => new(JblAdvert("JBL Tune 780NC-LE"), JblService, JblWrite, JblNotify, new()
    {
        ["00 DD 01 00 01 00 02 00 0A 00"] = "00 DD 01 00 01 00 0C 00 00 00 0A 00 06 00 " + address,
        ["00 DD 01 00 01 00 02 00 0D 00"] = "00 DD 01 00 01 00 07 00 00 00 0D 00 01 00 30",
        ["00 DD 01 00 01 00 06 00 18 00 19 00 1A 00"] = "00 DD 01 00 01 00 11 00 00 00 18 00 01 00 7F 19 00 01 00 7F 1A 00 01 00 7F",
    });

    [Theory]

    // The recorded commands, and the news with which the headphones answered the first.
    [InlineData(NoiseMode.NoiseCancelling, "00DD02000100050018000100FF", "FF", "7F")]
    [InlineData(NoiseMode.Transparency, "00DD02000100050019000100FF", "7F", "FF")]
    public async Task Tune780Nc_IsRead_AndChangesItsMode(NoiseMode mode, string sent, string cancelling, string ambient)
    {
        var headphones = Tune780(MineInAFrame);
        var opened = await OpenAsync("jbl.tune-780nc", "JBL Tune 780NC", new Room(Mine, headphones));
        Assert.Equal(48, opened.Percent(BatteryComponent.Combined));
        Assert.Equal(NoiseMode.Off, opened.Noise.Current.Mode);
        headphones.OnWrite = asked =>
        {
            if (asked != sent)
            {
                return null;
            }

            headphones.Answer("00 DD 01 00 01 00 06 00 18 00 19 00 1A 00", $"00 DD 01 00 01 00 11 00 00 00 18 00 01 00 {cancelling} 19 00 01 00 {ambient} 1A 00 01 00 7F");
            return [$"00 DD 03 00 01 00 11 00 00 00 18 00 01 00 {cancelling} 19 00 01 00 {ambient} 1A 00 01 00 7F", "00 DD 02 00 01 00 02 00 00 00"];
        };

        Assert.Equal(CommandResult.Confirmed, await DriveAsync(opened.Noise.SetModeAsync(mode), opened.Time));
        Assert.Equal(mode, opened.Noise.Current.Mode);
        Assert.Contains(sent, headphones.Written);
    }

    // ---- whose earbuds ----

    [Fact]
    public async Task ANeighboursPair_IsAskedWhoItIs_AndLeftAlone()
    {
        var theirs = Jbl("JBL Wave Buds 2", TheirsInAFrame, WaveBuds2);

        var opened = await OpenAsync("jbl.wave-buds-2", "JBL Wave Buds 2", new Room(Mine, theirs));

        Assert.Empty(opened.Features);
        Assert.Equal(["AA1100"], theirs.Written);
        Assert.Equal(0, theirs.Open);
    }

    [Fact]
    public async Task OfTwoPairs_TheOneWithThePairedAddressIsTaken_EvenWhenItIsFurtherAway()
    {
        var theirs = Jbl("JBL Wave Buds 2", TheirsInAFrame, WaveBuds2, signal: -40, at: 1);
        var mine = Jbl("JBL Wave Buds 2", MineInAFrame, WaveBuds2, signal: -85, at: 2);

        var opened = await OpenAsync("jbl.wave-buds-2", "JBL Wave Buds 2", new Room(Mine, theirs, mine));

        Assert.Equal((100, 100, null), opened.Percents);
        Assert.Equal(["AA1100"], theirs.Written);
        Assert.Equal((0, 1), (theirs.Open, mine.Open));
    }

    [Theory]
    [InlineData(-60, true)]
    [InlineData(-85, false)]
    public async Task EarbudsThatWontSayWhoTheyAre_AreTakenOnlyWhenAloneAndCloseBy(int signal, bool taken)
    {
        // SYNTHETIC: they answer everything but the question who they are.
        var silent = new Nearby(JblAdvert("JBL Wave Buds 2", signal), JblService, JblWrite, JblNotify, WaveBuds2);

        var opened = await OpenAsync("jbl.wave-buds-2", "JBL Wave Buds 2", new Room(Mine, silent));

        Assert.Equal(taken, opened.Features.Count > 0);
        Assert.Equal(taken ? 1 : 0, silent.Open);
    }

    [Fact]
    public async Task OtherModelsAndOtherNamesNearby_AreNeverConnectedTo()
    {
        var other = Jbl("JBL Tune Beam 2", TheirsInAFrame, WaveBuds2, at: 1);
        var similar = Jbl("JBL Wave Buds 2 of Sam", TheirsInAFrame, WaveBuds2, at: 2);

        var opened = await OpenAsync("jbl.wave-buds-2", "JBL Wave Buds 2", new Room(Mine, other, similar));

        Assert.Empty(opened.Features);
        Assert.Equal((0, 0), (other.Connections, similar.Connections));
    }

    [Fact]
    public async Task WithoutThePairedAddress_NothingIsSearchedFor()
    {
        var room = new Room(null, Jbl("JBL Wave Buds 2", MineInAFrame, WaveBuds2));

        Assert.Empty((await OpenAsync("jbl.wave-buds-2", "JBL Wave Buds 2", room)).Features);
        Assert.Equal(0, room.Listened);
    }

    [Fact]
    public async Task EarbudsThatAnswerAtThePairedAddress_AreNotSearchedFor()
    {
        var buds = Jbl("JBL Wave Buds 2", MineInAFrame, WaveBuds2);
        var room = new Room(Mine) { Gatt = buds.Gatt };

        Assert.Equal((100, 100, null), (await OpenAsync("jbl.wave-buds-2", "JBL Wave Buds 2", room)).Percents);
        Assert.Equal(0, room.Listened);
    }

    [Fact]
    public void AnAdvertIsPutTogetherFromItsPackets()
    {
        var service = Guid.NewGuid();
        var first = new LowEnergyAdvert(1, true, null, new HashSet<Guid> { service }, new Dictionary<ushort, byte[]> { [1] = [1] }, -80);
        var second = new LowEnergyAdvert(1, true, "Name", new HashSet<Guid>(), new Dictionary<ushort, byte[]> { [2] = [2] }, -60);

        var both = first.With(second);

        Assert.Equal(("Name", -60, 2), (both.Name, both.SignalStrength, both.Manufacturer.Count));
        Assert.Contains(service, both.Services);
        Assert.Equal("Name", second.With(first).Name);
    }

    // ---- QCY ----

    private static Guid Short(ushort number) => BluetoothUuid.FromShort(number);

    /// <summary>OpenQCY's advert layout: the product first, and the control address, with its bytes shuffled, at 11.</summary>
    private static LowEnergyAdvert QcyAdvert(ushort product, string? address, int signal = -50, ulong at = 9)
    {
        var data = new byte[24];
        (data[0], data[1]) = ((byte)(product >> 8), (byte)product);
        Hex(address ?? "00 00 00 00 00 00").CopyTo(data, 11);
        return new LowEnergyAdvert(at, true, "QCY-APP", new HashSet<Guid>(), new Dictionary<ushort, byte[]> { [0x521C] = data }, signal);
    }

    private static Nearby Qcy(LowEnergyAdvert advert, Dictionary<string, string> answers) => new(advert, Short(0xA001), Short(0x1001), Short(0x1002), answers);

    [Fact]
    public async Task Qcy_TheAdvertNamesThePairedAddress_InOpenQcysOrder()
    {
        // OpenQCY's own test: 33 44 55 88 77 66 is 44:33:55:66:77:88. A second pair of the same model is left alone.
        var mine = Qcy(QcyAdvert(0x5D40, "33 44 55 88 77 66", -80, at: 1), new() { ["FF 03 FE 01 2F"] = "FF 05 2F 03 64 5A 32", ["FF 03 FE 01 17"] = "FF 05 17 03 01 05 00" });
        var theirs = Qcy(QcyAdvert(0x5D40, "33 44 55 88 77 67", -40, at: 2), []);

        var opened = await OpenAsync("qcy.melobuds-n70", "QCY MeloBuds N70", new Room(0x443355667788, theirs, mine));

        Assert.Equal((100, 90, 50), opened.Percents);
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
        Assert.Equal((0, 0), (theirs.Connections, theirs.Written.Count));
    }

    [Fact]
    public async Task Qcy_TwoPairsThatDontSayWhoseTheyAre_AreBothLeftAlone()
    {
        var one = Qcy(QcyAdvert(0x807B, null, at: 1), []);
        var other = Qcy(QcyAdvert(0x807B, null, at: 2), []);

        Assert.Empty((await OpenAsync("qcy.melobuds-n65", "QCY MeloBuds N65", new Room(Mine, one, other))).Features);
        Assert.Equal((0, 0), (one.Connections, other.Connections));
    }

    [Theory]

    // Levels and modes their owners' earbuds gave (PairFree's reports).
    [InlineData("qcy.melobuds-n30", 0x8071, "5A 64 00", "01 05 00", 90, 100, null, NoiseMode.NoiseCancelling, false)]
    [InlineData("qcy.melobuds-n65", 0x807B, "64 64 19", "01 03 01", 100, 100, 25, NoiseMode.NoiseCancelling, false)]
    [InlineData("qcy.melobuds-pro", 0x4D4A, "5F 5F 00", "03 03 02", 95, 95, null, NoiseMode.Transparency, true)]
    [InlineData("qcy.ailybuds-pro", 0x4D48, "64 64 32", "02 00 00", 100, 100, 50, NoiseMode.Off, true)]
    [InlineData("qcy.t13-anc-2", 0x4776, "64 64 00", null, 100, 100, null, null, false)]
    [InlineData("qcy.t18", 0x4A11, "32 64 FF", null, 50, 100, null, null, false)]
    public async Task Qcy_ReadsWhatOwnersEarbudsAnswered(string entry, int product, string levels, string? mode, int left, int right, int? box, NoiseMode? expected, bool switches)
    {
        var answers = new Dictionary<string, string> { ["FF 03 FE 01 2F"] = "FF 05 2F 03 " + levels };
        if (mode is not null)
        {
            answers["FF 03 FE 01 17"] = "FF 05 17 03 " + mode;
        }

        var opened = await OpenAsync(entry, "QCY", new Room(Mine, Qcy(QcyAdvert((ushort)product, null), answers)));

        Assert.Equal((left, right, box), opened.Percents);
        var noise = opened.Features.OfType<INoiseControlFeature>().SingleOrDefault();
        Assert.Equal(expected, noise?.Current.Mode);
        Assert.Equal(noise is null ? null : switches ? CapabilityAccess.ReadWrite : CapabilityAccess.ReadOnly, noise?.Access);
    }

    [Fact]
    public async Task Qcy_ReadsTheAnswerWithEverythingInIt()
    {
        // qcyx's recording of a MeloBuds Pro.
        var opened = await OpenAsync("qcy.melobuds-pro", "QCY MeloBuds Pro", new Room(Mine, Qcy(QcyAdvert(0x4D4A, null), new()
        {
            ["FF 03 FE 01 2F"] = "FF 05 2F 03 5F 5F 00",
            ["FF 03 FE 01 17"] = "FF 30 2C 04 00 01 01 01 08 03 24 24 0F 09 01 02 17 03 03 02 00 10 01 00 16 01 32 04 01 02 23 01 00 24 01 00 1F 02 05 00 1D 02 08 0F 19 04 57 51 30 30",
        })));

        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);
    }

    [Theory]

    // OpenQCY's N70 commands and qcyx's MeloBuds Pro ones. Turning noise cancelling on picks "adaptive" the first time.
    [InlineData("qcy.melobuds-n70", 0x5D45, "02 00 00", NoiseMode.NoiseCancelling, "FF 05 17 03 01 05 00")]
    [InlineData("qcy.melobuds-n70", 0x5D45, "02 00 00", NoiseMode.Transparency, "FF 05 17 03 03 01 04")]
    [InlineData("qcy.melobuds-pro", 0x4D4A, "03 03 02", NoiseMode.Off, "FF 05 17 03 02 00 00")]
    [InlineData("qcy.melobuds-pro", 0x4D4A, "02 00 00", NoiseMode.Transparency, "FF 05 17 03 03 02 00")]
    public async Task Qcy_ChangesItsMode_AndWaitsForTheSlowSwitch(string entry, int product, string before, NoiseMode mode, string sent)
    {
        var buds = Qcy(QcyAdvert((ushort)product, null), new() { ["FF 03 FE 01 2F"] = "FF 05 2F 03 64 64 00", ["FF 03 FE 01 17"] = "FF 05 17 03 " + before });
        var opened = await OpenAsync(entry, "QCY", new Room(Mine, buds));
        var asked = 0;
        buds.OnWrite = frame =>
        {
            if (frame == sent.Replace(" ", ""))
            {
                return ["FF 03 28 01 00"];
            }

            // The earbuds tell the old mode once more before they switch.
            if (frame == "FF03FE0117" && ++asked == 2)
            {
                buds.Answer("FF 03 FE 01 17", sent);
            }

            return null;
        };

        Assert.Equal(CommandResult.Confirmed, await DriveAsync(opened.Noise.SetModeAsync(mode), opened.Time));
        Assert.Equal(mode, opened.Noise.Current.Mode);
        Assert.Single(buds.Written, sent.Replace(" ", ""));
    }

    [Fact]
    public async Task AilyBudsPro_AreNeverToldToGoToTransparency()
    {
        // qcyx: they have none, and drop the link or turn off when told to.
        var buds = Qcy(QcyAdvert(0x4D48, null), new() { ["FF 03 FE 01 2F"] = "FF 05 2F 03 64 64 00", ["FF 03 FE 01 17"] = "FF 05 17 03 02 00 00" });
        var opened = await OpenAsync("qcy.ailybuds-pro", "QCY AilyBuds Pro", new Room(Mine, buds));
        var before = buds.Written.Count;

        Assert.Equal([NoiseMode.Off, NoiseMode.NoiseCancelling], opened.Noise.Options.Modes);
        Assert.Equal(CommandStatus.Unsupported, (await opened.Noise.SetModeAsync(NoiseMode.Transparency)).Status);
        Assert.Equal(before, buds.Written.Count);
    }

    // ---- every model ----

    public static TheoryData<string> EntryIds => [.. JblDriver.EntryIds, .. JblProtocol4Driver.EntryIds, .. QcyDriver.EntryIds];

    [Fact]
    public void ModelTables_MatchTheShippedCatalog()
    {
        string[] drivers = [JblDriver.DriverId, JblProtocol4Driver.DriverId, QcyDriver.DriverId];
        var shipped = DeviceCatalog.FromDirectory(ShippedDevices.Path).Entries.Where(e => drivers.Contains(e.Driver)).ToList();

        Assert.Equal(shipped.Select(e => e.Id).Order(), EntryIds.Cast<object[]>().Select(row => (string)row[0]).Order());
        Assert.All(shipped, e => Assert.False(e.Verified));
    }

    [Theory]
    [MemberData(nameof(EntryIds))]
    public async Task NobodyNearby_GetsNothing_InsideTheTimeTheDriverAsksFor(string entry)
    {
        var opened = await OpenAsync(entry, "x", new Room(Mine));

        Assert.Empty(opened.Features);
        Assert.True(opened.Time.GetUtcNow() - new FakeTimeProvider().GetUtcNow() < TimeSpan.FromSeconds(14));
    }

    [Theory]
    [InlineData("JBL Wave Buds 2", "jbl.wave-buds-2")]
    [InlineData("JBL TUNE230NC TWS", "jbl.tune-230nc-tws")]
    [InlineData("JBL TUNE BUDS", "jbl.tune-buds")]
    [InlineData("JBL Tune 780NC", "jbl.tune-780nc")]
    [InlineData("QCY MeloBuds Pro", "qcy.melobuds-pro")]
    [InlineData("QCY MeloBuds N70", "qcy.melobuds-n70")]
    [InlineData("QCY AilyBuds Pro", "qcy.ailybuds-pro")]
    [InlineData("QCY HT10ANC APP", "qcy.ailybuds-pro")]
    [InlineData("QCY AilyBuds Pro+", null)]
    [InlineData("QCY-T18", "qcy.t18")]
    [InlineData("Baseus Bowie MC1", "baseus.bowie-mc1")]
    [InlineData("Baseus Bass BC1", "baseus.bass-bc1")]
    [InlineData("Baseus Bass BC1 Lite", null)]
    [InlineData("Baseus Bass BP1 Pro ANC", "baseus.bass-bp1-pro")]
    [InlineData("Bass BP1 Ultra", "baseus.bass-bp1-ultra")]
    public void Names_ResolveToTheirModel(string name, string? entry) =>
        Assert.Equal(entry, BuiltInDrivers.CreateRegistry(ShippedDevices.Path).Resolve(new DeviceSignals(name)).Entry?.Id);
}
