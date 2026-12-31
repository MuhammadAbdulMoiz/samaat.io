// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/melianmiko/OpenFreebuds @ d362277b14e5be3cebcf654e2d97cd1855717f55, openfreebuds/driver/huawei/test/test_battery.py, test_buds_se4.py, test_framing.py and test_spp_recv.py (the frames only), Copyright (c) melianmiko and contributors, GPL-3.0.
// Changes: the frames are replayed through Samaat's own driver.

using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Drivers;
using Samaat.Protocols.Huawei;
using Samaat.Transport;

namespace Samaat.Protocols.Tests;

/// <summary>Upstream's frames; the ones named Se4 were recorded from a FreeBuds SE 4 ANC. Not Samaat captures. Anything else is labelled SYNTHETIC.</summary>
internal static class HuaweiVectors
{
    public const string AskBattery = "5a0009000108010002000300fbb9";
    public const string AskNoise = "5a0007002b2a010002001d33";

    public const string Battery = "5a0014000108010140020310203003030001000402140a1461";
    public const string BatteryOneLevel = "5a0009000108010140030100ed2e";
    public const string Se4Battery = "5a001b000108010164020364645403030000000402140a0502000006010aa8e1";
    public const string Se4BatteryPush = "5a001b000127010162020362645403030000000402140a0502000006010ac257";

    public const string NoiseCancelling = "5a0007002b2a010203015043";
    public const string NoiseTransparency = "5a0007002b2a010202025311";

    // 7i: ack, event, new state, as recorded back to back.
    public const string NoiseAck = "5a0006002b040201003171";

    public static byte[] Hex(string hex) => Convert.FromHexString(hex);

    /// <summary>SYNTHETIC: a frame with a valid length and checksum.</summary>
    public static byte[] Frame(ushort command, params byte[] tlvs)
    {
        byte[] body = [0x5A, 0, (byte)(3 + tlvs.Length), 0, (byte)(command >> 8), (byte)command, .. tlvs];
        var crc = HuaweiFrame.Crc(body);
        return [.. body, (byte)(crc >> 8), (byte)crc];
    }
}

/// <summary>Transports with a serial port service and numbered channels.</summary>
internal sealed class FakeHuaweiTransports(Func<IRfcommChannel?> serialPort, Func<byte, IRfcommChannel?> numbered) : IDeviceTransports
{
    public List<string> Opened { get; } = [];

    public IGattClient? Gatt => null;

    public Task<IRfcommChannel?> OpenRfcommAsync(Guid serviceUuid, CancellationToken cancellationToken = default)
    {
        Opened.Add(serviceUuid == HuaweiDriver.SerialPort ? "serial port" : serviceUuid.ToString());
        return Task.FromResult(serialPort());
    }

    public Task<IRfcommChannel?> OpenRfcommChannelAsync(byte channel, CancellationToken cancellationToken = default)
    {
        Opened.Add($"channel {channel}");
        return Task.FromResult(numbered(channel));
    }
}

public sealed class HuaweiTests
{
    private static FakeRfcommChannel Earbuds(string battery, string? noise = null) => new()
    {
        Respond = frame => Convert.ToHexStringLower(frame) switch
        {
            HuaweiVectors.AskBattery => [HuaweiVectors.Hex(battery)],
            HuaweiVectors.AskNoise when noise is not null => [HuaweiVectors.Hex(noise)],
            _ => [],
        },
    };

    private static DriverContext Context(string entry, IDeviceTransports transports, TimeProvider? time = null) => new(
        new DeviceSignals("HUAWEI"),
        new CatalogEntry(entry, "HUAWEI", "HUAWEI", HuaweiDriver.DriverId, new DeviceMatch(), false, [], new HashSet<FeatureId>()),
        transports,
        time ?? new FakeTimeProvider());

    private static Task<IReadOnlyList<IFeature>> OpenAsync(string entry, FakeRfcommChannel channel)
    {
        var time = new FakeTimeProvider();
        return Drive(new HuaweiDriver().OpenAsync(Context(entry, new FakeHuaweiTransports(() => channel, _ => null), time)), time);
    }

    /// <summary>Advances the clock until the task is done, so timeouts pass without waiting for them.</summary>
    private static async Task<T> Drive<T>(Task<T> task, FakeTimeProvider time)
    {
        for (var i = 0; i < 200 && !task.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(1);
        }

        return await task;
    }

