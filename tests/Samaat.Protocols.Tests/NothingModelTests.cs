// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/Omega-Destroyer/PairFree @ 67877f47ebce79ce2893799384f36ee48eb0e36e, data/nothing/reports/*.txt (the payloads only), GPL-3.0.
// Changes: replayed through Samaat's own driver.

using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.Equalizer;
using Samaat.Core.NoiseControl;
using Samaat.Drivers;
using Samaat.Protocols.Nothing;
using Samaat.Transport;

namespace Samaat.Protocols.Tests;

/// <summary>Replies that owners' Nothing and CMF devices gave, from device reports sent to PairFree. Not Samaat captures.</summary>
public sealed class NothingModelTests
{
    private const string NoReply = "";

    /// <summary>Model id, battery, noise and preset replies; then left or whole level, right, case, noise mode, preset.</summary>
    public static readonly TheoryData<string, string, string, string, int?, int?, int?, NoiseMode?, int?> Reports = new()
    {
        // B170, Headphone (1): adaptive was the last strength.
        { "70b1", "010632", "010500020400", "00", 50, null, null, NoiseMode.Off, 0 },
        // B171, Ear: the case is closed.
        { "71b1", "02025f0364", "010700020100", "00", 95, 100, null, NoiseMode.Transparency, 0 },
        // B174, Ear (open): no noise control.
        { "74b1", "03025f035f0464", NoReply, "00", 95, 95, 100, null, 0 },
        // B185, CMF Buds 2a, its case charging.
        { "85b1", "030246034b048a", "020100010700", "06", 70, 75, 10, NoiseMode.Transparency, 6 },
        // B193, CMF Buds Neo.
        { "93b1", "0302640364042d", "020400010500", "04", 100, 100, 45, NoiseMode.Off, 4 },
        // B195, CMF Buds Pro 2.
        { "95b1", "03026403640455", "010500020100", "06", 100, 100, 85, NoiseMode.Off, 6 },
        // B198, Headphone (a).
        { "98b1", "010641", "010500020400", "03", 65, null, null, NoiseMode.Off, 3 },
        // B201, Ear (3), with only the right bud out.
        { "01b2", "010364", "010500020100", "00", null, 100, null, NoiseMode.Off, 0 },
    };

    private static FakeRfcommChannel Device(string model, string battery, string noise, string preset) => new()
    {
        Respond = frame =>
        {
            var request = Assert.Single(new NothingReader().Feed(frame));
            var payload = request.Command switch
            {
                NothingCommands.ModelId => model,
                NothingCommands.Battery => battery,
                NothingCommands.AncRead => noise,
                NothingCommands.EqRead or NothingCommands.NothingEqRead => preset,
                _ => throw new InvalidOperationException($"{request.Command:X4} must not be sent"),
            };
            return [NothingFrame.Encode(NothingCommands.ReplyTo(request.Command), request.Seq, Convert.FromHexString(payload))];
        },
    };

