// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/spizganed/QuickBuds @ 4c593a31a89005b0e9c334776f374cc2390a06bc, core/src/wire.rs tests and docs/OPPO-PROTOCOL.md (the frames and payloads it marks as captured), Copyright (C) 2026 spizganed, GPL-3.0-or-later.
// Changes: replayed through Samaat's own driver.

using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Drivers;
using Samaat.Protocols.Oppo;
using Samaat.Transport;

namespace Samaat.Protocols.Tests;

/// <summary>Earbuds that answer as QuickBuds' captures say OnePlus Buds 4 do. The payloads are upstream's, not Samaat captures; what isn't is labelled SYNTHETIC.</summary>
internal sealed class FakeOppoEarbuds
{
    public byte[] Battery { get; set; } = [0, 3, 1, 0x64, 2, 0x64, 3, 0x50];

    public byte[]? Noise { get; set; } = [0, 1, 1, 0x08, 0x00];

    public byte[]? Offered { get; set; } = [0, 9, 1, 2, 3, 4, 8, 0x0B, 0xF1, 0xF2, 0xF3];

    public FakeRfcommChannel Channel { get; }

    public List<OppoMessage> Received { get; } = [];

    /// <summary>The status they answer a change with; null for no answer. With 0 they take the mode on.</summary>
    public byte? ChangeStatus { get; set; } = 0;

    /// <summary>How many more times the old mode is told after a change: upstream saw it for about 0.2 seconds.</summary>
    public int StaleReads { get; set; }

    private byte[]? _next;

    public FakeOppoEarbuds()
    {
        Channel = new FakeRfcommChannel { Respond = Answer };
    }

    private byte[][] Answer(byte[] frame)
    {
        var message = Assert.Single(new OppoReader().Feed(frame));
        Received.Add(message);
        var reply = message.Command switch
        {
            0x0100 => [0x00, 0xFF, 0x77, 0x5A, 0xEA, 0x67, 0x0E, 0x20, 0x07],
            0x0106 => Battery,
            0x010C => TellNoise(),
            0x0404 => Change(message.Payload),
            0x0200 => Offered,
            _ => null,
        };
        return reply is null ? [] : [OppoFrame.Encode((ushort)(message.Command | 0x8000), message.Sequence, reply)];
    }

    private byte[]? TellNoise()
    {
        if (_next is not null && StaleReads-- <= 0)
        {
            (Noise, _next) = (_next, null);
        }

        return Noise;
    }

    private byte[]? Change(byte[] payload)
    {
        if (ChangeStatus == 0)
        {
            _next = [0, .. payload];
        }

        return ChangeStatus is { } status ? [status] : null;
    }

    public void Push(params byte[] payload) => Channel.Emit(OppoFrame.Encode(0x0204, 0xFF, payload));
}

public sealed class OppoTests
{
    private static byte[] Hex(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    private static OppoMessage One(string hex) => Assert.Single(new OppoReader().Feed(Hex(hex)));

    private static DriverContext Context(string entry, IDeviceTransports transports, TimeProvider? time = null, params Guid[] services) => new(
        new DeviceSignals("OnePlus", ServiceUuids: new HashSet<Guid>(services)),
        new CatalogEntry(entry, "OnePlus", "OnePlus", OppoDriver.DriverId, new DeviceMatch(), false, [], new HashSet<FeatureId>()),
        transports,
        time ?? new FakeTimeProvider());

    private static Task<IReadOnlyList<IFeature>> OpenAsync(string entry, FakeOppoEarbuds earbuds) =>
        new OppoDriver().OpenAsync(Context(entry, new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(earbuds.Channel))));

    // ---- frames ----

    [Fact]
    public void Encode_MatchesTheCapturedHandshake() =>
        Assert.Equal(Hex("AA 07 00 00 00 01 01 00 00"), OppoFrame.Encode(OppoCommands.Handshake, 1, []));

