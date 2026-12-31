// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/Oppzippy/OpenSCQ30 @ b9d2bab0ce94dfd4cfe24ecded80b8c50150f817, tools/soundcore-device-faker/devices/*.toml, Copyright (c) 2023-2026 Kyle Scheuing and contributors, GPL-3.0.
// Ported from https://github.com/Omega-Destroyer/PairFree @ 67877f47ebce79ce2893799384f36ee48eb0e36e, data/soundcore/reports/*.txt, GPL-3.0.
// Changes: only the state bodies, as hex; PairFree's masked serial numbers read as zeros.

using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.Equalizer;
using Samaat.Core.NoiseControl;
using Samaat.Drivers;
using Samaat.Protocols.Soundcore;
using Samaat.Transport;

namespace Samaat.Protocols.Tests;

/// <summary>
/// One state body per model layout. The .toml ones are the states OpenSCQ30 replays for each model, the .txt ones were sent
/// in by owners of the earbuds. None is a Samaat capture.
/// </summary>
public sealed class SoundcoreModelTests
{
    private const int NoPreset = -1;

    /// <summary>Entry, state body, left or combined percent, right, case, EQ preset (null: not offered, -1: custom), noise mode.</summary>
    public static readonly TheoryData<string, string, int, int?, int?, int?, NoiseMode?> States = new()
    {
        // a3004.toml
        { "soundcore.q20i", "040030302E323633303034383930393562653233386230FEFE78787878787878787878003F02FF01FF0131FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF", 80, null, null, -1, NoiseMode.NoiseCancelling },
        // a3005.toml
        { "soundcore.q11i", "070030312E323133303035424142414642324339433138000078787878787878787800FFFFFFFFFFFF01310000000101FFFFFFFFFFFFFF", 80, null, null, 0, null },
        // a3028.toml
        { "soundcore.life-q30", "05000E007896968CA0AA96A000000000000000000000000000000000000000000000000000000030342E33333330323836444338393334343437393800000101010101", 100, null, null, 14, NoiseMode.NoiseCancelling },
        // a3035.toml
        { "soundcore.space-one", "05FF30362E3837333033353730353032383841394446340000787878787878787878001EFF00FFFFFFFFFFFFFFFFFF000000000000FFFFFFFFFFFFFFFFFF00000004040703005000000105000100000031010001000102005A000101000000", 100, null, null, 0, NoiseMode.NoiseCancelling },
        // a3040.toml
        { "soundcore.space-q45", "03FF30322E3334333034303141314132464343454545381100968C6E6E8296A0AA78007A7A7677797A7A7E780004040707005000010005FF0000FF00310000FF000100005A0001010100113201018F8F808A96968F8F3C3C8F8F808A96968F8F3C3C64988CCD008F8F808A96968F8F3C3C000000000000000000007A7A77797A7A797B7200110000000000000000", 60, null, null, null, NoiseMode.NoiseCancelling },
        // a3062.toml
        { "soundcore.space-one-pro", "09FF30332E33373330363244423231324331334539374305005A8CA0A0968C786478001E00017878787878787878780000000000028282828282828282820000000404070301500101000531010000010101005A0000010000000000000000", 100, null, null, 5, NoiseMode.Transparency },
        // a3330.toml
        { "soundcore.c30i", "0101050530342E323730342E323733333330393834373434373966363239302E312E33020761603333F6F631000101000000FEFE838788837C78787878780401010000FFFFFF", 100, 100, 40, null, null },
        // a3388.toml
        { "soundcore.aeroclip", "0001090930312E343930312E343933333838383830453835324532433543B8FD74FC300507666622330F0F31000101010001000078787878787878787878010000FF", 100, 100, 60, 0, null },
        // a3876.toml
        { "soundcore.v20i", "0101050930332E313530332E313533383736424534413936323736433134FFFFFFFFFFFFFEFE787878787878787878787878787878787878787809FFF6F363FFF5FFF001042D0117BBEF3101010200006401000000000000000000000000", 60, 100, null, null, null },
        // a3909.toml
        { "soundcore.liberty-2-pro", "01010505000106000101000C0C0C0F0C0C0C0C0C0C0C0C0C0C0C0C698EA8670201030000", 100, 100, null, 6, null },
        // a3936.toml
        { "soundcore.space-a40", "01010503010130342E313930342E31393339333661343737353833646461396500007878787878787878780078787878787878787800FF00FFFFFFFFFFFFFFFFFF00FFFFFFFFFFFFFFFFFF000000000000FFFFFFFFFFFFFFFFFF00FFFFFFFFFFFFFFFFFF0000000E001100001163116611441149070230000100000008310001010000FFFFFFFFFFFFFFFFFFFFFFFF", 100, 60, 80, 0, NoiseMode.Off },
        // a3944.toml
        { "soundcore.life-p2-mini", "00010505000030322E323730322E323733393434463534443138434142413243000078787878787878787800000000000000000000000E010001000166016601320133FFFFFF360001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFF", 100, 100, null, 0, null },
        // a3945.toml
        { "soundcore.life-note-3s", "00010405000030302E303030302E3030303030303030303030303030303030300000787878787878787878787878787878787878787801660155013301220101010000000000000000000000", 80, 100, null, 0, null },
        // a3947.toml
        { "soundcore.liberty-4-nc", "01010204000030352E383830352E38383339343742363632464443434545453830302E3030FEFE78787878787878787878FFFFFFFFFFFFFFFFFFFF000170758C94968E86833C3C70758C94968E86833C3C686422400070758C94968E86833C3C70758C94968E86833C3C00001211661165113211331144114400210020350050010001010300000000FF0102310100000100000100015001000001010101FF", 40, 80, 40, -1, NoiseMode.NoiseCancelling },
        // a3948.toml
        { "soundcore.a20i", "00010505000032342E353632342E3536333934383139464631444341424132430200A0968278787878787800000000000000000000000E01F601F3016F016201310130FFFFFF610001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFF", 100, 100, null, 2, null },
        // a3949.toml
        { "soundcore.p20i", "00010304000031342E343331342E343333393439423941454337324339433138000078787878787878787800000000000000000000000E010001110122013301550166FFFFFF610001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFF", 60, 80, null, 0, null },
        // a3952.toml
        { "soundcore.liberty-3-pro", "01010404000030342E393630342E393633393532323036363331434345454538000078787878787878787878FFFFFFFFFFFFFFFFFFFF02017896B4B4787878B4000078B4B4B47896B4B4000065568AF4027896B4B4787878B40000B4B4B4B47896B4B400000000121161116111641166115411540041004003003000000101010100040000000001000001003AFFFFFFFFFFFF655689F94609", 80, 80, 80, 0, NoiseMode.NoiseCancelling },
        // a3953.toml
        { "soundcore.liberty-4", "01010505000030332E323330332E323333393533353443363333434345454538000078787878787878780000FFFFFFFFFFFFFFFFFFFFFF003C3C3C3C3C3C3C3C00003C3C3C3C3C3C3C3C000000000000003C3C3C3C3C3C3C3C00003C3C3C3C3C3C3C3C0000000012116611661134113411241124115211530302300000010100000000FFFF0101000500000001020001010100010000000078FF3200FFFF", 100, 100, 100, 0, NoiseMode.Off },
        // a3954.toml
        { "soundcore.liberty-4-pro", "00016364000030332E323930332E32393339353444453737353138413944463430322E353809F49D8A532BBAFEFE78787878787878787878FFFFFFFFFFFFFFFFFFFF000191938B8D7A6F69643C3C91938B8D7A6F69643C3C000000000191938B827A8585723C3C91938B827A8585723C3C00000A66663233FFFF44443302060000FF01FF000000005E016E010000000100015F000001000000006E0100010000FF00001111", 99, 100, 100, -1, NoiseMode.Off },
        // a3955.toml
        { "soundcore.p40i", "00010402000030312E363730312E363733393535393834373434363665666533302E312E3801FEFEB4988C8C7885888E7878FFFFFFFFFFFFFFFFFFFFFF0178787878787878787878787878787878787878780000000002FFFFFFFFFFFFFFFFFF00FFFFFFFFFFFFFFFFFF0000000A11FF636633334433330051000201000100000000FFFF0131010101520201030101FFFFFFFFFFFFFFFFFF19", 80, 40, 20, -1, NoiseMode.NoiseCancelling },
        // a3957.toml
        { "soundcore.liberty-5", "00010808000030332E393030332E39303339353746343944384143323033333430302E303002000078787878787878787878FFFFFFFFFFFFFFFFFFFF0001918273778B938F960000918273778B938F9600000000000000918273778B938F960000918273778B938F96000000000A66663233FFFF4444330050000000000033010100010102005A0000010000FF01000001000100FFFFFF03FFFF", 90, 90, 30, 0, NoiseMode.NoiseCancelling },
        // a3959.toml
        { "soundcore.r50i-nc", "01010009FFFF30312E363430312E363433393539444544363639324442364634FEFE6578A1ABAB98903C7878000000000000000000000AF1F06666F2F34444330055000001FF013101010001000100000000000000000000000000", 0, 90, null, -1, NoiseMode.NoiseCancelling },
        // a3968.toml
        { "soundcore.sport-x20", "00010505000030312E363530312E363533393638623033386532366262653961000000000002FEFE78787878787878787878FFFFFFFFFFFFFFFFFF30010187728C8E9691A6863C3C87728C8E9691A6863C3CFFFFFFFF0097978C8F9791A5863C0097978C8F9791A5863C00000008616630334444370022010000FF3601000100010201FFFFFFFFFFFFFFFFFFFFFFFF", 100, 100, 40, -1, NoiseMode.NoiseCancelling },
        // d1101.toml
        { "soundcore.c50i", "0001090030312E323830312E323831313031463638454544433930393334FEFEA07878787878787878780966F632F3FFFFF1F0310101000100000000000000000000000000", 100, 10, null, null, null },
        // d1202.toml
        { "soundcore.p31i", "01010909000030312E383330312E38333132303233343039433942343033434530312E383303000078787878787878787878FFFFFFFFFFFFFFFFFFFF000078787878787878787878787878787878787878780000000002787878787878787878787878787878787878787800000AFFFF6366FFFF444433005000020000000032010100010102005A0000000000000000000000FFFFFFFFFF", 100, 100, 40, 0, NoiseMode.NoiseCancelling },
        // d1301.toml
        { "soundcore.sleep-a30", "0101090938312E303038312E303031333031303030303030303030303030DFBA70D9BF9030312E30300000000006DD660000FFFFFFFFFFFFFFFF001E0001FFFFFF000000000032110100060000000000000000000001CB313D00000000000202018000000000000004030280000000000000040403800000000000000405048000000000000004010000010800000001010000010100", 100, 100, null, null, null },
        // d1402.toml
        { "soundcore.space-2", "020030322E3539313430323834394434423837303641380100A0828C8CA0A0A08C78001EFF00FFFFFFFFFFFFFFFFFF000000000000FFFFFFFFFFFFFFFFFF000000060407FF0305005FFF00000131000000010101010100005A000001000100000000FFFFFFFFFF", 30, null, null, 1, NoiseMode.NoiseCancelling },
        // PairFree A3029_03.50.txt
        { "soundcore.life-tune", "05000000787878787878787800000000000000000000000000000000000000000000000000010030332E353030303030303030303030303030303030", 100, null, null, 0, NoiseMode.NoiseCancelling },
        // PairFree A3947_04.88.txt
        { "soundcore.liberty-4-nc", "00010504000030342E383830342E38383030303030303030303030303030303030312E32390A0078787878787878787878FFFFFFFFFFFFFFFFFFFF010179757478899293963C3C79757478899293963C3C650C70550279757478899293963C3C79757478899293963C3C11001211661166113211331144114400FF00FF370250000101010200000000FF0104640100000100000100005A01010101020101FF", 100, 80, 80, 10, NoiseMode.Off },
        // PairFree A3959_01.65.txt
        { "soundcore.p30i", "00010706FFFF30312E363530312E303030303030303030303030303030303030FEFEB4647D82879687967878000000000000000000000AFFFF636FFFFF4444350251000100FF003101000001020100000000000000000000000000", 70, 60, null, -1, NoiseMode.Off },
    };

