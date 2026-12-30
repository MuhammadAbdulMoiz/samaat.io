// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Time.Testing;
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
/// Changing the noise mode over the serial link. The frames that must go out are written here byte by byte as each
/// source recorded or documents them, never taken from the driver. Every fake keeps to its old mode until the right
/// frame arrives, and the driver has to read the new one back.
/// </summary>
public sealed class SerialNoiseTests
{
    /// <param name="Base">Question and answer before the change.</param>
    /// <param name="Mode">The question that reads the mode.</param>
    private sealed record Buds(string Base, string Mode)
    {
        public Dictionary<string, string> Script { get; } = Base.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(l => l.Split(" => ")).ToDictionary(p => p[0], p => p[1]);
    }

    private static readonly Dictionary<string, Buds> Models = new()
    {
        ["sennheiser.momentum-4"] = new("""
            FF 03 00 00 04 95 06 03 => FF 03 00 01 04 95 07 03 64
            FF 03 00 00 04 95 1A 05 => FF 03 00 01 04 95 1B 05 01
            FF 03 00 00 04 95 18 05 => FF 03 00 01 04 95 19 05 00
            """, "FF 03 00 00 04 95 1A 05"),
        ["earfun.air-pro-4-plus"] = new("""
            FF 04 00 00 00 0A 03 06 => FF 03 00 02 00 0A 83 06 00 64
            FF 04 00 00 00 0A 03 15 => FF 03 00 02 00 0A 83 15 00 00
            """, "FF 04 00 00 00 0A 03 15"),
        ["earfun.tune-pro"] = new("""
            EF 10 14 00 00 FE => EF 10 14 01 28 29 FE
            EF 20 80 00 00 FE => EF 20 80 01 04 05 FE
            """, "EF 20 80 00 00 FE"),
        ["soundpeats.air4-pro"] = new("""
            FF 04 00 00 00 0A 03 06 => FF 04 00 02 00 0A 83 06 00 5D
            FF 04 00 00 00 0A 03 10 => FF 04 00 02 00 0A 83 10 00 00
            """, "FF 04 00 00 00 0A 03 10"),
        ["moondrop.space-travel-2"] = new("""
            FF 04 00 02 00 1D 1A 01 01 02 => FF 04 00 04 00 1D 1B 01 01 32 02 32
            FF 04 00 00 00 1D 10 03 => FF 04 00 04 00 1D 11 03 00 01 00 00
            """, "FF 04 00 00 00 1D 10 03"),
        ["moondrop.pudding"] = new("""
            FF 04 00 03 00 1D 1A 01 01 02 03 => FF 04 00 06 00 1D 1B 01 01 5A 02 50 03 FF
            FF 04 00 00 00 1D 40 03 => FF 04 00 01 00 1D 41 03 00
            """, "FF 04 00 00 00 1D 40 03"),
        ["cambridge-audio.melomania-a100"] = new("""
            FF 04 00 03 00 1D 1A 01 03 01 02 => FF 04 00 06 00 1D 1B 01 03 41 01 5F 02 60
            FF 04 00 00 0B 9E 00 0D => FF 04 00 01 0B 9E 01 0D 00
            """, "FF 04 00 00 0B 9E 00 0D"),
        ["1more.sonoflow"] = new("""
            11 01 00 4E 00 00 00 01 5F => 01 01 00 4E 00 0A 00 1C 58 00 01 03 00 3C 00 00 00 00 00
            11 01 00 5F 00 00 00 02 4D => 01 01 00 5F 00 01 00 0C 52 00
            """, "11 01 00 5F 00 00 00 02 4D"),
        ["oraimo.freepods-4"] = new("""
            01 27 01 00 02 01 00 => 01 27 02 00 05 01 03 32 1E 49
            02 27 01 00 02 0C 00 => 02 27 02 00 03 0C 01 00
            """, "02 27 01 00 02 0C 00"),
        ["boat.nirvana-lucid"] = new("""
            05 5A 02 00 D4 0C => 05 5B 03 00 D4 0C FF
            05 5A 03 00 D6 0C 00 => 05 5B 03 00 D6 0C 00|05 5D 05 00 D6 0C 00 00 58
            05 5A 03 00 D6 0C 01 => 05 5B 03 00 D6 0C FF
            05 5A 02 00 00 0D => 05 5B 08 00 00 0D 00 00 05 0C 03 05
            05 5A 0B 00 01 0D 05 0C 05 5A 03 00 D6 0C 00 => 05 5D 0D 00 01 0D 05 0C 05 5D 05 00 D6 0C 00 00 60
            05 5A 04 00 01 09 05 00 => 05 5B 08 00 01 09 05 00 00 00 00 00
            """, "05 5A 04 00 01 09 05 00"),
        ["technics.eah-az100"] = new("""
            05 5A 02 00 D4 0C => 05 5B 04 00 D4 0C 00 00
            05 5A 03 00 D6 0C 00 => 05 5D 05 00 D6 0C 00 00 50
            05 5A 02 00 0A 00 => 05 5B 06 00 0A 00 00 00 64 32
            """, "05 5A 02 00 0A 00"),
        ["baseus.bass-bp1-ultra"] = new("""
            78 9C 00 0A 02 01 01 02 A8 52 => 78 9C 00 0E 02 01 05 02 64 00 64 01 2C 56
            78 9C 00 0A 02 01 01 33 7C 93 => 78 9C 00 0E 02 01 05 33 00 05 01 05 4A 0E
            """, "78 9C 00 0A 02 01 01 33 7C 93"),
    };

