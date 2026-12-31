using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Protocols.Bose;
using Samaat.Transport;

namespace Samaat.Protocols.Tests;

/// <summary>Frames recorded from the Bose QC Headphones (docs/hardware-tests/2026-11-05-bose-qc-headphones.md), plus labelled synthetic ones.</summary>
internal static class BoseFrames
{
    public static readonly byte[] GetMode = Convert.FromHexString("1F030100");

    public static readonly byte[] ModeQuiet = Convert.FromHexString("1F03030100");

    public static readonly byte[] Firmware = Convert.FromHexString("00050310312E302E362D38302B66356632313962");

    public static readonly byte[] Battery = Convert.FromHexString("0202030414FFFF00");

    // SYNTHETIC: same observed format, index 1 (Aware).
    public static readonly byte[] ModeAware = Convert.FromHexString("1F03030101");

    // SYNTHETIC: same observed format, index 2 (a user-configured mode).
    public static readonly byte[] ModeCustom = Convert.FromHexString("1F03030102");

    // SYNTHETIC: error operator for the audio-mode function.
    public static readonly byte[] ModeError = Convert.FromHexString("1F03040104");
}

internal sealed class FakeBoseTransports(Func<byte, FakeRfcommChannel?> open) : IDeviceTransports
{
    public List<byte> Opened { get; } = [];

    public IGattClient? Gatt => null;

    public List<Guid> Services { get; } = [];

    public FakeRfcommChannel? SerialPort { get; init; }

    public Task<IRfcommChannel?> OpenRfcommAsync(Guid serviceUuid, CancellationToken cancellationToken = default)
    {
        Services.Add(serviceUuid);
        return Task.FromResult<IRfcommChannel?>(SerialPort);
    }

    public Task<IRfcommChannel?> OpenRfcommChannelAsync(byte channel, CancellationToken cancellationToken = default)
    {
        Opened.Add(channel);
        return Task.FromResult<IRfcommChannel?>(open(channel));
    }
}

public sealed class BoseBmapTests
{
    // Every channel any test opens, so the allowlist can be checked over all of them.
    private static readonly List<FakeRfcommChannel> AllChannels = [];

    /// <summary>A headset that answers each question whose block and function one of the replies carries, and says nothing to the others.</summary>
    private static FakeRfcommChannel Answering(params byte[][] replies)
    {
        var channel = new FakeRfcommChannel { Respond = asked => replies.Where(r => r[0] == asked[0] && r[1] == asked[1]).ToArray() };
        AllChannels.Add(channel);
        return channel;
    }

    private static FakeRfcommChannel Silent()
    {
        var channel = new FakeRfcommChannel();
        AllChannels.Add(channel);
        return channel;
    }

    private static DriverContext Context(IDeviceTransports transports, TimeProvider time, string model = "bose.qc-headphones") =>
        new(new DeviceSignals("Bose QC Headphones"), new CatalogEntry(model, "Bose QC Headphones", "Bose", "bose-bmap", new DeviceMatch(), false, [], new HashSet<FeatureId>()), transports, time);

    private static async Task<(IReadOnlyList<IFeature> Features, FakeBoseTransports Transports)> OpenAsync(Func<byte, FakeRfcommChannel?> open, string model = "bose.qc-headphones")
    {
        var transports = new FakeBoseTransports(open);
        var time = new FakeTimeProvider();
        var opening = new BoseBmapDriver(TimeSpan.FromSeconds(1)).OpenAsync(Context(transports, time, model));
        for (var i = 0; i < 300 && !opening.IsCompleted; i++)
        {
            await Task.Delay(1);
            time.Advance(TimeSpan.FromMilliseconds(100));
        }

        return (await opening, transports);
    }

    [Fact]
    public void Reader_ParsesTheRecordedReplies()
    {
        var reader = new BmapReader();

        var mode = Assert.Single(reader.Feed(BoseFrames.ModeQuiet));
        var firmware = Assert.Single(reader.Feed(BoseFrames.Firmware));
        var battery = Assert.Single(reader.Feed(BoseFrames.Battery));

        Assert.Equal((byte)0x1F, mode.Block);
        Assert.Equal((byte)0x03, mode.Function);
        Assert.Equal(BmapFrame.OperatorStatus, mode.Operator);
        Assert.Equal(new byte[] { 0x00 }, mode.Payload);
        Assert.Equal("1.0.6-80+f5f219b", System.Text.Encoding.ASCII.GetString(firmware.Payload));
        Assert.Equal(new byte[] { 0x14, 0xFF, 0xFF, 0x00 }, battery.Payload);
    }