    private static async Task<(IReadOnlyList<IFeature> Features, FakeRfcommChannel Channel)> OpenAsync(string entry, byte[] body, bool allowWrites = false, FakeTimeProvider? time = null)
    {
        var channel = new FakeRfcommChannel();
        channel.Emit(SoundcoreVectors.Inbound(1, 1, body));
        var transports = new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(channel));
        var context = new DriverContext(
            new DeviceSignals("Soundcore"),
            new CatalogEntry(entry, "Soundcore", "Soundcore", SoundcoreDriver.DriverId, new DeviceMatch(), false, [], new HashSet<FeatureId>()),
            transports,
            time ?? new FakeTimeProvider());
        return (await new SoundcoreDriver(allowWrites).OpenAsync(context), channel);
    }

    [Theory]
    [MemberData(nameof(States))]
    public async Task ARecordedState_GivesWhatItsBytesSay(string entry, string body, int first, int? right, int? caseLevel, int? preset, NoiseMode? mode)
    {
        var (features, channel) = await OpenAsync(entry, Convert.FromHexString(body));

        var battery = Assert.Single(features.OfType<IBatteryFeature>());
        var firstComponent = right is null ? BatteryComponent.Combined : BatteryComponent.Left;
        Assert.Equal(first, battery.Current.Get(firstComponent)?.Percent);
        Assert.Equal(right, battery.Current.Get(BatteryComponent.Right)?.Percent);
        Assert.Equal(caseLevel, battery.Current.Get(BatteryComponent.Case)?.Percent);
        Assert.Equal(battery.Components.Order(), battery.Current.Readings.Select(r => r.Component).Order());
        Assert.Equal(mode, features.OfType<INoiseControlFeature>().SingleOrDefault()?.Current.Mode);
        var eq = features.OfType<IEqualizerFeature>().SingleOrDefault();
        Assert.Equal(preset is not null, eq is not null);
        Assert.Equal(preset is NoPreset ? null : preset, eq?.CurrentPresetId);
        Assert.All(channel.Written, f => Assert.Equal(SoundcoreVectors.RequestState, f));
    }

    [Theory]
    [MemberData(nameof(States))]
    public void ACutShortState_GivesNothing(string entry, string body, int first, int? right, int? caseLevel, int? preset, NoiseMode? mode)
    {
        _ = (first, right, caseLevel, preset, mode);
        Assert.True(SoundcoreModels.TryGet(entry, out var model));
        var bytes = Convert.FromHexString(body);

        for (var length = 0; length < model.MinStateLength; length++)
        {
            Assert.Null(SoundcoreState.TryParse(model, new SoundcoreMessage(1, 1, bytes[..length])));
        }
    }

    /// <summary>
    /// The mode, and the whole group the source sends for it from that model's recorded state. Those marked * are
    /// upstream's own test frames; the rest follow its rules for the model (same bytes back, with the mode in byte 0).
    /// </summary>
    [Theory]
    [InlineData("soundcore.space-q45", NoiseMode.Off, "02 50 00 01 00 05")] // *
    [InlineData("soundcore.liberty-4-nc", NoiseMode.Off, "02 50 01 00 01 01 03")] // *
    [InlineData("soundcore.space-2", NoiseMode.Transparency, "01 5F FF 00 00 01")] // *
    [InlineData("soundcore.q20i", NoiseMode.Transparency, "01 3F 02 FF")]
    [InlineData("soundcore.life-q30", NoiseMode.Transparency, "01 00 00 00")]
    [InlineData("soundcore.life-tune", NoiseMode.Off, "02 00 01 00")]
    [InlineData("soundcore.space-one", NoiseMode.Transparency, "01 50 01 00 01 05")] // the mode again in byte 2
    [InlineData("soundcore.space-one-pro", NoiseMode.NoiseCancelling, "00 50 01 01 00 05")]
    [InlineData("soundcore.space-a40", NoiseMode.NoiseCancelling, "00 30 00 01 00 00")]
    [InlineData("soundcore.liberty-3-pro", NoiseMode.Transparency, "01 30 00 00 01 01")]
    [InlineData("soundcore.liberty-4-pro", NoiseMode.NoiseCancelling, "00 05 00 00")] // one scale: 5 is the lightest noise cancelling
    [InlineData("soundcore.liberty-4-pro", NoiseMode.Transparency, "01 07 00 00")] // and 7 the lightest transparency
    [InlineData("soundcore.liberty-5", NoiseMode.Transparency, "01 50 00 00 00 00 00")]
    [InlineData("soundcore.p30i", NoiseMode.NoiseCancelling, "00 51 00 01 00 FF 00")]
    [InlineData("soundcore.r50i-nc", NoiseMode.Transparency, "01 55 01 00 01 FF 01")] // the mode again in byte 2
    [InlineData("soundcore.p31i", NoiseMode.Transparency, "01 50 00 02 00 00 00 00")]
    [InlineData("soundcore.p40i", NoiseMode.Off, "02 51 00 02 01 00 01")]
    [InlineData("soundcore.sport-x20", NoiseMode.Transparency, "01 22 01 00 00 FF")]
    public async Task AChange_SendsTheModelsWholeGroup_AndReadsTheStateBack(string entry, NoiseMode mode, string group)
    {
        Assert.True(SoundcoreModels.TryGet(entry, out var model));
        var state = Convert.FromHexString((string)States.First(s => (string)s[0] == entry)[1]);
        var time = new FakeTimeProvider();
        var (features, channel) = await OpenAsync(entry, state, allowWrites: true, time);
        var noise = Assert.Single(features.OfType<INoiseControlFeature>());
        Assert.Equal(CapabilityAccess.ReadWrite, noise.Access);
        byte[]? sent = null;
        channel.Respond = frame =>
        {
            if (frame.AsSpan().SequenceEqual(SoundcoreVectors.RequestState))
            {
                return [SoundcoreVectors.Inbound(1, 1, state)];
            }

            Assert.Equal([0x06, 0x81], frame[5..7]);
            sent = frame[9..^1];
            sent.CopyTo(state, model.SoundModesOffset!.Value);
            return [SoundcoreVectors.Inbound(6, 0x81)];
        };

        var result = await SwitchAsync(noise, mode, time);

        Assert.Equal(CommandResult.Confirmed, result);
        Assert.Equal(group.Replace(" ", ""), Convert.ToHexString(sent!));
        Assert.Equal(mode, noise.Current.Mode);
    }

    [Fact]
    public async Task Liberty4_IsReadOnly_AndNothingIsSent()
    {
        var (features, channel) = await OpenAsync("soundcore.liberty-4", Convert.FromHexString((string)States.Single(s => (string)s[0] == "soundcore.liberty-4")[1]), allowWrites: true);
        var noise = Assert.Single(features.OfType<INoiseControlFeature>());

        Assert.Equal(CapabilityAccess.ReadOnly, noise.Access);
        Assert.Equal(CommandStatus.Unsupported, (await noise.SetModeAsync(NoiseMode.Transparency)).Status);
        Assert.All(channel.Written, f => Assert.Equal(SoundcoreVectors.RequestState, f));
    }

    private static async Task<CommandResult> SwitchAsync(INoiseControlFeature noise, NoiseMode mode, FakeTimeProvider time)
    {
        var change = noise.SetModeAsync(mode);
        for (var i = 0; i < 200 && !change.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(1);
        }

        return await change;
    }

    [Fact]
    public async Task Liberty4Pro_InAirplaneMode_OffersNoNoiseModeInsteadOfOff()
    {
        // SYNTHETIC: the recorded state with its mode byte (125) set to 3, airplane.
        var body = Convert.FromHexString((string)States.Single(s => (string)s[0] == "soundcore.liberty-4-pro")[1]);
        body[125] = 3;

        var (features, _) = await OpenAsync("soundcore.liberty-4-pro", body);

        Assert.Empty(features.OfType<INoiseControlFeature>());
        Assert.Single(features.OfType<IBatteryFeature>());
    }

    [Fact]
    public async Task AnUnknownCaseLevel_ShowsNoPercent()
    {
        // SYNTHETIC: the recorded state with its case byte (124) set to 0xFF.
        var body = Convert.FromHexString((string)States.Single(s => (string)s[0] == "soundcore.space-a40")[1]);
        body[124] = 0xFF;

        var (features, _) = await OpenAsync("soundcore.space-a40", body);

        Assert.Null(features.OfType<IBatteryFeature>().Single().Current.Get(BatteryComponent.Case)!.Percent);
    }

    [Fact]
    public async Task Refresh_AsksForTheStateAgain_OnlyWhereTheCaseNeedsIt()
    {
        foreach (var state in States)
        {
            var (features, channel) = await OpenAsync((string)state[0], Convert.FromHexString((string)state[1]));
            var before = channel.Written.Count;

            await features.OfType<IBatteryFeature>().Single().RefreshAsync();

            Assert.Equal(before + (state[4] is null ? 0 : 1), channel.Written.Count);
            Assert.All(channel.Written, f => Assert.Equal(SoundcoreVectors.RequestState, f));
        }
    }

    [Theory]
    [InlineData("soundcore Liberty 4", "soundcore.liberty-4")]
    [InlineData("soundcore Liberty 4 NC", "soundcore.liberty-4-nc")]
    [InlineData("soundcore Liberty 4 Pro", "soundcore.liberty-4-pro")]
    [InlineData("Soundcore Liberty 2 Pro", "soundcore.liberty-2-pro")]
    [InlineData("Soundcore Liberty 2 Pro+", "soundcore.liberty-2-pro-plus")]
    [InlineData("Soundcore Space One", "soundcore.space-one")]
    [InlineData("Soundcore Space One Pro", "soundcore.space-one-pro")]
    [InlineData("soundcore R50i", "soundcore.r50i")]
    [InlineData("soundcore R50i NC", "soundcore.r50i-nc")]
    [InlineData("Soundcore Life Note 3", "soundcore.life-note-3")]
    [InlineData("Soundcore Life Note 3S", "soundcore.life-note-3s")]
    [InlineData("Soundcore Q30", "soundcore.life-q30")]
    [InlineData("soundcore P20i", "soundcore.p20i")]
    public void SimilarNames_ResolveToTheirOwnModel(string name, string entry) =>
        Assert.Equal(entry, BuiltInDrivers.CreateRegistry(SoundcoreTests.Devices).Resolve(new DeviceSignals(name)).Entry?.Id);

    [Theory]
    [InlineData("P20i")]
    [InlineData("Soundcore Liberty 4 Max")]
    [InlineData("Soundcore Life P3i")]
    [InlineData("My Space One Plus")]
    public void ANameThatIsOnlySimilar_IsNotGivenAnotherModelsLayout(string name) =>
        Assert.NotEqual(SoundcoreDriver.DriverId, BuiltInDrivers.CreateRegistry(SoundcoreTests.Devices).Resolve(new DeviceSignals(name)).Driver?.Id);
}
