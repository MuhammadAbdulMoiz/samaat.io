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
/// The brands behind <see cref="SerialDriver{TMessage}"/>. Unless a test says SYNTHETIC, the earbuds' answers are what
/// real ones sent, recorded by the project named beside them (GPL-3.0 or MIT, listed in THIRD_PARTY_NOTICES.md); none
/// are Samaat's own captures. "PairFree" is https://github.com/Omega-Destroyer/PairFree @ 67877f47, data/*/reports.
/// </summary>
public sealed class SerialTests
{
    private static readonly string Devices = Path.Combine(RepoRoot(), "devices");

    private static byte[] Hex(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Samaat.slnx")))
        {
            dir = dir.Parent;
        }

        return dir!.FullName;
    }

    private sealed record Opened(IReadOnlyList<IFeature> Features, FakeRfcommChannel Channel, FakeRfcommTransports Transports, FakeTimeProvider Time)
    {
        public IBatteryFeature Battery => Assert.Single(Features.OfType<IBatteryFeature>());

        public INoiseControlFeature Noise => Assert.Single(Features.OfType<INoiseControlFeature>());

        public IReadOnlyList<string> Asked => Channel.Written.Select(Convert.ToHexString).ToList();

        public int? Percent(BatteryComponent part) => Battery.Current.Get(part)?.Percent;
    }

    private static async Task Drive(Task task, FakeTimeProvider time)
    {
        for (var i = 0; i < 300 && !task.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(1);
        }

        await task;
    }

    /// <summary>Opens the entry's driver on earbuds that answer each question in <paramref name="script"/> with the frames beside it, separated by "|".</summary>
    private static async Task<Opened> OpenAsync(string entry, Dictionary<string, string> script, Guid? only = null)
    {
        var answers = script.ToDictionary(p => p.Key.Replace(" ", ""), p => p.Value.Split('|').Select(Hex).ToArray());
        var channel = new FakeRfcommChannel { Respond = frame => answers.TryGetValue(Convert.ToHexString(frame), out var frames) ? frames : [] };
        var transports = new FakeRfcommTransports((service, _) => Task.FromResult<IRfcommChannel?>(only is null || only == service ? channel : null));
        var time = new FakeTimeProvider();
        var catalog = DeviceCatalog.FromDirectory(Devices).Entries.Single(e => e.Id == entry);
        var driver = BuiltInDrivers.Create().Single(d => d.Id == catalog.Driver);
        var opening = driver.OpenAsync(new DriverContext(new DeviceSignals("x"), catalog, transports, time));
        await Drive(opening, time);
        return new Opened(await opening, channel, transports, time);
    }

    private static readonly BatteryComponent[] BudsAndCase = [BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case];

    // ---- Sennheiser ----

    // MOMENTUM 4, firmware 3.37.3 (momentum-control, tests/CapturedPackets): 100 %, not charging, noise cancelling on.
    private static Dictionary<string, string> Momentum4 => new()
    {
        ["FF 03 00 00 04 95 06 03"] = "FF 03 00 01 04 95 07 03 64",
        ["FF 03 00 00 04 95 06 02"] = "FF 03 00 02 04 95 07 02 00 00",
        ["FF 03 00 00 04 95 1A 05"] = "FF 03 00 01 04 95 1B 05 01",
        ["FF 03 00 00 04 95 18 05"] = "FF 03 00 01 04 95 19 05 00",
        ["FF 03 00 01 04 95 00 07 0C"] = "FF 03 00 00 04 95 01 07",
    };

    [Fact]
    public async Task Momentum4_ReadsTheBatteryAndTheNoiseMode()
    {
        var opened = await OpenAsync("sennheiser.momentum-4", Momentum4);

        Assert.Equal([BatteryComponent.Combined], opened.Battery.Components);
        Assert.Equal(100, opened.Percent(BatteryComponent.Combined));
        Assert.Equal(ChargingState.NotCharging, opened.Battery.Current.Get(BatteryComponent.Combined)!.Charging);
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
        Assert.Equal(Guid.Parse("a2129ff3-081b-4c45-8afe-469d9c4842ec"), Assert.Single(opened.Transports.Opened));
    }