    [Fact]
    public void Questions_EncodeLikeUpstream()
    {
        Assert.Equal(HuaweiVectors.AskBattery, Convert.ToHexStringLower(HuaweiCommands.ReadBattery));
        Assert.Equal(HuaweiVectors.AskNoise, Convert.ToHexStringLower(HuaweiCommands.ReadNoiseMode));
    }

    [Fact]
    public void Reader_TakesSplitJoinedAndNoisyFrames()
    {
        byte[] stream = [0x00, 0x13, .. HuaweiVectors.Hex(HuaweiVectors.NoiseAck), .. HuaweiVectors.Hex(HuaweiVectors.NoiseCancelling), .. HuaweiVectors.Hex(HuaweiVectors.Se4Battery)];

        var whole = new HuaweiReader().Feed(stream);
        var reader = new HuaweiReader();
        var bytewise = stream.SelectMany(b => reader.Feed([b])).ToList();

        Assert.Equal([0x2B04, 0x2B2A, 0x0108], whole.Select(m => (int)m.Command));
        Assert.Equal(whole.Select(m => m.Command), bytewise.Select(m => m.Command));
    }

    [Fact]
    public void Reader_SkipsABadChecksum_AndABrokenParameter()
    {
        // SYNTHETIC
        var bad = HuaweiVectors.Hex(HuaweiVectors.Battery);
        bad[^1] ^= 1;

        var messages = new HuaweiReader().Feed([.. bad, .. HuaweiVectors.Frame(0x0108, 1, 9, 0), .. HuaweiVectors.Hex(HuaweiVectors.NoiseCancelling)]);

        Assert.Equal(0x2B2A, Assert.Single(messages).Command);
    }

    [Fact]
    public void Reader_NeverThrowsOnNoise()
    {
        var random = new Random(7);
        for (var round = 0; round < 300; round++)
        {
            var reader = new HuaweiReader();
            var noise = new byte[random.Next(1, 400)];
            random.NextBytes(noise);
            noise[0] = HuaweiFrame.Start;
            reader.Feed(noise);
            reader.Feed([0x5A, 0xFF, 0xFF]);
        }
    }

    [Fact]
    public async Task ARecordedFreeBudsSe4_GivesBatteryAndNoiseMode_AndFollowsItsPush()
    {
        var channel = Earbuds(HuaweiVectors.Se4Battery, HuaweiVectors.NoiseCancelling);
        var features = await OpenAsync("huawei.freebuds-se-4-anc", channel);

        var battery = Assert.Single(features.OfType<IBatteryFeature>());
        var noise = Assert.Single(features.OfType<INoiseControlFeature>());
        Assert.Equal([100, 100, 84], new[] { BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case }.Select(c => battery.Current.Get(c)!.Percent!.Value));
        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);

        channel.Emit(HuaweiVectors.Hex(HuaweiVectors.Se4BatteryPush), HuaweiVectors.Hex(HuaweiVectors.NoiseTransparency));

