using Samaat.Core.Battery;
using Samaat.Core.Diagnostics;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Bose;

/// <summary>
/// Bose BMAP on a numbered RFCOMM channel (no service record names it, and there is no handshake): reads the battery
/// and the current noise mode, then follows what the device announces. Read-only: every packet it writes is a GET.
/// </summary>
public sealed class BoseBmapDriver(TimeSpan? replyTimeout = null) : IEarbudDriver
{
    public const string DriverId = "bose-bmap";

    private const string ReadOnlyMessage = "Changing noise control on this Bose model isn't supported yet.";

    /// <summary>Some models list BMAP as their serial port, which reaches it where a channel can't be opened by number (Android).</summary>
    internal static readonly Guid SerialPort = Guid.Parse("00001101-0000-1000-8000-00805f9b34fb");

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
        NoiseMode? mode = null;
        if (question is not null && await AskAsync(question, cancellationToken) is { } reply)
        {
            mode = listener.ModeOf(reply);
            if (mode is null && listener.NeedsLevel && await AskAsync(BmapStatus.AskLevel, cancellationToken) is { } level)
            {
                mode = listener.ModeOf(level);
            }
        }

        var noise = mode is { } first
            ? new ReportedNoiseMode(model.NoiseModes, first, ReadOnlyMessage) { OptionsAreExhaustive = model.Noise != BoseNoise.AudioMode }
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

    /// <summary>Reads the noise mode from whichever packet the model says it in. It remembers whether the last audio mode was one it can't name.</summary>
    private sealed class NoiseListener(BoseNoise noise)
    {
        public bool NeedsLevel { get; private set; }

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
                return BmapStatus.Level(packet.Payload, hasSwitch: noise == BoseNoise.Level);
            }

            return noise == BoseNoise.Strength && packet.Is(0x01, 0x06) ? BmapStatus.Strength(packet.Payload[0]) : null;
        }
    }
}