    [Fact]
    public async Task Momentum4_FollowsWhatTheHeadphonesAnnounce()
    {
        var opened = await OpenAsync("sennheiser.momentum-4", Momentum4);

        // Recorded: charging started, then transparent hearing on, then noise cancelling off, which wins.
        opened.Channel.Emit(Hex("FF 03 00 01 04 95 06 82 01"));
        Assert.Equal(ChargingState.Charging, opened.Battery.Current.Get(BatteryComponent.Combined)!.Charging);
        opened.Channel.Emit(Hex("FF 03 00 01 04 95 18 85 01"));
        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);
        opened.Channel.Emit(Hex("FF 03 00 01 04 95 1A 85 00"));
        Assert.Equal(NoiseMode.Off, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task MomentumTrueWireless4_ReadsBothBudsAndTheCase()
    {
        // SYNTHETIC: the layout is BudsLink's (one level per part); no recording of these earbuds is public.
        var opened = await OpenAsync("sennheiser.momentum-true-wireless-4", new()
        {
            ["FF 03 00 00 04 95 06 03"] = "FF 03 00 03 04 95 07 03 50 4B 00",
            ["FF 03 00 00 04 95 06 02"] = "FF 03 00 03 04 95 07 02 00 01 00",
        });

        Assert.Equal(BudsAndCase, opened.Battery.Components.Order());
        Assert.Equal(80, opened.Percent(BatteryComponent.Left));
        Assert.Equal(ChargingState.Charging, opened.Battery.Current.Get(BatteryComponent.Right)!.Charging);
        Assert.Null(opened.Percent(BatteryComponent.Case));
        Assert.Empty(opened.Features.OfType<INoiseControlFeature>());
    }

    // ---- EarFun ----

    [Fact]
    public async Task EarFunAirPro4Plus_ReadsWhatItsEarbudsSent()
    {
        // Earlink's recording (firmware TW700_20260805_v1.3.7) holds the left bud, the case and the noise mode.
        var opened = await OpenAsync("earfun.air-pro-4-plus", new()
        {
            ["FF 04 00 00 00 0A 03 06"] = "FF 03 00 02 00 0A 83 06 00 64",
            ["FF 04 00 00 00 0A 03 17"] = "FF 03 00 02 00 0A 83 17 00 46",
            ["FF 04 00 00 00 0A 03 15"] = "FF 03 00 02 00 0A 83 15 00 01",
        });

        Assert.Equal(100, opened.Percent(BatteryComponent.Left));
        Assert.Equal(70, opened.Percent(BatteryComponent.Case));
        Assert.DoesNotContain(BatteryComponent.Right, opened.Battery.Components);
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task EarFunAirS_IsNotAskedForACase()
    {
        var opened = await OpenAsync("earfun.air-s", new() { ["FF 04 00 00 00 0A 03 06"] = "FF 03 00 02 00 0A 83 06 00 5A", ["FF 04 00 00 00 0A 03 07"] = "FF 03 00 02 00 0A 83 07 00 64" });

        Assert.DoesNotContain("FF0400000 00A0317".Replace(" ", ""), opened.Asked);
        Assert.Equal(90, opened.Percent(BatteryComponent.Left));
    }

    [Fact]
    public async Task EarFunTunePro_ReadsItsOwnProtocol()
    {
        // The noise answer is recorded in earfun-tune-pro (preset "ANC 1"); the battery answer is SYNTHETIC, 40 %.
        var opened = await OpenAsync("earfun.tune-pro", new() { ["EF 10 14 00 00 FE"] = "EF 10 14 01 28 29 FE", ["EF 20 80 00 00 FE"] = "EF 20 80 01 05 06 FE" });

        Assert.Equal(40, opened.Percent(BatteryComponent.Combined));
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task EarFunAirPro4i_ReadsBothBudsAndTheCase()
    {
        // SYNTHETIC frames with EarFun Panel's layout; FF means the part isn't reporting.
        var opened = await OpenAsync("earfun.air-pro-4i", new()
        {
            ["EF 10 14 00 00 FE"] = "EF 10 14 02 64 FF 65 FE",
            ["EF 10 18 00 00 FE"] = "EF 10 18 01 50 51 FE",
            ["EF 20 80 00 00 FE"] = "EF 20 80 01 02 03 FE",
        });

        Assert.Equal(100, opened.Percent(BatteryComponent.Left));
        Assert.Equal(BudStatus.Disconnected, opened.Battery.Current.Get(BatteryComponent.Right)!.Status);
        Assert.Equal(80, opened.Percent(BatteryComponent.Case));
        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);
    }

    // ---- SOUNDPEATS ----

    [Theory]
    [InlineData("soundpeats.air4-pro", "5D", "5E", null, "01", 93, 94, null, NoiseMode.NoiseCancelling)]
    [InlineData("soundpeats.t3-pro", "50", "FF", "19", "00", 80, null, 25, NoiseMode.Off)]
    [InlineData("soundpeats.aura-nebula", "64", "64", "4E", "02", 100, 100, 78, NoiseMode.Transparency)]
    [InlineData("soundpeats.c30", "64", "64", "64", "00", 100, 100, 100, NoiseMode.Off)]
    [InlineData("soundpeats.h3", "64", "64", "2F", "00", 100, 100, 47, NoiseMode.Off)]
    [InlineData("soundpeats.pop-clip2", "64", "64", "E4", null, 100, 100, 100, null)]
    [InlineData("soundpeats.clip1", "64", "64", "50", null, 100, 100, 80, null)]
    [InlineData("soundpeats.truefree-clip-c10", "64", "64", "60", null, 100, 100, 96, null)]
    public async Task Soundpeats_ReadsWhatOwnersEarbudsAnswered(string entry, string left, string right, string? box, string? mode, int? leftPercent, int? rightPercent, int? casePercent, NoiseMode? expected)
    {
        // PairFree's device reports, one per model.
        var script = new Dictionary<string, string>
        {
            ["FF 04 00 00 00 0A 03 06"] = $"FF 04 00 02 00 0A 83 06 00 {left}",
            ["FF 04 00 00 00 0A 03 07"] = $"FF 04 00 02 00 0A 83 07 00 {right}",
        };
        if (box is not null)
        {
            script["FF 04 00 00 00 0A 03 23"] = $"FF 04 00 02 00 0A 83 23 00 {box}";
        }

        if (mode is not null)
        {
            script["FF 04 00 00 00 0A 03 10"] = $"FF 04 00 02 00 0A 83 10 00 {mode}";
        }

        var opened = await OpenAsync(entry, script);

        Assert.Equal((leftPercent, rightPercent, casePercent), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
        Assert.Equal(expected, opened.Features.OfType<INoiseControlFeature>().SingleOrDefault()?.Current.Mode);
    }

    [Fact]
    public async Task Soundpeats_FollowsAModeChangedOnTheEarbuds()
    {
        // The T3 Pro's recorded answers (peats, proto_test.go).
        var opened = await OpenAsync("soundpeats.t3-pro", new() { ["FF 04 00 00 00 0A 03 06"] = "FF 04 00 02 00 0A 83 06 00 64", ["FF 04 00 00 00 0A 03 10"] = "FF 04 00 02 00 0A 83 10 00 02" });
        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);

        opened.Channel.Emit(Hex("FF 04 00 02 00 0A 83 10 00 01"));

        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    // ---- MOONDROP ----

    [Fact]
    public async Task MoondropSpaceTravel2_ReadsItsOwnersReport()
    {
        // PairFree, SpaceTravel2_1.6.0.txt: 50 % on both sides, noise cancelling.
        var opened = await OpenAsync("moondrop.space-travel-2", new()
        {
            ["FF 01 00 00 00 0A 03 00"] = "FF 04 00 04 00 0A 83 00 00 04 03 01",
            ["FF 04 00 02 00 1D 1A 01 01 02"] = "FF 04 00 04 00 1D 1B 01 01 32 02 32",
            ["FF 04 00 00 00 1D 10 03"] = "FF 04 00 04 00 1D 11 03 01 01 00 00",
        });

        Assert.Equal((50, 50), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right)));
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task MoondropPill_HasNoNoiseMode()
    {
        // PairFree, PILL_1.6.0.txt.
        var opened = await OpenAsync("moondrop.pill", new() { ["FF 04 00 02 00 1D 1A 01 01 02"] = "FF 04 00 04 00 1D 1B 01 01 64 02 64" });

        Assert.Single(opened.Features);
        Assert.Equal(100, opened.Percent(BatteryComponent.Right));
        Assert.DoesNotContain("FF040000001D1003", opened.Asked);
    }

    [Fact]
    public async Task MoondropEdge_ReportsOneLevel()
    {
        // moondrop-control's notes on a real EDGE: 00 64, and mode 00 with three more bytes.
        var opened = await OpenAsync("moondrop.edge", new() { ["FF 04 00 01 00 1D 1A 01 00"] = "FF 04 00 02 00 1D 1B 01 00 64", ["FF 04 00 00 00 1D 10 03"] = "FF 04 00 04 00 1D 11 03 00 01 00 00" });

        Assert.Equal([BatteryComponent.Combined], opened.Battery.Components);
        Assert.Equal(100, opened.Percent(BatteryComponent.Combined));
        Assert.Equal(NoiseMode.Off, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task MoondropPudding_KnowsAdaptive_AndACaseThatIsAway()
    {
        // SYNTHETIC frames with the layout moondrop-gaia-protocol recorded; FF means the case can't be read.
        var opened = await OpenAsync("moondrop.pudding", new() { ["FF 04 00 03 00 1D 1A 01 01 02 03"] = "FF 04 00 06 00 1D 1B 01 01 5A 02 50 03 FF", ["FF 04 00 00 00 1D 40 03"] = "FF 04 00 01 00 1D 41 03 01" });

        Assert.Equal(NoiseMode.Adaptive, opened.Noise.Current.Mode);
        Assert.Null(opened.Percent(BatteryComponent.Case));
        opened.Channel.Emit(Hex("FF 04 00 01 00 1D 40 81 04"));
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    // ---- Cambridge Audio, Edifier, 1MORE ----

    [Fact]
    public async Task MelomaniaA100_ReadsBatteryAndNoise()
    {
        // SYNTHETIC frames with BudsLink's layout.
        var opened = await OpenAsync("cambridge-audio.melomania-a100", new() { ["FF 04 00 03 00 1D 1A 01 03 01 02"] = "FF 04 00 06 00 1D 1B 01 03 41 01 5F 02 60", ["FF 04 00 00 0B 9E 00 0D"] = "FF 04 00 01 0B 9E 01 0D 02" });

        Assert.Equal((95, 96, 65), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task EdifierX5Pro_ReadsBatteryAndNoise()
    {
        // The payloads are the ones BudsLink's author saw on an X5 Pro (03 3b 3c 00 03 11 and 17 01), masked with A5.
        static string Frame(byte command, params byte[] payload)
        {
            byte[] body = [0xBB, 0xEC, command, 0x00, (byte)payload.Length, .. payload.Select(b => (byte)(b ^ 0xA5))];
            return Convert.ToHexString([.. body, EdifierFrame.Sum(body)]);
        }

        var opened = await OpenAsync("edifier.x5-pro", new() { ["AA EC F2 00 00 88"] = Frame(0xF2, 0x03, 0x3B, 0x3C, 0x00, 0x03, 0x11), ["AA EC CC 00 00 62"] = Frame(0xCC, 0x17, 0x01) });

        Assert.Equal((59, 60, null), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    [Theory]
    [InlineData("1more.sonoflow")]
    [InlineData("1more.sonoflow-s")]
    public async Task SonoFlow_ReadsWhatTheHeadphonesSent(string entry)
    {
        // 1MAS, FrameTests.swift: 60 %, noise cancelling. Buds Tray read the same 60 % from a SonoFlow S, at the same place.
        var opened = await OpenAsync(entry, new() { ["11 01 00 4E 00 00 00 01 5F"] = "01 01 00 4E 00 0A 00 1C 58 00 01 03 00 3C 00 00 00 00 00", ["11 01 00 5F 00 00 00 02 4D"] = "01 01 00 5F 00 01 00 0C 52 01" });

        Assert.Equal(60, opened.Percent(BatteryComponent.Combined));
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task PerlPro_ReadsWhatItSent()
    {
        // PairFree, perl_pro_450215.txt and test_vectors.json: 75 and 70 %, and a case that can't be read.
        var opened = await OpenAsync("denon.perl-pro", new() { ["FF 04 02 00 03 00 1D 1A 01 01 02 03"] = "FF 03 00 06 00 1D 1B 01 01 4B 02 46 03 FF" });

        Assert.Equal((75, 70, null), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
    }

    // ---- Baseus (baseus-desktop's recordings) ----

    [Fact]
    public async Task BowieMc1_ReadsBothSidesAndTheCase()
    {
        var opened = await OpenAsync("baseus.bowie-mc1", new() { ["BA 02"] = "AA 02 64 00 64 01", ["BA 01"] = "AA 27 64 00|AA 30 00|AA 19 01 21 15 21 15" });

        Assert.Equal((100, 100, 100), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
        Assert.Single(opened.Features);
    }

    [Fact]
    public async Task Bp1Ultra_ReadsBatteryAndNoise()
    {
        var opened = await OpenAsync("baseus.bass-bp1-ultra", new()
        {
            ["78 9C 00 0A 02 01 01 02 A8 52"] = "78 9C 00 0E 02 01 05 02 64 00 64 01 2C 56",
            ["78 9C 00 0A 02 01 01 FF 29 93"] = "78 9C 00 0C 02 01 03 27 64 00 6D 60",
            ["78 9C 00 0A 02 01 01 33 7C 93"] = "78 9C 00 0E 02 01 05 33 00 05 01 05 4A 0E",
        });

        Assert.Equal((100, 100, 100), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
        Assert.Equal(NoiseMode.Off, opened.Noise.Current.Mode);
    }

    // ---- oraimo ----

    // A real FreePods 4's items (omarchy-oraimo-freepods, tests/test_protocol.py): 50, 30 and 73 %, transparency.
    private static Dictionary<string, string> FreePods => new()
    {
        ["00 27 01 00 02 FF 00"] = "00 27 02 00 03 FF 01 40",
        ["01 27 01 00 02 01 00"] = "01 27 02 00 05 01 03 32 1E 49",
        ["02 27 01 00 02 0C 00"] = "02 27 02 00 03 0C 01 02",
    };

    [Fact]
    public async Task FreePods4_ReadsBatteryAndNoise_AndFollowsTheTouchControls()
    {
        var opened = await OpenAsync("oraimo.freepods-4", FreePods);

        Assert.Equal((50, 30, 73), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);

        // Recorded: what they announce when a tap switches to noise cancelling.
        opened.Channel.Emit(Hex("05 28 03 00 03 0C 01 01"));
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task FreePods4_ChargingBudAndMissingCase()
    {
        // The same project's test: 64 % and charging, and 7F for a part that isn't reporting.
        var opened = await OpenAsync("oraimo.freepods-4", new() { ["01 27 01 00 02 01 00"] = "01 27 02 00 05 01 03 C0 7F 7F" });

        Assert.Equal(ChargingState.Charging, opened.Battery.Current.Get(BatteryComponent.Left)!.Charging);
        Assert.Equal((64, null, null), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
    }

    [Fact]
    public void AbMate_JoinsFragments_AndDropsOneOutOfOrder()
    {
        // The same project's parser tests.
        Assert.Equal("abcde"u8.ToArray(), Assert.Single(new AbMateReader().Feed([0, 0x27, 2, 0x10, 3, .. "abc"u8, 1, 0x27, 2, 0x11, 2, .. "de"u8])).Payload);
        Assert.Empty(new AbMateReader().Feed([1, 0x27, 2, 0x11, 2, .. "de"u8]));
    }

    // ---- Airoha ----

    // boAt Nirvana Lucid (BoatBar, docs/PROTOCOL.md): it won't say which side leads, and passes the other bud's level on.
    private static Dictionary<string, string> Lucid => new()
    {
        ["05 5A 02 00 D4 0C"] = "05 5B 03 00 D4 0C FF",
        ["05 5A 03 00 D6 0C 00"] = "05 5B 03 00 D6 0C 00|05 5D 05 00 D6 0C 00 00 58",
        ["05 5A 03 00 D6 0C 01"] = "05 5B 03 00 D6 0C FF",
        ["05 5A 02 00 00 0D"] = "05 5B 08 00 00 0D 00 00 05 0C 03 05",
        ["05 5A 0B 00 01 0D 05 0C 05 5A 03 00 D6 0C 00"] = "05 5B 03 00 01 0D 00|05 5D 0B 00 01 0D 05 0C 05 5B 03 00 D6 0C 00|05 5D 0D 00 01 0D 05 0C 05 5D 05 00 D6 0C 00 00 60",
        ["05 5A 04 00 01 09 05 00"] = "05 5B 08 00 01 09 05 00 00 03 00 00",
    };

    [Fact]
    public async Task NirvanaLucid_ShowsTheLowerBud_BecauseItNeverSaysWhichSideLeads()
    {
        var opened = await OpenAsync("boat.nirvana-lucid", Lucid);

        Assert.Equal([BatteryComponent.Combined], opened.Battery.Components);
        Assert.Equal(88, opened.Percent(BatteryComponent.Combined));
        Assert.Equal(NoiseMode.NoiseCancelling, opened.Noise.Current.Mode);
    }

    [Fact]
    public async Task NirvanaLucid_AsksAgainOnRefresh_WithTheOtherBudsNewNumber()
    {
        var script = Lucid;
        var opened = await OpenAsync("boat.nirvana-lucid", script);
        opened.Channel.Respond = frame => Convert.ToHexString(frame) switch
        {
            "055A0200000D" => [Hex("05 5B 08 00 00 0D 00 00 05 07 03 05")],
            "055A0B00010D0507055A0300D60C00" => [Hex("05 5D 0D 00 01 0D 05 07 05 5D 05 00 D6 0C 00 00 1E")],
            var asked => script.TryGetValue(string.Join(' ', asked.Chunk(2).Select(c => new string(c))), out var known) ? known.Split('|').Select(Hex).ToArray() : [],
        };

        await Drive(opened.Battery.RefreshAsync(), opened.Time);

        Assert.Equal(30, opened.Percent(BatteryComponent.Combined));
    }

    [Theory]
    [InlineData("00", 80, 70)]
    [InlineData("01", 70, 80)]
    public async Task Az100_PutsEachLevelOnItsSide(string side, int left, int right)
    {
        // The frames of technics-az100's self test, which follow its recording of a real AZ100E.
        var opened = await OpenAsync("technics.eah-az100", new()
        {
            ["05 5A 02 00 D4 0C"] = $"05 5B 04 00 D4 0C 00 {side}",
            ["05 5A 03 00 D6 0C 00"] = "05 5B 03 00 D6 0C 00|05 5D 05 00 D6 0C 00 00 50",
            ["05 5A 03 00 D6 0C 01"] = "05 5B 03 00 D6 0C 00|05 5D 05 00 D6 0C 00 01 46",
            ["05 5A 02 00 40 00"] = "05 5B 04 00 40 00 00 5A",
            ["05 5A 02 00 0A 00"] = "05 5B 06 00 0A 00 00 02 64 64",
        });

        Assert.Equal((left, right, 90), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
        Assert.Equal(NoiseMode.Transparency, opened.Noise.Current.Mode);
        Assert.DoesNotContain("055A0200000D", opened.Asked);
    }

    [Fact]
    public async Task Az100_ABudThatStopsAnsweringIsGone()
    {
        var opened = await OpenAsync("technics.eah-az100", new()
        {
            ["05 5A 02 00 D4 0C"] = "05 5B 04 00 D4 0C 00 00",
            ["05 5A 03 00 D6 0C 00"] = "05 5D 05 00 D6 0C 00 00 50",
            ["05 5A 03 00 D6 0C 01"] = "05 5D 05 00 D6 0C 00 01 46",
        });
        Assert.Equal(70, opened.Percent(BatteryComponent.Right));
        opened.Channel.Respond = frame => frame is [.., 0xD6, 0x0C, 0x01] ? [Hex("05 5B 03 00 D6 0C 01")] : [];

        await Drive(opened.Battery.RefreshAsync(), opened.Time);

        Assert.Equal(BudStatus.Disconnected, opened.Battery.Current.Get(BatteryComponent.Right)!.Status);
        Assert.Equal(80, opened.Percent(BatteryComponent.Left));
    }

    [Fact]
    public async Task LiveBuds3_ReadsBothBudsAndTheCase()
    {
        // PairFree, 20F1_v8.1.5.txt: the answers' payloads as reported, in RACE frames.
        var opened = await OpenAsync("jbl.live-buds-3", new()
        {
            ["05 5A 02 00 D4 0C"] = "05 5B 04 00 D4 0C 00 00",
            ["05 5A 03 00 D6 0C 00"] = "05 5B 03 00 D6 0C 00|05 5D 05 00 D6 0C 00 00 64",
            ["05 5A 03 00 D6 0C 01"] = "05 5B 03 00 D6 0C 00|05 5D 05 00 D6 0C 00 01 64",
            ["05 5A 02 00 0B 00"] = "05 5B 04 00 0B 00 00 05",
        });

        Assert.Equal((100, 100, 5), (opened.Percent(BatteryComponent.Left), opened.Percent(BatteryComponent.Right), opened.Percent(BatteryComponent.Case)));
        Assert.Single(opened.Features);
    }

    [Fact]
    public async Task AnyEarbudsWithAirohasService_GetTheBattery()
    {
        var signals = new DeviceSignals("Some earbuds", ServiceUuids: new HashSet<Guid> { RaceDriver.Service });
        var resolution = BuiltInDrivers.CreateRegistry(Devices).Resolve(signals);

        Assert.Equal("generic.race", resolution.Entry?.Id);
        Assert.Equal(RaceDriver.DriverId, resolution.Driver?.Id);

        var opened = await OpenAsync("generic.race", Lucid);
        Assert.Equal(88, opened.Percent(BatteryComponent.Combined));
        Assert.Single(opened.Features);
    }

    [Fact]
    public void FastPairComesBeforeAiroha_WhenEarbudsHaveBoth()
    {
        var signals = new DeviceSignals("Some earbuds", ServiceUuids: new HashSet<Guid> { RaceDriver.Service, Guid.Parse("df21fe2c-2515-4fdb-8886-f12c4d67927c") });

        Assert.Equal("generic.fast-pair", BuiltInDrivers.CreateRegistry(Devices).Resolve(signals).Entry?.Id);
    }

    // ---- every brand ----

    public static TheoryData<string> EntryIds =>
    [
        .. GaiaModels.Ids, .. EarFunDriver.EntryIds, .. EdifierDriver.EntryIds, .. OneMoreDriver.EntryIds, .. RaceDriver.EntryIds, .. AbMateDriver.EntryIds, .. BaseusDriver.EntryIds,
    ];

    [Fact]
    public void ModelTables_MatchTheShippedCatalog()
    {
        string[] drivers = [GaiaDriver.DriverId, EarFunDriver.DriverId, EdifierDriver.DriverId, OneMoreDriver.DriverId, RaceDriver.DriverId, AbMateDriver.DriverId, BaseusDriver.DriverId];
        var shipped = DeviceCatalog.FromDirectory(Devices).Entries.Where(e => drivers.Contains(e.Driver)).ToList();

        Assert.Equal(shipped.Select(e => e.Id).Order(), EntryIds.Cast<object[]>().Select(row => (string)row[0]).Order());
        Assert.All(shipped, e => Assert.False(e.Verified));
    }

    [Theory]
    [MemberData(nameof(EntryIds))]
    public async Task SilentEarbuds_GetNothing_AndTheLinkIsClosed(string entry)
    {
        var opened = await OpenAsync(entry, []);

        Assert.Empty(opened.Features);
        Assert.True(opened.Channel.Disposed);
    }

    [Theory]
    [MemberData(nameof(EntryIds))]
    public async Task ServiceMissing_GetsNothing(string entry)
    {
        var opened = await OpenAsync(entry, [], only: Guid.NewGuid());

        Assert.Empty(opened.Features);
        Assert.NotEmpty(opened.Transports.Opened);
    }

    [Theory]
    [InlineData("MOMENTUM 4", "sennheiser.momentum-4")]
    [InlineData("MOMENTUM TW 4", "sennheiser.momentum-true-wireless-4")]
    [InlineData("ACCENTUM", "sennheiser.accentum")]
    [InlineData("ACCENTUM Plus", "sennheiser.accentum-plus")]
    [InlineData("ACCENTUM TW", "sennheiser.accentum-true-wireless")]
    [InlineData("EarFun Air Pro 4", "earfun.air-pro-4")]
    [InlineData("EarFun Air Pro 4+", "earfun.air-pro-4-plus")]
    [InlineData("EarFun Air Pro 4i", "earfun.air-pro-4i")]
    [InlineData("SOUNDPEATS Air5", "soundpeats.air5")]
    [InlineData("SOUNDPEATS Air5 Pro+", "soundpeats.air5-pro-plus")]
    [InlineData("oraimo FreePods 4", "oraimo.freepods-4")]
    [InlineData("1MORE SonoFlow", "1more.sonoflow")]
    [InlineData("1MORE SonoFlow S", "1more.sonoflow-s")]
    [InlineData("PerL Pro 215", "denon.perl-pro")]
    [InlineData("Space Travel 2", "moondrop.space-travel-2")]
    [InlineData("EAH-AZ100", "technics.eah-az100")]
    [InlineData("JBL Live Buds 3", "jbl.live-buds-3")]
    public void SampleNames_ResolveToTheirModel(string name, string entryId) =>
        Assert.Equal(entryId, BuiltInDrivers.CreateRegistry(Devices).Resolve(new DeviceSignals(name)).Entry?.Id);

    // ---- framing ----

    [Fact]
    public void Readers_FindTheirMessagesInNoiseAndInPieces()
    {
        static IReadOnlyList<T> InPieces<T>(IFrameReader<T> reader, byte[] stream) => stream.SelectMany(b => reader.Feed([b])).ToList();

        // SYNTHETIC noise around recorded frames.
        byte[] junk = [0x00, 0x42, 0xFF, 0x09, 0xEE, 0x05];
        Assert.Equal((0x8315, 1), (InPieces(new GaiaReader(), [.. junk, .. Hex("FF 03 00 02 00 0A 83 15 00 01")]) is [var gaia] ? (gaia.Command, gaia.Payload[1]) : default));
        Assert.Equal(0x2080, Assert.Single(InPieces(new EarFunReader(), [.. junk, .. Hex("EF 20 80 01 05 06 FE")])).Command);
        Assert.Equal(0x5F, Assert.Single(InPieces(new OneMoreReader(), [.. junk, .. Hex("01 01 00 5F 00 01 00 0C 52 03")])).Command);
        Assert.Equal(0x0CD6, Assert.Single(InPieces(new RaceReader(), [.. junk, .. Hex("05 5D 05 00 D6 0C 00 00 58")])).Command);
    }

    [Fact]
    public void Readers_DropAFrameWithABadCheck_AndGoOn()
    {
        Assert.Single(new EarFunReader().Feed(Hex("EF 10 14 02 01 02 04 FE EF 20 80 01 03 04 FE")));
        Assert.Single(new OneMoreReader().Feed(Hex("01 01 00 5F 00 01 00 0C 55 01 01 01 00 5F 00 01 00 0C 52 01")));
        Assert.Empty(new EdifierReader().Feed(Hex("BB EC F2 00 01 A5 00")));
    }
}