    [Fact]
    public void Reader_JoinsAReplySplitAcrossChunks()
    {
        var reader = new BmapReader();

        Assert.Empty(reader.Feed(BoseFrames.Firmware.AsSpan(0, 6)));
        var packet = Assert.Single(reader.Feed(BoseFrames.Firmware.AsSpan(6)));

        Assert.Equal(16, packet.Payload.Length);
    }

    [Fact]
    public void Reader_SplitsTwoRepliesInOneChunk()
    {
        var packets = new BmapReader().Feed([.. BoseFrames.ModeQuiet, .. BoseFrames.Battery]);

        Assert.Equal([(byte)0x1F, (byte)0x02], packets.Select(p => p.Block));
    }

    [Fact]
    public async Task Driver_ReadsTheRecordedBatteryAndModeFromChannel8()
    {
        var channel8 = Answering(BoseFrames.Battery, BoseFrames.ModeQuiet);

        var (features, transports) = await OpenAsync(c => c == 8 ? channel8 : null);

        var battery = Assert.Single(features.OfType<IBatteryFeature>());
        Assert.Equal([BatteryComponent.Combined], battery.Components);
        Assert.Equal(20, battery.Current.Get(BatteryComponent.Combined)!.Percent);
        var noise = Assert.Single(features.OfType<INoiseControlFeature>());
        Assert.Equal([(byte)8], transports.Opened);
        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);
        Assert.Equal([NoiseMode.NoiseCancelling, NoiseMode.Transparency], noise.Options.Modes);
        Assert.False(noise.OptionsAreExhaustive);
        Assert.Equal(CapabilityAccess.ReadWrite, noise.Access);
        Assert.False(channel8.Disposed);
    }

    [Fact]
    public async Task Driver_FallsBackToChannel9WhenChannel8WontOpen()
    {
        var channel9 = Answering(BoseFrames.Battery, BoseFrames.ModeQuiet);

        var (features, transports) = await OpenAsync(c => c == 9 ? channel9 : null);

        Assert.Equal(2, features.Count);
        Assert.Equal([(byte)8, (byte)9], transports.Opened);
    }

    [Fact]
    public async Task Driver_GivesUpOnSilence_AndDisposesTheChannels()
    {
        var channels = new[] { Silent(), Silent() };

        var (features, transports) = await OpenAsync(c => channels[c - 8]);

        Assert.Empty(features);
        Assert.All(channels, c => Assert.True(c.Disposed));
        Assert.Empty(transports.Services);
    }

    [Fact]
    public async Task WhereNoChannelOpensByNumber_TheSerialPortIsTried()
    {
        // bosectl's reports on a QC45 and an NC 700 say their serial port record leads to BMAP.
        var serial = Answering(BoseFrames.Battery, BoseFrames.ModeQuiet);
        var transports = new FakeBoseTransports(_ => null) { SerialPort = serial };

        var features = await new BoseBmapDriver().OpenAsync(Context(transports, new FakeTimeProvider(), "bose.qc45"));

        Assert.Equal(2, features.Count);
    }

    [Fact]
    public async Task Driver_TreatsABatteryErrorAsNoUse_ThenTriesChannel9()
    {
        // The error packet is bosectl's conformance case (4 = not supported).
        var channel8 = Answering(Convert.FromHexString("0202040104"));
        var channel9 = Answering(BoseFrames.Battery, BoseFrames.ModeQuiet);

        var (features, transports) = await OpenAsync(c => c == 8 ? channel8 : channel9);

        Assert.True(channel8.Disposed);
        Assert.Equal([(byte)8, (byte)9], transports.Opened);
        Assert.Equal(2, features.Count);
    }

    [Fact]
    public async Task ARefusedMode_LeavesTheBatteryAlone()
    {
        var channel = Answering(BoseFrames.Battery, BoseFrames.ModeError);

        var (features, _) = await OpenAsync(_ => channel);

        Assert.IsAssignableFrom<IBatteryFeature>(Assert.Single(features));
        Assert.False(channel.Disposed);
    }

    [Theory]
    [InlineData("01050303 0B0A03", NoiseMode.Transparency)]
    [InlineData("01050303 0B0003", NoiseMode.NoiseCancelling)]
    public async Task AModeTheUserMade_IsNamedByItsLevel(string level, NoiseMode expected)
    {
        // The two level answers are a real QC Headphones' (PairFree's report on issue 106), in its modes 3 and 0.
        var channel = Answering(BoseFrames.Battery, BoseFrames.ModeCustom, Convert.FromHexString(level.Replace(" ", "")));

        var (features, _) = await OpenAsync(_ => channel);

        Assert.Equal(expected, Assert.Single(features.OfType<INoiseControlFeature>()).Current.Mode);
    }

    [Fact]
    public async Task LaterStatus_UpdatesTheMode_AndAsksForTheLevelOfAnUnknownOne()
    {
        var channel = Answering(BoseFrames.Battery, BoseFrames.ModeQuiet, Convert.FromHexString("010503030B0003"));
        var (features, _) = await OpenAsync(c => c == 8 ? channel : null);
        var feature = Assert.Single(features.OfType<INoiseControlFeature>());
        var changes = new List<NoiseControlState>();
        feature.Changed += (_, s) => changes.Add(s);

        channel.Emit(BoseFrames.ModeAware);
        channel.Emit(BoseFrames.ModeCustom);

        Assert.Equal([NoiseMode.Transparency, NoiseMode.NoiseCancelling], changes.Select(s => s.Mode));
    }

    /// <summary>Opens a model on headphones that follow <paramref name="exchange"/>, one step per write: the packet they expect and what they say to it. A question outside it gets the last answer to that question.</summary>
    private static async Task<(CommandResult Result, INoiseControlFeature Noise)> SwitchAsync(string model, NoiseMode mode, byte number, string question, string before, params (string Sent, string? Said, string Then)[] exchange)
    {
        var state = before;
        var steps = new Queue<(string Sent, string? Said, string Then)>(exchange);
        var channel = new FakeRfcommChannel();
        channel.Respond = packet =>
        {
            var hex = Convert.ToHexString(packet);
            if (hex == "02020100")
            {
                return [BoseFrames.Battery];
            }

            if (hex == question)
            {
                return [Convert.FromHexString(state)];
            }

            if (steps.TryPeek(out var step) && step.Sent == hex)
            {
                steps.Dequeue();
                state = step.Then;
                return step.Said is null ? [] : [Convert.FromHexString(step.Said)];
            }

            Assert.Equal("00010100", hex);
            return [];
        };
        var time = new FakeTimeProvider();
        async Task<T> Drive<T>(Task<T> task)
        {
            for (var i = 0; i < 300 && !task.IsCompleted; i++)
            {
                await Task.Delay(1);
                time.Advance(TimeSpan.FromMilliseconds(100));
            }

            return await task;
        }

        var features = await Drive(new BoseBmapDriver(TimeSpan.FromSeconds(1)).OpenAsync(Context(new FakeBoseTransports(c => c == number ? channel : null), time, model)));
        var noise = Assert.Single(features.OfType<INoiseControlFeature>());
        Assert.Equal(CapabilityAccess.ReadWrite, noise.Access);
        var result = await Drive(noise.SetModeAsync(mode));
        Assert.Empty(steps);
        return (result, noise);
    }

    [Fact]
    public async Task QcHeadphones_StartTheOtherAudioMode()
    {
        // bosectl: 1F 03 05 with the mode and no voice, answered with "processing" first.
        var (result, noise) = await SwitchAsync("bose.qc-headphones", NoiseMode.Transparency, 8, "1F030100", "1F03030100", ("1F0305020100", "1F030700", "1F03030101"));

        Assert.Equal(CommandResult.Confirmed, result);
        Assert.Equal(NoiseMode.Transparency, noise.Current.Mode);
    }

    [Fact]
    public async Task QcHeadphones_ARefusal_IsTold()
    {
        var (result, noise) = await SwitchAsync("bose.qc-headphones", NoiseMode.Transparency, 8, "1F030100", "1F03030100", ("1F0305020100", Convert.ToHexString(BoseFrames.ModeError), "1F03030100"));

        Assert.Equal(CommandResult.Rejected("The headphones refused the change."), result);
        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);
    }

    [Theory]
    [InlineData(NoiseMode.NoiseCancelling, "01060302000B", "0106020101", "01060302010B")]
    [InlineData(NoiseMode.Off, "01060302010B", "0106020100", "01060302000B")]

    // It was on "low" (3): off, and it stays the strength to go back to.
    [InlineData(NoiseMode.Off, "01060302030B", "0106020100", "01060302000B")]
    public async Task Qc35_SetsTheStrengthBoseConnectRecorded(NoiseMode mode, string before, string sent, string after)
    {
        var (result, noise) = await SwitchAsync("bose.qc35", mode, 8, "01060100", before, (sent, after, after));

        Assert.Equal(CommandResult.Confirmed, result);
        Assert.Equal(mode, noise.Current.Mode);
    }

    [Fact]
    public async Task Nc700_IsSwitchedOnFirst_AndThenToldTheStep()
    {
        // bosectl's recorded case: from off, the first packet only brings back a preset, so the same one goes twice. The
        // headphones say nothing to either.
        var (result, noise) = await SwitchAsync("bose.nc-700", NoiseMode.Transparency, 8, "01050100", "010503030B0400",
            ("010502020A01", null, "010503030B0301"), ("010502020A01", null, "010503030B0A01"));

        Assert.Equal(CommandResult.Confirmed, result);
        Assert.Equal(NoiseMode.Transparency, noise.Current.Mode);
    }

    [Fact]
    public async Task Nc700_TurnsOff_KeepingItsStep()
    {
        var (result, noise) = await SwitchAsync("bose.nc-700", NoiseMode.Off, 8, "01050100", "010503030B0301", ("010502020300", null, "010503030B0300"));

        Assert.Equal(CommandResult.Confirmed, result);
        Assert.Equal(NoiseMode.Off, noise.Current.Mode);
    }

    [Theory]
    [InlineData("bose.qc-ultra-headphones", 1)]
    [InlineData("bose.qc-earbuds-2", 1)]
    public async Task ModelsNobodyPublishedAChangeFor_AreReadOnly_AndNothingIsSent(string model, byte number)
    {
        var channel = Answering(Convert.FromHexString("020203045AFFFF00"), BoseFrames.ModeQuiet);
        var (features, _) = await OpenAsync(c => c == number ? channel : null, model);
        var feature = Assert.Single(features.OfType<INoiseControlFeature>());
        var writesBefore = channel.Writes;

        Assert.Equal(CapabilityAccess.ReadOnly, feature.Access);
        Assert.Equal(CommandStatus.Unsupported, (await feature.SetModeAsync(NoiseMode.Transparency)).Status);
        Assert.Equal(writesBefore, channel.Writes);
    }

    // ---- the other models: answers recorded by bosectl (MIT) and bose-rfcomm / bose-connect (MIT) on real ones ----

    [Fact]
    public async Task Qc35_IsGreetedFirst_AndReadsItsOneByteBattery()
    {
        var channel = Answering(Convert.FromHexString("0202030146"), Convert.FromHexString("01060302010B"));

        var (features, _) = await OpenAsync(c => c == 8 ? channel : null, "bose.qc35");

        Assert.Equal("00010100", Convert.ToHexString(channel.Written[0]));
        Assert.Equal(70, Assert.Single(features.OfType<IBatteryFeature>()).Current.Get(BatteryComponent.Combined)!.Percent);
        var noise = Assert.Single(features.OfType<INoiseControlFeature>());
        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);
        Assert.Equal([NoiseMode.Off, NoiseMode.NoiseCancelling], noise.Options.Modes);
    }

    [Theory]
    [InlineData("0B0001", NoiseMode.NoiseCancelling)]
    [InlineData("0B0500", NoiseMode.Off)]
    [InlineData("0B0A01", NoiseMode.Transparency)]
    public async Task Nc700_ReadsTheSwitchAndTheLevel(string level, NoiseMode expected)
    {
        // The first two are in bosectl's notes on a real one; the last is SYNTHETIC (its last step).
        var channel = Answering(BoseFrames.Battery, Convert.FromHexString("01050303" + level));

        var (features, _) = await OpenAsync(c => c == 8 ? channel : null, "bose.nc-700");

        Assert.Equal(expected, Assert.Single(features.OfType<INoiseControlFeature>()).Current.Mode);
    }

    [Theory]
    [InlineData("bose.sport-earbuds", 8, "64FFFF0164FFFF02", 100, 100, null)]
    [InlineData("bose.qc-earbuds-2", 1, "640000016400000264000004", 100, 100, null)]
    [InlineData("bose.qc-ultra-earbuds-2", 2, "3CFFFF0137FFFF0250FFFF0337FFFF04", 55, 60, 80)]
    public async Task Earbuds_ReadEachSide_FromTheChannelTheirModelUses(string model, byte number, string records, int left, int right, int? box)
    {
        var channel = Answering([0x02, 0x02, 0x03, (byte)(records.Length / 2), .. Convert.FromHexString(records)]);

        var (features, _) = await OpenAsync(c => c == number ? channel : null, model);

        var battery = Assert.Single(features.OfType<IBatteryFeature>()).Current;
        Assert.Equal((left, right, box), (battery.Get(BatteryComponent.Left)?.Percent, battery.Get(BatteryComponent.Right)?.Percent, battery.Get(BatteryComponent.Case)?.Percent));
    }

    [Fact]
    public async Task UltraHeadphones_AnswerOnChannel1()
    {
        var channel = Answering(Convert.FromHexString("020203045AFFFF00"), BoseFrames.ModeQuiet);

        var (features, _) = await OpenAsync(c => c == 1 ? channel : null, "bose.qc-ultra-headphones");

        Assert.Equal(2, features.Count);
        Assert.Equal(90, features.OfType<IBatteryFeature>().Single().Current.Get(BatteryComponent.Combined)!.Percent);
    }

    [Fact]
    public async Task OnlyQuestionsAreWritten_UntilAModeIsAskedFor()
    {
        await Driver_ReadsTheRecordedBatteryAndModeFromChannel8();
        await LaterStatus_UpdatesTheMode_AndAsksForTheLevelOfAnUnknownOne();
        await ModelsNobodyPublishedAChangeFor_AreReadOnly_AndNothingIsSent("bose.qc-ultra-headphones", 1);
        await Qc35_IsGreetedFirst_AndReadsItsOneByteBattery();
        await Nc700_ReadsTheSwitchAndTheLevel("0B0001", NoiseMode.NoiseCancelling);

        string[] allowed = ["00010100", "02020100", "1F030100", "01050100", "01060100"];
        Assert.Subset(allowed.ToHashSet(), AllChannels.SelectMany(c => c.Written).Select(Convert.ToHexString).ToHashSet());
    }

    [Fact]
    public void ModelTable_MatchesTheShippedCatalog()
    {
        var shipped = DeviceCatalog.FromDirectory(Path.Combine(RepoRoot(), "devices")).Entries.Where(e => e.Driver == BoseBmapDriver.DriverId).ToList();

        Assert.Equal(shipped.Select(e => e.Id).Order(), BoseBmapDriver.EntryIds.Order());
    }

    [Theory]
    [InlineData("Bose QC35 II", "bose.qc35-ii")]
    [InlineData("LE-Bose QC35 II", "bose.qc35-ii")]
    [InlineData("Bose QuietComfort 35", "bose.qc35")]
    [InlineData("Bose NC 700 Headphones", "bose.nc-700")]
    [InlineData("Bose QC45", "bose.qc45")]
    [InlineData("Bose QC Ultra Headphones", "bose.qc-ultra-headphones")]
    [InlineData("Bose QC Ultra 2 HP", "bose.qc-ultra-headphones-2")]
    [InlineData("Bose QC Earbuds", "bose.qc-earbuds")]
    [InlineData("Bose QC Earbuds II", "bose.qc-earbuds-2")]
    [InlineData("Bose QC Ultra 2 Earbuds", "bose.qc-ultra-earbuds-2")]
    [InlineData("Bose Sport Earbuds", "bose.sport-earbuds")]
    [InlineData("Bose Ultra Open Earbuds", "bose.ultra-open-earbuds")]
    [InlineData("Bose QC Ultra Earbuds", null)]
    [InlineData("Bose Flex SoundLink", null)]
    public void Names_ResolveToTheirModel(string name, string? id) =>
        Assert.Equal(id, DeviceCatalog.FromDirectory(Path.Combine(RepoRoot(), "devices")).Match(new DeviceSignals(name))?.Id);

    [Fact]
    public void ShippedCatalog_ResolvesTheQcHeadphonesToTheBmapDriver()
    {
        var registry = new DriverRegistry(DeviceCatalog.FromDirectory(Path.Combine(RepoRoot(), "devices")));
        registry.Register(new BoseBmapDriver());

        var resolution = registry.Resolve(new DeviceSignals("Bose QC Headphones", VendorId: 0x009E, ProductId: 0x4075));

        Assert.Equal(DriverResolutionKind.Driver, resolution.Kind);
        Assert.Equal("bose-bmap", resolution.Driver!.Id);
        Assert.Equal("bose.qc-headphones", resolution.Entry!.Id);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Samaat.slnx")))
        {
            dir = dir.Parent;
        }

        return dir!.FullName;
    }
}