    private sealed class Earbuds
    {
        private readonly Dictionary<string, byte[][]> _answers;
        private readonly FakeTimeProvider _time = new();
        private readonly FakeRfcommChannel _channel = new();

        private Earbuds(Buds buds)
        {
            _answers = buds.Script.ToDictionary(p => Bare(p.Key), p => Frames(p.Value));
            _channel.Respond = frame =>
            {
                var asked = Convert.ToHexString(frame);
                if (OnWrite is { } hook && hook(asked) is { } own)
                {
                    return own;
                }

                return _answers.TryGetValue(asked, out var known) ? known : [];
            };
        }

        public Func<string, byte[][]?>? OnWrite { get; set; }

        public INoiseControlFeature Noise { get; private set; } = null!;

        public FakeRfcommChannel Channel => _channel;

        public static string Bare(string hex) => hex.Replace(" ", "");

        public static byte[][] Frames(string hex) => hex.Length == 0 ? [] : hex.Split('|').Select(f => Convert.FromHexString(Bare(f))).ToArray();

        public void Answer(string question, string answer) => _answers[Bare(question)] = Frames(answer);

        public static async Task<Earbuds> OpenAsync(string entry, Buds? buds = null)
        {
            var earbuds = new Earbuds(buds ?? Models[entry]);
            var catalog = DeviceCatalog.FromDirectory(ShippedDevices.Path).Entries.Single(e => e.Id == entry);
            var driver = BuiltInDrivers.Create().Single(d => d.Id == catalog.Driver);
            var transports = new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(earbuds._channel));
            var opening = driver.OpenAsync(new DriverContext(new DeviceSignals("x"), catalog, transports, earbuds._time));
            await earbuds.DriveAsync(opening);
            earbuds.Noise = Assert.Single((await opening).OfType<INoiseControlFeature>());
            return earbuds;
        }

        public async Task<CommandResult> SwitchAsync(NoiseMode mode)
        {
            var change = Noise.SetModeAsync(mode);
            await DriveAsync(change);
            return await change;
        }