        Assert.Equal(98, battery.Current.Get(BatteryComponent.Left)!.Percent);
        Assert.Equal(NoiseMode.Transparency, noise.Current.Mode);
    }

    [Fact]
    public async Task Charging_IsReadPerPart()
    {
        var battery = (await OpenAsync("huawei.freebuds-6i", Earbuds(HuaweiVectors.Battery))).OfType<IBatteryFeature>().Single().Current;

        Assert.Equal((16, 32, 48), (battery.Get(BatteryComponent.Left)!.Percent, battery.Get(BatteryComponent.Right)!.Percent, battery.Get(BatteryComponent.Case)!.Percent));
        Assert.Equal(
            (ChargingState.NotCharging, ChargingState.Charging, ChargingState.NotCharging),
            (battery.Get(BatteryComponent.Left)!.Charging, battery.Get(BatteryComponent.Right)!.Charging, battery.Get(BatteryComponent.Case)!.Charging));
    }

    [Theory]
    [InlineData("huawei.freebuds-3", HuaweiVectors.BatteryOneLevel)]
    [InlineData("huawei.freelace-pro-2", HuaweiVectors.Battery)]
    public async Task OneLevel_IsShownAsTheWholeDevice(string entry, string reply)
    {
        var battery = (await OpenAsync(entry, Earbuds(reply))).OfType<IBatteryFeature>().Single();

        Assert.Equal([BatteryComponent.Combined], battery.Components);
        Assert.Equal(64, battery.Current.Get(BatteryComponent.Combined)!.Percent);
    }

    [Fact]
    public async Task ALevelOfZero_MeansNotKnown_NotEmpty()
    {
        // SYNTHETIC: the recorded reply's layout with the right bud and the case not reporting.
        var channel = Earbuds(Convert.ToHexString(HuaweiVectors.Frame(0x0108, 1, 1, 60, 2, 3, 60, 0, 0, 3, 3, 0, 0, 0)));

        var battery = (await OpenAsync("huawei.freebuds-7", channel)).OfType<IBatteryFeature>().Single().Current;

        Assert.Equal(60, battery.Get(BatteryComponent.Left)!.Percent);
        Assert.Null(battery.Get(BatteryComponent.Right)!.Percent);
        Assert.Null(battery.Get(BatteryComponent.Case)!.Percent);
        // A bud that is silent while the other one reports isn't connected
        Assert.Equal((BudStatus.Unknown, BudStatus.Disconnected, BudStatus.Unknown),
            (battery.Get(BatteryComponent.Left)!.Status, battery.Get(BatteryComponent.Right)!.Status, battery.Get(BatteryComponent.Case)!.Status));
    }

    [Fact]
    public async Task ASilentSerialPort_IsClosed_AndTheModelsChannelIsTried()
    {
        var silent = new FakeRfcommChannel();
        var earbuds = Earbuds(HuaweiVectors.Battery, HuaweiVectors.NoiseCancelling);
        var transports = new FakeHuaweiTransports(() => silent, number => number == 16 ? earbuds : null);
        var time = new FakeTimeProvider();

        var features = await Drive(new HuaweiDriver().OpenAsync(Context("huawei.freebuds-4i", transports, time)), time);

        Assert.Equal(["serial port", "channel 16"], transports.Opened);
        Assert.True(silent.Disposed);
        Assert.False(earbuds.Disposed);
        Assert.Equal(2, features.Count);
    }

    [Fact]
    public async Task NothingAnswers_ReturnsNothing_AndLeavesNoChannelOpen()
    {
        List<FakeRfcommChannel> channels = [new(), new()];
        var next = 0;
        var transports = new FakeHuaweiTransports(() => channels[next++], _ => channels[next++]);
        var time = new FakeTimeProvider();

        Assert.Empty(await Drive(new HuaweiDriver().OpenAsync(Context("huawei.freeclip", transports, time)), time));
        Assert.All(channels, c => Assert.True(c.Disposed));
    }

    [Fact]
    public async Task ANoiseChangeWithoutTheMode_MakesTheDriverAskForIt()
    {
        var channel = Earbuds(HuaweiVectors.Battery, HuaweiVectors.NoiseCancelling);
        var noise = (await OpenAsync("huawei.freebuds-4i", channel)).OfType<INoiseControlFeature>().Single();
        channel.Respond = f => Convert.ToHexStringLower(f) == HuaweiVectors.AskNoise ? [HuaweiVectors.Hex(HuaweiVectors.NoiseTransparency)] : [];

        // SYNTHETIC: 2B 03 with the parameter upstream reacts to.
        channel.Emit(HuaweiVectors.Frame(0x2B03, 1, 1, 2));
        await Task.Delay(20);

        Assert.Equal(NoiseMode.Transparency, noise.Current.Mode);
    }

    [Theory]

    // OpenFreebuds' own test frames (tests, anc handlers): the strength it was on goes along. "Ultra" is strength 2.
    [InlineData("honor.earbuds-3-pro", "5a0007002b2a010202016372", NoiseMode.Off, "5a0007002b0401020002f26f", "5a0007002b2a010200001531")]
    [InlineData("honor.earbuds-3-pro", "5a0007002b2a010202016372", NoiseMode.Transparency, "5a0007002b0401020202940d", "5a0007002b2a010200023573")]
    [InlineData("honor.earbuds-3-pro", "5a0007002b2a010200023573", NoiseMode.NoiseCancelling, "5a0007002b0401020103d17f", "5a0007002b2a010203015043")]
    public async Task AChange_SendsUpstreamsFrame_AndReadsItBack(string entry, string before, NoiseMode mode, string sent, string after)
    {
        var now = before;
        var channel = Earbuds(HuaweiVectors.Battery);
        channel.Respond = frame => Convert.ToHexStringLower(frame) switch
        {
            HuaweiVectors.AskBattery => [HuaweiVectors.Hex(HuaweiVectors.Battery)],
            HuaweiVectors.AskNoise => [HuaweiVectors.Hex(now)],
            var other when other == sent => Take(),
            _ => [],
        };
        byte[][] Take()
        {
            now = after;
            return [HuaweiVectors.Hex("5a0006002b040201003171")];
        }

        var time = new FakeTimeProvider();
        var features = await Drive(new HuaweiDriver().OpenAsync(Context(entry, new FakeHuaweiTransports(() => channel, _ => null), time)), time);
        var noise = features.OfType<INoiseControlFeature>().Single();

        Assert.Equal(CommandResult.Confirmed, await Drive(noise.SetModeAsync(mode), time));
        Assert.Equal(CapabilityAccess.ReadWrite, noise.Access);
        Assert.Equal(mode, noise.Current.Mode);
        Assert.All(channel.Written, f => Assert.Contains(Convert.ToHexStringLower(f), new[] { HuaweiVectors.AskBattery, HuaweiVectors.AskNoise, sent }));
    }

    [Fact]
    public async Task ARefusedChange_IsTold_AndTheModeStays()
    {
        // OpenFreebuds reads 3 in the second parameter as "failed"; the frame around it is SYNTHETIC.
        var refusal = HuaweiFrame.Change(HuaweiCommands.SetNoiseMode, 2, 3);
        var channel = Earbuds(HuaweiVectors.Battery, HuaweiVectors.NoiseCancelling);
        var questions = channel.Respond!;
        channel.Respond = frame => frame is [_, _, _, _, 0x2B, 0x04, ..] ? [refusal] : questions(frame);
        var time = new FakeTimeProvider();
        var features = await Drive(new HuaweiDriver().OpenAsync(Context("huawei.freebuds-se-4-anc", new FakeHuaweiTransports(() => channel, _ => null), time)), time);
        var noise = features.OfType<INoiseControlFeature>().Single();

        Assert.Equal(CommandResult.Rejected("The earbuds refused the change."), await Drive(noise.SetModeAsync(NoiseMode.Transparency), time));
        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);
        await ((IAsyncDisposable)features.OfType<IBatteryFeature>().Single()).DisposeAsync();
        Assert.True(channel.Disposed);
    }

    [Fact]
    public void ModelTable_MatchesTheShippedCatalog()
    {
        var entries = DeviceCatalog.FromDirectory(SoundcoreTests.Devices).Entries.Where(e => e.Driver == HuaweiDriver.DriverId).ToList();

        Assert.Equal(entries.Select(e => e.Id).Order(), HuaweiModels.Ids.Order());
        Assert.All(entries, e =>
        {
            Assert.True(HuaweiModels.TryGet(e.Id, out var model));
            Assert.Equal(model.HasNoiseMode, e.Features.Contains(FeatureId.NoiseCancelling));
            Assert.Equal(model.Single, e.Features.Any(f => f.Value == "battery.combined"));
            Assert.False(e.Verified);
        });
    }

    [Theory]
    [InlineData("HUAWEI FreeBuds Pro 4", "huawei.freebuds-pro-4")]
    [InlineData("HUAWEI FreeBuds SE", "huawei.freebuds-se")]
    [InlineData("HUAWEI FreeBuds SE 2", "huawei.freebuds-se-2")]
    [InlineData("FreeBuds 3", "huawei.freebuds-3")]
    [InlineData("荣耀Earbuds X10 Pro", "honor.earbuds-x10-pro")]
    [InlineData("HONOR Earbuds 2", "honor.earbuds-2")]
    public void Names_ResolveToTheirModel(string name, string entry) =>
        Assert.Equal(entry, BuiltInDrivers.CreateRegistry(SoundcoreTests.Devices).Resolve(new DeviceSignals(name)).Entry?.Id);

    [Theory]
    [InlineData("HUAWEI FreeBuds Pro 3")]
    [InlineData("HUAWEI FreeBuds Studio")]
    [InlineData("HONOR Earbuds X8")]
    public void ModelsNobodyConfirmed_GetNoDriver(string name) =>
        Assert.NotEqual(HuaweiDriver.DriverId, BuiltInDrivers.CreateRegistry(SoundcoreTests.Devices).Resolve(new DeviceSignals(name)).Driver?.Id);
}
