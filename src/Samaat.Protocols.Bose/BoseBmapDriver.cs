using Samaat.Core.Battery;
using Samaat.Core.Commands;
using Samaat.Core.Diagnostics;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Bose;

/// <summary>
/// Bose BMAP on a numbered RFCOMM channel (no service record names it, and there is no handshake): reads the battery
/// and the current noise mode, then follows what the device announces. The noise mode is the only setting it changes.
/// </summary>
public sealed class BoseBmapDriver(TimeSpan? replyTimeout = null) : IEarbudDriver
{
    public const string DriverId = "bose-bmap";

    private const string ReadOnlyMessage = "Changing noise control on this Bose model isn't supported yet.";

    /// <summary>Some models list BMAP as their serial port, which reaches it where a channel can't be opened by number (Android).</summary>
    internal static readonly Guid SerialPort = Guid.Parse("00001101-0000-1000-8000-00805f9b34fb");

    private static readonly TimeSpan SilentWait = TimeSpan.FromMilliseconds(300);

    private readonly TimeSpan _timeout = replyTimeout ?? TimeSpan.FromSeconds(1.5);

    public string Id => DriverId;

    public string DisplayName => "Bose BMAP";

    public static IReadOnlyCollection<string> EntryIds => [.. BoseModel.ByEntry.Keys];