        private async Task DriveAsync(Task task)
        {
            for (var i = 0; i < 400 && !task.IsCompleted; i++)
            {
                _time.Advance(TimeSpan.FromMilliseconds(100));
                await Task.Delay(1);
            }

            await task;
        }
    }

    /// <param name="sent">The frames that change the mode, in order, with their acknowledgements after "=>" where the source shows one.</param>
    /// <param name="answer">What the mode question gets from then on.</param>
    [Theory]

    // momentum-control and BudsLink, both run on a MOMENTUM 4. The 1B/19 answers of the second question stay as they were.
    [InlineData("sennheiser.momentum-4", NoiseMode.Off, "FF 03 00 01 04 95 1A 04 00 => FF 03 00 00 04 95 1B 04", "FF 03 00 01 04 95 1B 05 00")]

    // Earlink's notes on an Air Pro 4+: 0314 with the mode.
    [InlineData("earfun.air-pro-4-plus", NoiseMode.NoiseCancelling, "FF 04 00 01 00 0A 03 14 01 => FF 04 00 01 00 0A 83 14 00", "FF 03 00 02 00 0A 83 15 00 01")]
    [InlineData("earfun.air-pro-4-plus", NoiseMode.Transparency, "FF 04 00 01 00 0A 03 14 02 => FF 04 00 01 00 0A 83 14 00", "FF 03 00 02 00 0A 83 15 00 02")]

    // earfun-tune-pro: 2085 with the preset. It was on preset 4; off is 1 and ambient sound 2.
    [InlineData("earfun.tune-pro", NoiseMode.Off, "EF 20 85 01 01 02 FE", "EF 20 80 01 01 02 FE")]
    [InlineData("earfun.tune-pro", NoiseMode.Transparency, "EF 20 85 01 02 03 FE", "EF 20 80 01 02 03 FE")]

    // peats' recorded switch on a T3 Pro and an Air4 Pro: 0311 with the mode.
    [InlineData("soundpeats.air4-pro", NoiseMode.NoiseCancelling, "FF 04 00 01 00 0A 03 11 01 => FF 04 00 01 00 0A 83 11 00", "FF 04 00 02 00 0A 83 10 00 01")]

    // SpaceTravel-Protocol: a bit per mode, frame version 3, no acknowledgement.
    [InlineData("moondrop.space-travel-2", NoiseMode.NoiseCancelling, "FF 03 00 01 00 1D 10 04 02", "FF 04 00 04 00 1D 11 03 01 01 00 00")]
    [InlineData("moondrop.space-travel-2", NoiseMode.Transparency, "FF 03 00 01 00 1D 10 04 04", "FF 04 00 04 00 1D 11 03 02 01 00 00")]

    // moondrop-gaia-protocol, recorded on a Pudding.
    [InlineData("moondrop.pudding", NoiseMode.Adaptive, "FF 04 00 01 00 1D 40 04 01 => FF 04 00 01 00 1D 41 04 01", "FF 04 00 01 00 1D 41 03 01")]
    [InlineData("moondrop.pudding", NoiseMode.NoiseCancelling, "FF 04 00 01 00 1D 40 04 04 => FF 04 00 01 00 1D 41 04 04", "FF 04 00 01 00 1D 41 03 04")]

    // BudsLink, Cambridge Audio: 000E with the mode.
    [InlineData("cambridge-audio.melomania-a100", NoiseMode.Transparency, "FF 04 00 01 0B 9E 00 0E 02", "FF 04 00 01 0B 9E 01 0D 02")]

    // Buds Tray's recorded change on a SonoFlow S (11 01 00 5E 00 01 00 13 5C mode), here with number 3 and its check byte.
    [InlineData("1more.sonoflow", NoiseMode.NoiseCancelling, "11 01 00 5E 00 01 00 03 4C 01 => 01 01 00 5E 00 01 00 03 5C 01", "01 01 00 5F 00 01 00 0C 52 01")]
    [InlineData("1more.sonoflow", NoiseMode.Transparency, "11 01 00 5E 00 01 00 03 4C 03 => 01 01 00 5E 00 01 00 03 5C 01", "01 01 00 5F 00 01 00 0C 52 03")]

    // omarchy-oraimo-freepods, its own test: 2C with the mode, answered with 0.
    [InlineData("oraimo.freepods-4", NoiseMode.NoiseCancelling, "03 2C 01 00 01 01 => 03 2C 02 00 01 00", "02 27 02 00 03 0C 01 01")]

    // BoatBar: the leading earbud, then the same frame passed on to the other one (number 0C).
    [InlineData("boat.nirvana-lucid", NoiseMode.Transparency, "05 5A 06 00 06 0E 00 0A 0A 04 | 05 5A 0E 00 01 0D 05 0C 05 5A 06 00 06 0E 00 0A 0A 04", "05 5B 08 00 01 09 05 00 00 0A 00 00")]

    // technics-az100: 000B with the mode and both strengths as they were (64 and 32 hex).
    [InlineData("technics.eah-az100", NoiseMode.NoiseCancelling, "05 5A 05 00 0B 00 01 64 32 => 05 5B 03 00 0B 00 00", "05 5B 06 00 0A 00 00 01 64 32")]

    // baseus-desktop's recordings of a BP1 Ultra: the strength and the kind of transparency it named come back.
    [InlineData("baseus.bass-bp1-ultra", NoiseMode.NoiseCancelling, "78 9C 00 0C 02 03 03 34 01 05 3B 03", "@01")]
    [InlineData("baseus.bass-bp1-ultra", NoiseMode.Transparency, "78 9C 00 0C 02 03 03 34 02 01 08 02", "@02")]
    public async Task ChangesTheMode_WithTheSourcesFrame_AndReadsItBack(string entry, NoiseMode mode, string sent, string answer)
    {
        var earbuds = await Earbuds.OpenAsync(entry);
        Assert.NotEqual(mode, earbuds.Noise.Current.Mode);
        Assert.Equal(CapabilityAccess.ReadWrite, earbuds.Noise.Access);
        Assert.Equal(Verification.Unverified, earbuds.Noise.Verification);
        var expected = sent.Split(" | ").Select(f => Earbuds.Bare(f.Split(" => ")[0])).ToList();
        var acknowledgement = sent.Split(" => ") is [_, var ack] ? Earbuds.Frames(ack) : [];
        var before = earbuds.Channel.Written.Count;
        earbuds.OnWrite = asked =>
        {
            if (asked != expected[^1])
            {
                return null;
            }

            earbuds.Answer(Models[entry].Mode, answer.StartsWith('@') ? Baseus(answer[1..]) : answer);
            return acknowledgement;
        };

        var result = await earbuds.SwitchAsync(mode);

        Assert.Equal(CommandResult.Confirmed, result);
        Assert.Equal(mode, earbuds.Noise.Current.Mode);
        var written = earbuds.Channel.Written.Skip(before).Select(Convert.ToHexString).ToList();
        Assert.Equal(expected, written.Take(expected.Count));
        Assert.All(written.Skip(expected.Count), f => Assert.True(Models[entry].Script.Keys.Any(q => Earbuds.Bare(q) == f), f));
    }

    /// <summary>The recorded answer with another mode in it, and the check of its source over that.</summary>
    private static string Baseus(string mode)
    {
        byte[] body = [0x78, 0x9C, 0x00, 0x0E, 0x02, 0x01, 0x05, 0x33, Convert.FromHexString(mode)[0], 0x05, 0x01, 0x05];
        ushort crc = 0xFFFF;
        foreach (var b in body)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
            }
        }

        return Convert.ToHexString([.. body, (byte)(crc >> 8), (byte)crc]);
    }

    [Fact]
    public async Task Momentum4_TransparencyNeedsNoiseCancellingOn()
    {
        // From off: noise cancelling first, because transparent hearing does nothing without it.
        var earbuds = await Earbuds.OpenAsync("sennheiser.momentum-4", new Buds("""
            FF 03 00 00 04 95 06 03 => FF 03 00 01 04 95 07 03 64
            FF 03 00 00 04 95 1A 05 => FF 03 00 01 04 95 1B 05 00
            FF 03 00 00 04 95 18 05 => FF 03 00 01 04 95 19 05 00
            """, ""));
        var before = earbuds.Channel.Written.Count;
        earbuds.OnWrite = asked =>
        {
            switch (asked)
            {
                case "FF03000104951A0401":
                    earbuds.Answer("FF 03 00 00 04 95 1A 05", "FF 03 00 01 04 95 1B 05 01");
                    return Earbuds.Frames("FF 03 00 00 04 95 1B 04");
                case "FF0300010495180401":
                    earbuds.Answer("FF 03 00 00 04 95 18 05", "FF 03 00 01 04 95 19 05 01");
                    return Earbuds.Frames("FF 03 00 00 04 95 19 04");
                default:
                    return null;
            }
        };

        Assert.Equal(CommandResult.Confirmed, await earbuds.SwitchAsync(NoiseMode.Transparency));
        Assert.Equal(["FF03000104951A0401", "FF0300010495180401"], earbuds.Channel.Written.Skip(before).Take(2).Select(Convert.ToHexString));
    }

    [Fact]
    public async Task ARefusal_IsTold_AndWhatTheEarbudsDoStaysShown()
    {
        // SYNTHETIC: Sennheiser's error answer (the command + 0180), as momentum-control describes it.
        var earbuds = await Earbuds.OpenAsync("sennheiser.momentum-4");
        earbuds.OnWrite = asked => asked == "FF03000104951A0400" ? Earbuds.Frames("FF 03 00 01 04 95 1B 84 05") : null;

        Assert.Equal(CommandStatus.Rejected, (await earbuds.SwitchAsync(NoiseMode.Off)).Status);
        Assert.Equal(NoiseMode.NoiseCancelling, earbuds.Noise.Current.Mode);
    }

    [Fact]
    public async Task EarbudsThatStayAsTheyWere_AreBelieved()
    {
        // SYNTHETIC: they acknowledge, and then still report the old mode.
        var earbuds = await Earbuds.OpenAsync("earfun.air-pro-4-plus");
        earbuds.OnWrite = asked => asked == "FF040001000A031401" ? Earbuds.Frames("FF 04 00 01 00 0A 83 14 00") : null;

        var result = await earbuds.SwitchAsync(NoiseMode.NoiseCancelling);

        Assert.Equal(CommandResult.Rejected("The earbuds didn't take the change. Noise control is off."), result);
        Assert.Equal(NoiseMode.Off, earbuds.Noise.Current.Mode);
    }

    [Fact]
    public async Task EarbudsThatGoQuiet_AreGivenUpOnInTime()
    {
        var earbuds = await Earbuds.OpenAsync("soundpeats.air4-pro");
        earbuds.OnWrite = _ => [];

        Assert.Equal(CommandStatus.TimedOut, (await earbuds.SwitchAsync(NoiseMode.NoiseCancelling)).Status);
        Assert.Equal(NoiseMode.Off, earbuds.Noise.Current.Mode);
    }

    private static string Edifier(string body) => body + EdifierFrame.Sum(Earbuds.Frames(body)[0]).ToString("X2");

    [Theory]
    [InlineData("sennheiser.momentum-5")]
    [InlineData("edifier.x5-pro")]
    public async Task ModelsWhoseCommandNobodyTried_AreReadOnly_AndNothingIsSent(string entry)
    {
        var buds = entry == "edifier.x5-pro"
            ? new Buds($"AA EC F2 00 00 88 => {Edifier("BB EC F2 00 06 A6 9E 99 A5 A6 B4")}\nAA EC CC 00 00 62 => {Edifier("BB EC CC 00 02 B2 A4")}", "")
            : Models["sennheiser.momentum-4"];
        var earbuds = await Earbuds.OpenAsync(entry, buds);
        var before = earbuds.Channel.Written.Count;

        Assert.Equal(CapabilityAccess.ReadOnly, earbuds.Noise.Access);
        Assert.Equal(CommandStatus.Unsupported, (await earbuds.SwitchAsync(NoiseMode.Off)).Status);
        Assert.Equal(before, earbuds.Channel.Written.Count);
    }
}

/// <summary>The device files that ship with the app.</summary>
internal static class ShippedDevices
{
    public static string Path { get; } = Find();

    private static string Find()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(System.IO.Path.Combine(dir.FullName, "Samaat.slnx")))
        {
            dir = dir.Parent;
        }

        return System.IO.Path.Combine(dir!.FullName, "devices");
    }
}
