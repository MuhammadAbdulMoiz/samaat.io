// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Protocols.Sony;
using Samaat.Transport;

namespace Samaat.Protocols.Tests;

/// <summary>
/// Protocol v2. The WF-1000XM5 and WF-C500 messages are what real earbuds answered, from owners' reports in PairFree
/// (https://github.com/Omega-Destroyer/PairFree @ 67877f47, data/sony/reports, GPL-3.0); not Samaat captures.
/// Everything labelled SYNTHETIC is made from docs/protocols/sony.md.
/// </summary>
public sealed class SonyV2Tests
{
    private static readonly Guid V1 = Guid.Parse("96CC203E-5068-46AD-B32D-E316F5E069BA");
    private static readonly Guid V2 = Guid.Parse("956C7B26-D49A-4BA8-B03F-B17D393CB6E2");

    private static byte[] Hex(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    // WF-1000XM5, firmware 6.1.0: the left bud isn't worn or in reach, the right is full, ambient sound at level 20.
    private static Dictionary<string, string> Xm5Buds => new()
    {
        ["0000"] = "01 00 03 00 30 18 00 00",
        ["2209"] = "23 09 00 00 64 00 64 64",
        ["220A"] = "23 0A 28 00 1E",
        ["6617"] = "67 17 01 01 01 00 14",
    };

    private sealed record Opened(IReadOnlyList<IFeature> Features, FakeRfcommChannel Channel, FakeRfcommTransports Transports, FakeTimeProvider Time)
    {
        public IReadOnlyList<string> Asked => Channel.Written
            .Select(f => Assert.Single(new SonyReader().Feed(f)))
            .Where(m => m.Kind == SonyFrame.KindCommand)
            .Select(m => Convert.ToHexString(m.Payload))
            .ToList();

        public IBatteryFeature Battery => Assert.Single(Features.OfType<IBatteryFeature>());

        public INoiseControlFeature Noise => Assert.Single(Features.OfType<INoiseControlFeature>());

        public void Push(string payload) => Channel.Emit(SonyFrame.Encode(SonyFrame.KindCommand, 0, Hex(payload)));
    }

    private static async Task<Opened> OpenAsync(string entry, Dictionary<string, string> script, bool allowWrites = false, Guid? only = null)
    {
        var channel = new FakeRfcommChannel
        {
            Respond = frame =>
            {
                var message = Assert.Single(new SonyReader().Feed(frame));
                if (message.Kind != SonyFrame.KindCommand)
                {
                    return [];
                }

                var ack = SonyFrame.Encode(SonyFrame.KindAck, (byte)(1 - message.Seq), []);
                return script.TryGetValue(Convert.ToHexString(message.Payload), out var reply)
                    ? [ack, SonyFrame.Encode(SonyFrame.KindCommand, 0, Hex(reply))]
                    : [ack];
            },
        };
        var transports = new FakeRfcommTransports((service, _) => Task.FromResult<IRfcommChannel?>(only is null || service == only ? channel : null));
        var time = new FakeTimeProvider();
        var context = new DriverContext(new DeviceSignals("Sony"), new CatalogEntry(entry, "Sony", "Sony", SonyDriver.DriverId, new DeviceMatch(), false, [], new HashSet<FeatureId>()), transports, time);
        var opening = new SonyDriver(allowWrites).OpenAsync(context);
        await DriveAsync(opening, time);
        return new Opened(await opening, channel, transports, time);
    }

    private static async Task DriveAsync(Task task, FakeTimeProvider time)
    {
        for (var i = 0; i < 200 && !task.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(1);
        }
    }

    [Fact]
    public async Task Wf1000Xm5_ReadsBothBudsTheCaseAndTheNoiseMode()
    {
        var opened = await OpenAsync("sony.wf-1000xm5", Xm5Buds);

        Assert.Equal(V2, Assert.Single(opened.Transports.Opened));
        Assert.Equal(["0000", "2209", "220A", "6617"], opened.Asked);
        Assert.Equal(BudStatus.Disconnected, opened.Battery.Current.Get(BatteryComponent.Left)!.Status);
        Assert.Null(opened.Battery.Current.Get(BatteryComponent.Left)!.Percent);
        Assert.Equal(100, opened.Battery.Current.Get(BatteryComponent.Right)!.Percent);
        Assert.Equal(40, opened.Battery.Current.Get(BatteryComponent.Case)!.Percent);
        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task Wf1000Xm5_PushesUpdateTheBatteryAndTheMode()
    {
        var opened = await OpenAsync("sony.wf-1000xm5", Xm5Buds);

        opened.Push("25 09 64 00 64 00 64 64");
        opened.Push("69 17 01 01 00 01 0A");

        Assert.Equal(100, opened.Battery.Current.Get(BatteryComponent.Left)!.Percent);
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task WfC500_UsesTheOtherNumber_AndHasNoCaseOrNoiseMode()
    {
        // The left bud reported level 0 with charging byte 02, the right 100 %.
        var opened = await OpenAsync("sony.wf-c500", new() { ["0000"] = "01 00 02 00 00 01 00 00", ["2201"] = "23 01 00 02 64 00" });

        Assert.Equal(["0000", "2201"], opened.Asked);
        Assert.Single(opened.Features);
        Assert.Equal([BatteryComponent.Left, BatteryComponent.Right], opened.Battery.Components.Order());
        Assert.Equal(BudStatus.Disconnected, opened.Battery.Current.Get(BatteryComponent.Left)!.Status);
        Assert.Equal(100, opened.Battery.Current.Get(BatteryComponent.Right)!.Percent);
    }

    [Fact]
    public async Task Buds_FallBackToTheOtherBatteryNumber()
    {
        // SYNTHETIC
        var opened = await OpenAsync("sony.linkbuds", new() { ["0000"] = "01 00 02 00 10 00 00 00", ["2201"] = "23 01 50 00 46 01", ["220A"] = "23 0A 1E 01" });

        Assert.Equal(["0000", "2209", "2201", "220A"], opened.Asked);
        Assert.Equal(80, opened.Battery.Current.Get(BatteryComponent.Left)!.Percent);
        Assert.Equal(ChargingState.Charging, opened.Battery.Current.Get(BatteryComponent.Right)!.Charging);
        Assert.Equal(ChargingState.Charging, opened.Battery.Current.Get(BatteryComponent.Case)!.Charging);
    }

    [Fact]
    public async Task Headset_ZerosUnderOneNoiseTypeMeanAskingTheNext()
    {
        // SYNTHETIC: a WH-1000XM6 answers type 17 with zeros; if a firmware does that with 19, 17 is asked next.
        var opened = await OpenAsync("sony.wh-1000xm6", new() { ["0000"] = "01 00 03 00 00 00 00 00", ["2200"] = "23 00 5A 01", ["6619"] = "67 19 00 00 00 00 00 00 00", ["6617"] = "67 17 01 00 00 00 14" });

        Assert.Equal(["0000", "2200", "6619", "6617"], opened.Asked);
        Assert.Equal(90, opened.Battery.Current.Get(BatteryComponent.Combined)!.Percent);
        Assert.Equal(NoiseMode.Off, opened.Noise.Current.Mode);
    }

    [Fact]
    public void AWh1000Xm6StyleReply_WithItsTwoExtraBytes_IsRead()
    {
        // SYNTHETIC
        Assert.Equal(NoiseMode.NoiseCancelling, SonyNoiseReport.TryParseV2(Hex("67 19 01 01 00 00 0A 00 01"))?.Mode);
        Assert.Null(SonyNoiseReport.TryParseV2(Hex("67 17 00 00 00 00 00")));
        Assert.Null(SonyNoiseReport.TryParseV2(Hex("67 17 01 01 02 00 00")));
        Assert.Null(SonyNoiseReport.TryParseV2(Hex("67 17 01 01")));
    }

    [Fact]
    public async Task TheOtherServiceIsTriedWhenTheFirstIsMissing_AndTheInitReplyDecides()
    {
        // SYNTHETIC: earbuds listed as v1 that a firmware update moved to v2.
        var opened = await OpenAsync("sony.wf-1000xm3", Xm5Buds, only: V2);

        Assert.Equal([V1, V2], opened.Transports.Opened);
        Assert.Equal(100, opened.Battery.Current.Get(BatteryComponent.Right)!.Percent);
    }

    [Fact]
    public async Task AV1HeadsetIsNeverSentTheV2BatteryQuestion()
    {
        // SYNTHETIC: 0x22 turns a v1 headset off, so a model listed as v2 that answers init as v1 gets v1 questions.
        var opened = await OpenAsync("sony.wh-1000xm5", new() { ["0000"] = "01 00 40 10", ["1000"] = "11 00 46 00", ["6602"] = "67 02 00 00 00 00 00 00" });

        Assert.Equal(["0000", "1000", "6602"], opened.Asked);
        Assert.Equal(70, opened.Battery.Current.Get(BatteryComponent.Combined)!.Percent);

        await using var session = new SonySession(new FakeRfcommChannel(), true, new FakeTimeProvider(), TimeSpan.FromSeconds(1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SendCommandAsync([0x22, 0x00], CancellationToken.None));
    }

    [Theory]
    [InlineData(NoiseMode.NoiseCancelling, "68 17 01 01 00 00 14", "67 17 01 01 00 00 14")]
    [InlineData(NoiseMode.Off, "68 17 01 00 00 00 14", "67 17 01 00 00 00 14")]
    public async Task AModelSonyBridgeNames_ChangesItsMode_AndReadsItBack(NoiseMode mode, string sent, string after)
    {
        var script = Xm5Buds;
        var opened = await OpenAsync("sony.wf-1000xm5", script, allowWrites: true);
        var device = opened.Channel.Respond!;
        opened.Channel.Respond = frame =>
        {
            if (Assert.Single(new SonyReader().Feed(frame)).Payload is [0x68, ..])
            {
                script["6617"] = after;
            }

            return device(frame);
        };

        var change = opened.Noise.SetModeAsync(mode);
        await DriveAsync(change, opened.Time);

        Assert.Equal(CommandResult.Confirmed, await change);
        Assert.Equal(CapabilityAccess.ReadWrite, opened.Noise.Access);
        Assert.Equal([sent.Replace(" ", ""), "6617"], opened.Asked.TakeLast(2));
        Assert.Equal(mode, opened.Noise.Current.Mode);
    }

    [Theory]

    // Type 19 answers: nobody has written to these. And a WF-C710N, which nobody names although it answers type 17.
    [InlineData("sony.wf-1000xm6", "6619", "67 19 01 01 01 00 14")]
    [InlineData("sony.wf-c710n", "6617", "67 17 01 01 01 00 14")]
    public async Task OtherModelsStayReadOnly_EvenWhenTheDriverAllowsWrites(string entry, string question, string answer)
    {
        var script = Xm5Buds;
        script.Remove("6617");
        script[question] = answer;
        var opened = await OpenAsync(entry, script, allowWrites: true);
        var before = opened.Asked.Count;

        Assert.Equal(CapabilityAccess.ReadOnly, opened.Noise.Access);
        Assert.Equal(CommandStatus.Unsupported, (await opened.Noise.SetModeAsync(NoiseMode.Off)).Status);
        Assert.Equal(before, opened.Asked.Count);
    }

    [Fact]
    public async Task NoBatteryReply_GivesNothingAndDisposes()
    {
        var opened = await OpenAsync("sony.wh-ch720n", new() { ["0000"] = "01 00 03 00 00 00 00 00" });

        Assert.Empty(opened.Features);
        Assert.True(opened.Channel.Disposed);
    }
}