    private static Task<IReadOnlyList<IFeature>> OpenAsync(FakeRfcommChannel channel) => new NothingDriver().OpenAsync(new DriverContext(
        new DeviceSignals("Nothing"),
        new CatalogEntry("nothing.test", "Nothing", "Nothing", NothingDriver.DriverId, new DeviceMatch(), false, [], new HashSet<FeatureId>()),
        new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(channel)),
        new FakeTimeProvider()));

    [Theory]
    [MemberData(nameof(Reports))]
    public async Task AnOwnersReport_GivesWhatItSays_AndThePresetIsReadOnly(
        string model, string battery, string noise, string preset, int? first, int? right, int? caseLevel, NoiseMode? mode, int? presetId)
    {
        var channel = Device(model, battery, noise, preset);

        var features = await OpenAsync(channel);

        var levels = features.OfType<IBatteryFeature>().Single();
        Assert.Equal(first, (levels.Current.Get(BatteryComponent.Left) ?? levels.Current.Get(BatteryComponent.Combined))?.Percent);
        Assert.Equal(right, levels.Current.Get(BatteryComponent.Right)?.Percent);
        Assert.Equal(caseLevel, levels.Current.Get(BatteryComponent.Case)?.Percent);
        Assert.Equal(mode, features.OfType<INoiseControlFeature>().SingleOrDefault()?.Current.Mode);
        var eq = features.OfType<IEqualizerFeature>().Single();
        Assert.Equal(presetId, eq.CurrentPresetId);
        Assert.Equal((Verification.Unverified, Verification.Unverified), (levels.Verification, eq.Verification));

        Assert.Equal(CommandStatus.Unsupported, (await eq.SetPresetAsync(1)).Status);
        if (features.OfType<INoiseControlFeature>().SingleOrDefault() is { } control)
        {
            Assert.Equal((CapabilityAccess.ReadWrite, Verification.Unverified), (control.Access, control.Verification));
        }

        Assert.DoesNotContain(channel.Written, f => NothingCommands.IsWrite(Assert.Single(new NothingReader().Feed(f)).Command));
    }

    [Theory]
    [InlineData("71b1", NoiseMode.Off, "010500")]
    [InlineData("95b1", NoiseMode.Transparency, "010700")]
    [InlineData("95b1", NoiseMode.NoiseCancelling, "010100")]
    public async Task AnUntriedModel_ChangesItsMode_AndReadsItBack(string model, NoiseMode mode, string payload)
    {
        // The change ear-web sends to every Nothing and CMF model: F00F with 01, the mode and 00.
        var now = mode == NoiseMode.Off ? "010700020100" : "010500020100";
        var channel = Device(model, "0206500350", now, "00");
        var noise = (await OpenAsync(channel)).OfType<INoiseControlFeature>().Single();
        var before = channel.Respond!;
        var after = Device(model, "0206500350", payload + "020100", "00").Respond!;
        channel.Respond = frame => Assert.Single(new NothingReader().Feed(frame)).Command == 0xF00F ? Switch(frame) : before(frame);
        byte[][] Switch(byte[] frame)
        {
            var request = Assert.Single(new NothingReader().Feed(frame));
            Assert.Equal(payload, Convert.ToHexString(request.Payload));
            before = after;
            return [NothingFrame.Encode(NothingCommands.ReplyTo(request.Command), request.Seq, [])];
        }

        Assert.Equal(CommandResult.Confirmed, await noise.SetModeAsync(mode));

        Assert.Equal(mode, noise.Current.Mode);
    }

    [Theory]
    [InlineData("71b1", NoiseMode.NoiseCancelling)]
    [InlineData("68b1", NoiseMode.Off)]
    public async Task ByteFour_IsAdaptiveNoiseCancelling_ExceptOnCmfBuds(string model, NoiseMode expected)
    {
        var channel = Device(model, "0206500350", "010500020100", "00");
        var noise = (await OpenAsync(channel)).OfType<INoiseControlFeature>().Single();

        // SYNTHETIC: the push layout with mode 04.
        channel.Emit(Convert.FromHexString("55000103E0030000010400"));

        Assert.Equal(expected, noise.Current.Mode);
    }

    [Fact]
    public void EveryModel_HasACatalogEntryWithItsFeatures_AndTheOtherWayRound()
    {
        var entries = DeviceCatalog.FromDirectory(SoundcoreTests.Devices).Entries.Where(e => e.Driver == NothingDriver.DriverId).ToList();

        Assert.Equal(entries.Select(e => e.DisplayName).Order(), NothingModels.All.Select(m => m.Name).Distinct().Order());
        foreach (var model in NothingModels.All)
        {
            var entry = entries.Single(e => e.DisplayName == model.Name);
            Assert.Equal(model.Verified, entry.Verified);
            Assert.Equal(model.NoiseModes.Count > 0, entry.Features.Contains(FeatureId.NoiseCancelling));
            Assert.Equal(model.Single, entry.Features.Any(f => f.Value == "battery.combined"));
        }
    }

    [Theory]
    [InlineData("Nothing Ear (a)", "nothing.ear-a")]
    [InlineData("Nothing ear (1)", "nothing.ear-1")]
    [InlineData("Ear (2)", "nothing.ear-2")]
    [InlineData("CMF Buds Pro 2", "nothing.cmf-buds-pro-2")]
    [InlineData("CMF Buds 2 Plus", "nothing.cmf-buds-2-plus")]
    public void Names_ResolveToTheirModel(string name, string entry) =>
        Assert.Equal(entry, BuiltInDrivers.CreateRegistry(SoundcoreTests.Devices).Resolve(new DeviceSignals(name)).Entry?.Id);
}