    [Fact]
    public void Reader_DecodesTheCapturedPushes()
    {
        var noise = One("AA 0C 00 00 04 02 FF 05 00 03 01 01 08 00");
        var flagged = One("AA 0C 08 00 04 02 42 05 00 04 01 01 02 01");

        Assert.Equal((0x0204, 0xFF), (noise.Command, noise.Sequence));
        Assert.Equal([3, 1, 1, 8, 0], noise.Payload);
        Assert.Equal((0x0204, 0x42), (flagged.Command, flagged.Sequence));
        Assert.Equal([4, 1, 1, 2, 1], flagged.Payload);
    }

    [Fact]
    public void Reader_TakesAReplyLongerThanItsStatedPayload()
    {
        // realme Buds Air 5's handshake reply: the stated length is 5, seven bytes follow, and the extra two are left out.
        Assert.Equal([0, 0xBF, 0x0F, 0x5A, 0], One("AA 0E 00 00 00 81 01 05 00 00 BF 0F 5A 00 45 70").Payload);
    }

    [Fact]
    public void Reader_JoinsSlices_AndLongLengths()
    {
        // SYNTHETIC: a 200-byte message in one frame with a two-byte length, then the same in three slices.
        var payload = Enumerable.Range(0, 200).Select(i => (byte)i).ToArray();
        byte[] message = [0x06, 0x81, 9, 200, 0, .. payload];
        byte[] whole = [0xAA, 0xCF, 0x01, 0, 0, .. message];
        byte[] Slice(byte kind, byte number, byte[] part) => [0xAA, (byte)(3 + part.Length), kind, 0, number, .. part];
        byte[] sliced = [.. Slice(1, 0, message[..90]), .. Slice(2, 1, message[90..180]), .. Slice(3, 2, message[180..])];

        var messages = new OppoReader().Feed([.. whole, .. sliced, .. Slice(3, 1, message[..20])]);

        Assert.Equal(2, messages.Count);
        Assert.All(messages, m => Assert.Equal(payload, m.Payload));
    }

    [Fact]
    public void Reader_ResyncsAfterAnEndlessLength_AndNoise()
    {
        var reader = new OppoReader();

        Assert.Equal(0x0100, Assert.Single(reader.Feed(Hex("13 AA 80 80 80 AA 07 00 00 00 01 01 00 00"))).Command);
        Assert.Empty(reader.Feed(new byte[10_000]));
        Assert.Single(reader.Feed(Hex("AA 07 00 00 00 01 01 00 00")));
    }

    [Fact]
    public void Reader_NeverThrowsOnNoise()
    {
        var random = new Random(7);
        for (var round = 0; round < 300; round++)
        {
            var noise = new byte[random.Next(1, 400)];
            random.NextBytes(noise);
            noise[0] = OppoFrame.Start;
            var reader = new OppoReader();
            foreach (var message in reader.Feed(noise))
            {
                _ = OppoMessages.Battery(message with { Command = 0x8106 }, false, DateTimeOffset.UnixEpoch);
                _ = OppoMessages.NoiseBits(message with { Command = 0x810C });
                _ = OppoMessages.SubscribeTo(message);
            }
        }
    }

    // ---- which service ----

    [Fact]
    public void Services_PreferTheVendorOnes_AndUseTheSerialPortOnlyWithoutThem()
    {
        IReadOnlyList<Guid> Pick(params Guid[] listed) => OppoDriver.Services(new HashSet<Guid>(listed));

        Assert.Equal([OppoDriver.MainService], Pick(OppoDriver.SerialPort, OppoDriver.MainService));
        Assert.Equal([OppoDriver.SecondService], Pick(OppoDriver.SecondService));
        Assert.Equal([OppoDriver.SerialPort], Pick(OppoDriver.SerialPort));
        Assert.Equal([OppoDriver.MainService, OppoDriver.SecondService], Pick());
    }

    // ---- driver ----

    [Fact]
    public async Task Buds4_GivesBatteryAndNoiseMode_AndFollowsPushes()
    {
        var earbuds = new FakeOppoEarbuds();
        var features = await OpenAsync("oneplus.buds-4", earbuds);

        var battery = Assert.Single(features.OfType<IBatteryFeature>());
        var noise = Assert.Single(features.OfType<INoiseControlFeature>());
        Assert.Equal((100, 100, 80), (battery.Current.Get(BatteryComponent.Left)!.Percent, battery.Current.Get(BatteryComponent.Right)!.Percent, battery.Current.Get(BatteryComponent.Case)!.Percent));
        Assert.Equal(NoiseMode.Off, noise.Current.Mode);

        earbuds.Push(3, 1, 1, 0x80, 0x00);
        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);