    /// <summary>Returns what the first channel that speaks BMAP answered for; otherwise nothing. Throws only on cancellation.</summary>
    public async Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default)
    {
        if (!BoseModel.ByEntry.TryGetValue(context.Entry.Id, out var model))
        {
            return [];
        }

        var anyOpened = false;
        foreach (var number in model.Channels)
        {
            var (opened, features) = await TryAsync(ct => context.Transports.OpenRfcommChannelAsync(number, ct), model, context.Time, cancellationToken);
            if (features.Count > 0)
            {
                return features;
            }

            anyOpened |= opened;
        }

        return anyOpened ? [] : (await TryAsync(ct => context.Transports.OpenRfcommAsync(SerialPort, ct), model, context.Time, cancellationToken)).Features;
    }

    private async Task<(bool Opened, IReadOnlyList<IFeature> Features)> TryAsync(
        Func<CancellationToken, Task<IRfcommChannel?>> open, BoseModel model, TimeProvider time, CancellationToken cancellationToken)
    {
        FrameLink<BmapPacket>? link = null;
        try
        {
            if (await open(cancellationToken) is not { } channel)
            {
                return (false, []);
            }

            link = new FrameLink<BmapPacket>(channel, new BmapReader(), time, "Bose");
            link.Attach();
            var features = await ReadAsync(link, model, cancellationToken);
            if (features.Count == 0)
            {
                SamaatLog.Info("Bose", "The device sent no battery level");
                await DisposeQuietlyAsync(link);
            }

            return (true, features);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await DisposeQuietlyAsync(link);
            throw;
        }
        catch (Exception ex)
        {
            // Timeouts, a closed channel and Bluetooth errors all just mean this channel is no use.
            SamaatLog.Info("Bose", "A BMAP channel didn't answer", ex);
            await DisposeQuietlyAsync(link);
            return (link is not null, []);
        }
    }

    private async Task<IReadOnlyList<IFeature>> ReadAsync(FrameLink<BmapPacket> link, BoseModel model, CancellationToken cancellationToken)
    {
        // Null when nothing came; an error answer is a packet too, so the channel is known to speak BMAP.
        Task<BmapPacket?> AskAsync(byte[] question, CancellationToken ct) => link.AskAsync(question, p => p.Is(question[0], question[1]), _timeout, ct);

        if (model.Greeting)
        {
            await AskAsync(BmapStatus.AskGreeting, cancellationToken);
        }

        if (await AskAsync(BmapStatus.AskBattery, cancellationToken) is not { } answer)
        {
            return [];
        }

        var levels = BatteryOf(answer, link.Time.GetUtcNow());
        if (levels.All(l => l.Percent is null))
        {
            // Every model Samaat lists sends its battery, so a refusal means this isn't the link it seemed to be.
            return [];
        }

        var battery = new ReportedBattery(levels.Select(l => l.Component), levels, ct => AskAsync(BmapStatus.AskBattery, ct), link.DisposeAsync);
        var listener = new NoiseListener(model.Noise);
        var question = model.Noise switch
        {
            BoseNoise.AudioMode => BmapStatus.AskAudioMode,
            BoseNoise.Level => BmapStatus.AskLevel,
            BoseNoise.Strength => BmapStatus.AskStrength,
            _ => null,
        };

        async Task<NoiseMode?> ReadModeAsync(CancellationToken ct)
        {
            if (question is null || await AskAsync(question, ct) is not { } reply)
            {
                return null;
            }

            return listener.ModeOf(reply) is { } said ? said
                : listener.NeedsLevel && await AskAsync(BmapStatus.AskLevel, ct) is { } level ? listener.ModeOf(level)
                : null;
        }

        async Task<CommandResult?> ChangeAsync(NoiseMode wanted, CancellationToken ct)
        {
            foreach (var packet in listener.PacketsFor(wanted))
            {
                // The 700 does what it is told without a word, so a missing answer is no refusal and isn't waited for long.
                var wait = model.Noise == BoseNoise.Level ? SilentWait : _timeout;
                if (await link.AskAsync(packet, p => p.Is(packet[0], packet[1]), wait, ct) is { Operator: BmapFrame.OperatorError })
                {
                    return CommandResult.Rejected("The headphones refused the change.");
                }
            }

            return null;
        }

        var mode = await ReadModeAsync(cancellationToken);
        var noise = mode is { } first
            ? new ReportedNoiseMode(model.NoiseModes, first, ReadOnlyMessage)
            {
                OptionsAreExhaustive = model.Noise != BoseNoise.AudioMode,
                Switch = model.ReadOnly ? null : new NoiseSwitch(ChangeAsync, ReadModeAsync, link.Time),
            }
            : null;

        link.Message += packet =>
        {
            if (packet.Is(0x02, 0x02))
            {
                battery.Report(BatteryOf(packet, link.Time.GetUtcNow()));
            }
            else if (noise is not null && listener.ModeOf(packet) is { } now)
            {
                noise.Report(now);
            }
            else if (noise is not null && packet.Is(0x1F, 0x03) && listener.NeedsLevel)
            {
                // A mode the user made: its level says whether it cancels noise or lets it in.
                _ = link.SendAsync(BmapStatus.AskLevel, CancellationToken.None);
            }
        };
        link.Release();
        return noise is null ? [battery] : [battery, noise];
    }

    private static IReadOnlyList<BatteryReading> BatteryOf(BmapPacket packet, DateTimeOffset now) =>
        packet.Operator == BmapFrame.OperatorStatus ? BmapStatus.Battery(packet.Payload, now) : [];

    private static async Task DisposeQuietlyAsync(FrameLink<BmapPacket>? link)
    {
        try
        {
            if (link is not null)
            {
                await link.DisposeAsync();
            }
        }
        catch (Exception)
        {
            // Releasing a dead channel can fail; discovery must not.
        }
    }

    /// <summary>
    /// Reads the noise mode from whichever packet the model says it in, and makes the packets that change it. It
    /// remembers whether the last audio mode was one it can't name, and how strong noise cancelling was last.
    /// </summary>
    private sealed class NoiseListener(BoseNoise noise)
    {
        private const byte High = 0x01;
        private const byte Low = 0x03;

        private byte _strength = High;
        private byte _steps = 11;
        private byte _step;
        private byte _cancellingStep;
        private bool _isOn;

        public bool NeedsLevel { get; private set; }

        public IReadOnlyList<byte[]> PacketsFor(NoiseMode mode) => noise switch
        {
            // The last byte would make the headphones say the mode's name.
            BoseNoise.AudioMode => [BmapFrame.Start(0x1F, 0x03, (byte)(mode == NoiseMode.Transparency ? 1 : 0), 0x00)],
            BoseNoise.Strength => [BmapFrame.Set(0x01, 0x06, mode == NoiseMode.Off ? (byte)0x00 : _strength)],
            BoseNoise.Level when mode == NoiseMode.Off => [BmapFrame.Set(0x01, 0x05, _step, 0x00)],
            BoseNoise.Level => ToStep(mode == NoiseMode.Transparency ? (byte)(_steps - 1) : _cancellingStep),
            _ => [],
        };

        // Switching it on ignores the step and goes back to a preset, so the step is sent again once it is on.
        private byte[][] ToStep(byte step)
        {
            var packet = BmapFrame.Set(0x01, 0x05, step, 0x01);
            return _isOn ? [packet] : [packet, packet];
        }

        public NoiseMode? ModeOf(BmapPacket packet)
        {
            if (packet.Operator != BmapFrame.OperatorStatus || packet.Payload.Length == 0)
            {
                return null;
            }

            if (noise == BoseNoise.AudioMode && packet.Is(0x1F, 0x03))
            {
                var mode = BmapStatus.AudioMode(packet.Payload[0]);
                NeedsLevel = mode is null;
                return mode;
            }

            if (packet.Is(0x01, 0x05) && (noise == BoseNoise.Level || NeedsLevel))
            {
                if (packet.Payload is [> 1 and var steps, var step, var flags, ..] && step < steps)
                {
                    (_steps, _step, _isOn) = (steps, step, (flags & 1) != 0);
                    _cancellingStep = step < steps - 1 ? step : _cancellingStep;
                }

                return BmapStatus.Level(packet.Payload, hasSwitch: noise == BoseNoise.Level);
            }

            if (noise != BoseNoise.Strength || !packet.Is(0x01, 0x06))
            {
                return null;
            }

            _strength = packet.Payload[0] is High or Low ? packet.Payload[0] : _strength;
            return BmapStatus.Strength(packet.Payload[0]);
        }
    }
}
