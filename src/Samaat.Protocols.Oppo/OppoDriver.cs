// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/spizganed/QuickBuds @ 4c593a31a89005b0e9c334776f374cc2390a06bc, core/src/oppo/driver.rs, core/src/driver.rs and docs/OPPO-PROTOCOL.md sections 1, 6 and 11, Copyright (C) 2026 spizganed, GPL-3.0-or-later.
// Changes: rewritten in C# onto Samaat.Transport (IRfcommChannel) and Samaat.Core features; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Oppo;

/// <summary>
/// OnePlus, OPPO and realme earbuds and neckbands, which share one RFCOMM protocol: battery, and the noise mode on
/// models where its bits are known. The noise mode is the only setting it ever changes.
/// </summary>
public sealed class OppoDriver : IEarbudDriver
{
    public const string DriverId = "oppo-spp";

    internal const string ReadOnlyMessage = "Changing this on OnePlus, OPPO and realme devices isn't supported yet.";

    internal static readonly Guid MainService = Guid.Parse("0000079a-d102-11e1-9b23-00025b00a5a5");
    internal static readonly Guid SecondService = Guid.Parse("00001107-d102-11e1-9b23-00025b00a5a5");
    internal static readonly Guid SerialPort = Guid.Parse("00001101-0000-1000-8000-00805f9b34fb");

    private const int BatteryTries = 2;
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(1000);

    public string Id => DriverId;

    public string DisplayName => "OnePlus, OPPO and realme";

    /// <summary>Returns the features once the device reports a battery level; otherwise nothing. Never throws except on cancellation.</summary>
    public async Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default)
    {
        if (!OppoModels.TryGet(context.Entry.Id, out var model))
        {
            return [];
        }

        FrameLink<OppoMessage>? link = null;
        try
        {
            if (await OpenChannelAsync(context, cancellationToken) is not { } channel)
            {
                return [];
            }

            link = new FrameLink<OppoMessage>(channel, new OppoReader(), context.Time, "Oppo")
            {
                AutoAnswer = message => OppoMessages.AnswerTimeRequest(message, context.Time.GetUtcNow()),
            };
            link.Attach();
            var features = await ReadAsync(link, model, cancellationToken);
            if (features.Count == 0)
            {
                SamaatLog.Info("Oppo", "The device sent no battery level");
                await DisposeQuietlyAsync(link);
            }

            return features;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await DisposeQuietlyAsync(link);
            throw;
        }
        catch (Exception ex)
        {
            // A closed channel and Bluetooth errors all just mean no driver features.
            SamaatLog.Info("Oppo", "The link didn't open", ex);
            await DisposeQuietlyAsync(link);
            return [];
        }
    }

    /// <summary>The services to try, in order. Plain serial port carries this protocol only on models that list neither vendor service; elsewhere it is something else.</summary>
    internal static IReadOnlyList<Guid> Services(IReadOnlySet<Guid> advertised)
    {
        Guid[] vendor = [MainService, SecondService];
        var listed = vendor.Where(advertised.Contains).ToArray();
        return listed.Length > 0 ? listed : advertised.Contains(SerialPort) ? [SerialPort] : vendor;
    }

    private static async Task<IRfcommChannel?> OpenChannelAsync(DriverContext context, CancellationToken cancellationToken)
    {
        foreach (var service in Services(context.Signals.Services))
        {
            if (await context.Transports.OpenRfcommAsync(service, cancellationToken) is { } channel)
            {
                return channel;
            }
        }

        return null;
    }

    private static async Task<IReadOnlyList<IFeature>> ReadAsync(FrameLink<OppoMessage> link, OppoModel model, CancellationToken cancellationToken)
    {
        byte sequence = 0;
        Task<OppoMessage?> AskAsync(ushort command, byte[] payload, CancellationToken? ct = null) =>
            link.AskAsync(OppoFrame.Encode(command, ++sequence, payload), m => m.Answers(command), ReplyTimeout, ct ?? cancellationToken);

        await AskAsync(OppoCommands.Handshake, []);

        IReadOnlyList<BatteryReading>? levels = null;
        for (var i = 0; i < BatteryTries && levels is null; i++)
        {
            levels = await AskAsync(OppoCommands.Battery, []) is { } reply ? OppoMessages.Battery(reply, model.Single, link.Time.GetUtcNow()) : null;
        }

        if (levels is null || levels.All(l => l.Percent is null))
        {
            return [];
        }

        ReportedNoiseMode? noise = null;
        if (model.Noise != OppoNoiseBits.None
            && await AskAsync(OppoCommands.NoiseMode, OppoMessages.ReadNoiseMode) is { } noiseReply
            && OppoMessages.NoiseBits(noiseReply) is { } bits
            && OppoNoiseModes.ModeOf(model.Noise, bits) is { } mode)
        {
            noise = new ReportedNoiseMode(OppoNoiseModes.Offered(model.Noise), mode, ReadOnlyMessage)
            {
                Switch = new NoiseSwitch(
                    async (wanted, ct) => await AskAsync(OppoCommands.SetNoiseMode, OppoNoiseModes.Set(model.Noise, wanted), ct) is { } answer ? OppoMessages.Refusal(answer) : null,
                    async ct => await AskAsync(OppoCommands.NoiseMode, OppoMessages.ReadNoiseMode, ct) is { } now && OppoMessages.NoiseBits(now) is { } raw ? OppoNoiseModes.ModeOf(model.Noise, raw) : null,
                    link.Time),
            };
        }

        // The device sends changes only for the events it was asked to, and must first be asked which it has.
        if (await AskAsync(OppoCommands.OfferedEvents, []) is { } offered && OppoMessages.SubscribeTo(offered) is { } events)
        {
            await link.SendAsync(OppoFrame.Encode(OppoCommands.Subscribe, ++sequence, events), cancellationToken);
        }

        var battery = new ReportedBattery(
            model.Single ? [BatteryComponent.Combined] : [BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case],
            levels,
            async ct =>
            {
                await link.SendAsync(OppoFrame.Encode(OppoCommands.Battery, 0, []), ct);
                if (noise is not null)
                {
                    await link.SendAsync(OppoFrame.Encode(OppoCommands.NoiseMode, 0, OppoMessages.ReadNoiseMode), ct);
                }
            },
            link.DisposeAsync);

        link.Message += message =>
        {
            if (OppoMessages.Battery(message, model.Single, link.Time.GetUtcNow()) is { } readings)
            {
                battery.Report(readings);
            }
            else if (OppoMessages.NoiseBits(message) is { } raw && OppoNoiseModes.ModeOf(model.Noise, raw) is { } reported)
            {
                noise?.Report(reported);
            }
        };
        link.Release();
        return noise is null ? [battery] : [battery, noise];
    }

    private static async Task DisposeQuietlyAsync(FrameLink<OppoMessage>? link)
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
}