        // The level smart mode chose, and the button's cycle: neither is a mode.
        earbuds.Push(3, 4, 1, 0x20, 0x00);
        earbuds.Push(3, 2, 1, 0x07, 0x08);
        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);

        earbuds.Push(3, 1, 1, 0x00, 0x01);
        Assert.Equal(NoiseMode.Transparency, noise.Current.Mode);
        earbuds.Push(3, 1, 1, 0x00, 0x08);
        Assert.Equal(NoiseMode.Adaptive, noise.Current.Mode);
    }

    [Fact]
    public async Task TheSameBits_MeanOtherModesOnRealme()
    {
        // realme Buds Air Pro and T300: 08 is noise cancelling, which is off on OnePlus.
        var earbuds = new FakeOppoEarbuds { Noise = [0, 1, 1, 0x08], Battery = [0, 3, 1, 0x64, 2, 0x64, 3, 0x3C] };

        var noise = (await OpenAsync("realme.buds-air-pro", earbuds)).OfType<INoiseControlFeature>().Single();

        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);
        earbuds.Push(3, 1, 1, 0x02);
        Assert.Equal(NoiseMode.Transparency, noise.Current.Mode);
        earbuds.Push(3, 1, 1, 0x01);
        Assert.Equal(NoiseMode.Off, noise.Current.Mode);
    }

    [Fact]
    public async Task ABitNobodyHasSeen_LeavesTheModeAlone()
    {
        var earbuds = new FakeOppoEarbuds { Noise = [0, 1, 1, 0x00, 0x40] };
        Assert.Empty((await OpenAsync("oneplus.buds-pro-3", earbuds)).OfType<INoiseControlFeature>());

        earbuds = new FakeOppoEarbuds();
        var noise = (await OpenAsync("oneplus.buds-pro-3", earbuds)).OfType<INoiseControlFeature>().Single();
        earbuds.Push(3, 1, 1, 0x00, 0x40);
        Assert.Equal(NoiseMode.Off, noise.Current.Mode);
    }

    [Fact]
    public async Task ZeroOrMoreThanFull_MeansNotKnown_AndAMissingPartKeepsItsLevel()
    {
        // The case at FF is realme Buds Air 3's, at 0 it is a closed lid.
        var earbuds = new FakeOppoEarbuds { Battery = [0, 3, 1, 0x46, 2, 0xC6, 3, 0xFF] };
        var battery = (await OpenAsync("realme.buds-air-3", earbuds)).OfType<IBatteryFeature>().Single();

        Assert.Null(battery.Current.Get(BatteryComponent.Case)!.Percent);
        Assert.Equal((70, ChargingState.NotCharging), (battery.Current.Get(BatteryComponent.Left)!.Percent, battery.Current.Get(BatteryComponent.Left)!.Charging));
        Assert.Equal((70, ChargingState.Charging), (battery.Current.Get(BatteryComponent.Right)!.Percent, battery.Current.Get(BatteryComponent.Right)!.Charging));

        earbuds.Push(1, 1, 1, 0x5A);
        Assert.Equal(90, battery.Current.Get(BatteryComponent.Left)!.Percent);
        Assert.Equal(70, battery.Current.Get(BatteryComponent.Right)!.Percent);

        // A list that says more parts than it has is ignored.
        earbuds.Push(1, 3, 1, 0x10);
        Assert.Equal(90, battery.Current.Get(BatteryComponent.Left)!.Percent);
    }

    [Fact]
    public async Task ANeckband_ShowsOneLevel()
    {
        // SYNTHETIC: the reply layout with one part.
        var battery = (await OpenAsync("oneplus.bullets-wireless-z3", new FakeOppoEarbuds { Battery = [0, 1, 1, 0x3C] })).OfType<IBatteryFeature>().Single();

        Assert.Equal([BatteryComponent.Combined], battery.Components);
        Assert.Equal(60, battery.Current.SummaryPercent);
    }

    [Fact]
    public async Task ATimeRequest_IsAnsweredWithItsSequence()
    {
        var earbuds = new FakeOppoEarbuds();
        var time = new FakeTimeProvider(DateTimeOffset.FromUnixTimeSeconds(0x01020304));
        var transports = new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(earbuds.Channel));
        await new OppoDriver().OpenAsync(Context("oneplus.nord-buds-3-pro", transports, time));

        earbuds.Channel.Emit(OppoFrame.Encode(0x0500, 0x2A, [0, 0, 0, 0]));
        await Task.Delay(20);

        var answer = earbuds.Received[^1];
        Assert.Equal((0x8500, 0x2A), (answer.Command, answer.Sequence));
        Assert.Equal([0, 4, 3, 2, 1], answer.Payload);
    }

    [Theory]
    [InlineData(new byte[] { 0, 2, 2, 1 }, new byte[] { 2, 1, 2 })]
    [InlineData(new byte[] { 0, 9, 1, 2, 3, 4, 8, 0x0B, 0xF1, 0xF2, 0xF3 }, new byte[] { 3, 1, 2, 3 })]
    public async Task Subscribe_AsksOnlyForWhatTheEarbudsOffer(byte[] offered, byte[] expected)
    {
        var earbuds = new FakeOppoEarbuds { Offered = offered };

        await OpenAsync("oneplus.nord-buds-3-pro", earbuds);

        Assert.Equal(expected, earbuds.Received.Single(m => m.Command == OppoCommands.Subscribe).Payload);
    }

    [Fact]
    public void TheChange_MatchesTheCapturedOne() =>
        Assert.Equal(Hex("AA 0A 00 00 04 04 06 03 00 01 01 01"), OppoFrame.Encode(OppoCommands.SetNoiseMode, 6, OppoNoiseModes.Set(OppoNoiseBits.OnePlus, NoiseMode.Off)));

    private static async Task<CommandResult> SwitchAsync(string entry, FakeOppoEarbuds earbuds, NoiseMode mode, Action<INoiseControlFeature>? then = null)
    {
        var time = new FakeTimeProvider();
        var features = await new OppoDriver().OpenAsync(Context(entry, new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(earbuds.Channel)), time));
        var noise = features.OfType<INoiseControlFeature>().Single();
        Assert.Equal(CapabilityAccess.ReadWrite, noise.Access);
        var change = noise.SetModeAsync(mode);
        for (var i = 0; i < 200 && !change.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(1);
        }

        then?.Invoke(noise);
        return await change;
    }

    [Theory]

    // QuickBuds, OPPO-PROTOCOL.md section 14: the values captured for each family.
    [InlineData("oneplus.buds-4", NoiseMode.Off, "010101")]
    [InlineData("oneplus.buds-4", NoiseMode.NoiseCancelling, "010102")]
    [InlineData("oneplus.buds-4", NoiseMode.Transparency, "010104")]
    [InlineData("realme.buds-t300", NoiseMode.NoiseCancelling, "010108")]
    [InlineData("realme.buds-t300", NoiseMode.Transparency, "010102")]
    public async Task AChange_SendsTheFamilysBit_AndReadsItBack(string entry, NoiseMode mode, string payload)
    {
        // Each family starts from a mode of its own that isn't the one asked for; the old mode is still told once.
        var earbuds = new FakeOppoEarbuds { Noise = entry.StartsWith("oneplus", StringComparison.Ordinal) ? [0, 1, 1, 0x00, 0x08] : [0, 1, 1, 0x01], StaleReads = 1 };

        var result = await SwitchAsync(entry, earbuds, mode, noise => Assert.Equal(mode, noise.Current.Mode));

        Assert.Equal(CommandResult.Confirmed, result);
        Assert.Equal(payload, Convert.ToHexString(Assert.Single(earbuds.Received, m => m.Command == 0x0404).Payload));
    }

    [Fact]
    public async Task ARefusedChange_SaysWhy_AndKeepsTheMode()
    {
        // 0E is what the earbuds answer when none of them is worn (upstream's note).
        var earbuds = new FakeOppoEarbuds { ChangeStatus = 0x0E };

        var result = await SwitchAsync("oneplus.buds-4", earbuds, NoiseMode.Transparency, noise => Assert.Equal(NoiseMode.Off, noise.Current.Mode));

        Assert.Equal(CommandResult.Rejected("Put an earbud in your ear first, then try again."), result);
    }

    [Fact]
    public async Task NothingButTheKnownMessagesIsEverWritten()
    {
        var earbuds = new FakeOppoEarbuds();
        await SwitchAsync("oneplus.buds-4", earbuds, NoiseMode.Transparency);
        earbuds.Channel.Emit(OppoFrame.Encode(0x0500, 1, []));

        Assert.All(earbuds.Received, m => Assert.Contains(m.Command, new ushort[] { 0x0100, 0x0106, 0x010C, 0x0200, 0x0205, 0x0404, 0x8500 }));
    }

    [Fact]
    public async Task SilentEarbuds_ReturnNothing_InsideTheTimeADeviceGets()
    {
        var channel = new FakeRfcommChannel();
        var time = new FakeTimeProvider();
        var start = time.GetUtcNow();
        var open = new OppoDriver().OpenAsync(Context("oneplus.buds-4", new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(channel)), time));
        while (!open.IsCompleted && time.GetUtcNow() - start < TimeSpan.FromSeconds(20))
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(1);
        }

        Assert.Empty(await open);
        Assert.True(channel.Disposed);
        Assert.True(time.GetUtcNow() - start <= TimeSpan.FromSeconds(5), $"took {time.GetUtcNow() - start}");
    }

    [Fact]
    public async Task EveryLevelUnknown_ReturnsNothing()
    {
        var earbuds = new FakeOppoEarbuds { Battery = [0, 1, 3, 0] };

        Assert.Empty(await OpenAsync("oneplus.buds-4", earbuds));
        Assert.True(earbuds.Channel.Disposed);
    }

    // ---- model table and catalog ----

    [Fact]
    public void ModelTable_MatchesTheShippedCatalog()
    {
        var entries = DeviceCatalog.FromDirectory(SoundcoreTests.Devices).Entries.Where(e => e.Driver == OppoDriver.DriverId).ToList();

        Assert.Equal(entries.Select(e => e.Id).Order(), OppoModels.Ids.Order());
        Assert.All(entries, e =>
        {
            Assert.True(OppoModels.TryGet(e.Id, out var model));
            Assert.Equal(model.Noise != OppoNoiseBits.None, e.Features.Contains(FeatureId.NoiseCancelling));
            Assert.Equal(model.Noise == OppoNoiseBits.OnePlusAdaptive, e.Features.Contains(FeatureId.AdaptiveNoise));
            Assert.Equal(model.Single, e.Features.Any(f => f.Value == "battery.combined"));
            Assert.False(e.Verified);
        });
    }

    [Theory]
    [InlineData("OnePlus Buds 4", "oneplus.buds-4")]
    [InlineData("OnePlus Buds Pro 2R", "oneplus.buds-pro-2r")]
    [InlineData("OPPO Enco Air5 Pro", "oppo.enco-air5-pro")]
    [InlineData("realme Buds T200", "realme.buds-t200")]
    [InlineData("realme Buds T200x", "realme.buds-t200x")]
    public void Names_ResolveToTheirModel(string name, string entry)
    {
        var resolution = BuiltInDrivers.CreateRegistry(SoundcoreTests.Devices).Resolve(new DeviceSignals(name));

        Assert.Equal((entry, OppoDriver.DriverId), (resolution.Entry?.Id, resolution.Driver?.Id));
    }

    [Theory]
    [InlineData("realme Buds T200 Lite")]
    [InlineData("OnePlus Buds")]
    [InlineData("OPPO Enco X3")]
    public void ModelsNobodyConfirmed_AndTheOneSamaatAlreadyKnows_DontGetThisDriver(string name) =>
        Assert.NotEqual(OppoDriver.DriverId, BuiltInDrivers.CreateRegistry(SoundcoreTests.Devices).Resolve(new DeviceSignals(name)).Driver?.Id);
}
