// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/melianmiko/OpenFreebuds @ d362277b14e5be3cebcf654e2d97cd1855717f55, openfreebuds/driver/huawei/driver/generic.py and driver/per_model/*.py, Copyright (c) melianmiko and contributors, GPL-3.0.
// Changes: rewritten in C# onto Samaat.Transport (IRfcommChannel) and Samaat.Core features; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Huawei;

/// <summary>
/// HUAWEI FreeBuds, FreeClip and FreeLace, and the HONOR earbuds that share their RFCOMM protocol: battery, and the
/// noise mode on models that have one. The noise mode is the only setting it ever changes.
/// </summary>
public sealed class HuaweiDriver : IEarbudDriver
{
    public const string DriverId = "huawei-spp";

    internal const string ReadOnlyMessage = "Changing this on HUAWEI and HONOR devices isn't supported yet.";

    internal static readonly Guid SerialPort = Guid.Parse("00001101-0000-1000-8000-00805f9b34fb");

    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(1000);

    public string Id => DriverId;

    public string DisplayName => "HUAWEI and HONOR";

    /// <summary>Returns the features once the device reports a battery level; otherwise nothing. Never throws except on cancellation.</summary>
    public async Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default)
    {
        if (!HuaweiModels.TryGet(context.Entry.Id, out var model))
        {
            return [];
        }

        // The serial port service first, which every platform can open; then the channel upstream uses for this model.
        // A channel that doesn't answer the battery question isn't this protocol, so it is closed and the next one tried.
        return await TryAsync(context, model, ct => context.Transports.OpenRfcommAsync(SerialPort, ct), cancellationToken) is { Count: > 0 } features
            ? features
            : await TryAsync(context, model, ct => context.Transports.OpenRfcommChannelAsync(model.Channel, ct), cancellationToken);
    }

    private static async Task<IReadOnlyList<IFeature>> TryAsync(DriverContext context, HuaweiModel model, Func<CancellationToken, Task<IRfcommChannel?>> open, CancellationToken cancellationToken)
    {
        FrameLink<HuaweiMessage>? link = null;
        try
        {
            if (await open(cancellationToken) is not { } channel)
            {
                return [];
            }

            link = new FrameLink<HuaweiMessage>(channel, new HuaweiReader(), context.Time, "Huawei");
            link.Attach();
            var features = await ReadAsync(link, model, cancellationToken);
            if (features.Count == 0)
            {
                SamaatLog.Info("Huawei", "The device sent no battery level");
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
            SamaatLog.Info("Huawei", "The link didn't open", ex);
            await DisposeQuietlyAsync(link);
            return [];
        }
    }

    private static async Task<IReadOnlyList<IFeature>> ReadAsync(FrameLink<HuaweiMessage> link, HuaweiModel model, CancellationToken cancellationToken)
    {
        // Some models push their levels as soon as the link opens, which answers the question as well as a reply does.
        // An older one may know a single level only, whatever its shape.
        var now = link.Time.GetUtcNow();
        var reply = await link.AskAsync(HuaweiCommands.ReadBattery, m => HuaweiMessages.Battery(m, model.Single, now) is not null || HuaweiMessages.Battery(m, true, now) is not null, ReplyTimeout, cancellationToken);
        if (reply is null)
        {
            return [];
        }

        var single = HuaweiMessages.Battery(reply, model.Single, now) is null || model.Single;
        IReadOnlyList<BatteryReading>? Levels(HuaweiMessage message) => HuaweiMessages.Battery(message, single, link.Time.GetUtcNow());
        var levels = Levels(reply);
        if (levels is null || levels.All(l => l.Percent is null))
        {
            return [];
        }

        // The dynamic strength, until the device tells the one it uses. It tells a strength of 0 while cancelling is off.
        byte strength = 3;
        void Remember(HuaweiMessage message)
        {
            if (HuaweiMessages.Strength(message) is { } reported and <= 3 && (HuaweiMessages.Noise(message) == NoiseMode.NoiseCancelling || (reported > 0 && HuaweiMessages.Noise(message) == NoiseMode.Off)))
            {
                strength = reported;
            }
        }

        async Task<CommandResult?> ChangeAsync(NoiseMode wanted, CancellationToken ct)
        {
            const byte asItWas = 0xFF;
            var with = (model.Strength, wanted) switch
            {
                (HuaweiStrength.Last, _) or (HuaweiStrength.LastForCancelling, NoiseMode.NoiseCancelling) => strength,
                (_, NoiseMode.Off) => (byte)0,
                _ => asItWas,
            };
            return await link.AskAsync(HuaweiCommands.ChangeNoiseMode(wanted, with), m => m.Command == HuaweiCommands.SetNoiseMode, ReplyTimeout, ct) is { } answer && HuaweiMessages.Refuses(answer)
                ? CommandResult.Rejected("The earbuds refused the change.")
                : null;
        }

        async Task<NoiseMode?> ReadNoiseAsync(CancellationToken ct) =>
            await link.AskAsync(HuaweiCommands.ReadNoiseMode, m => HuaweiMessages.Noise(m) is not null, ReplyTimeout, ct) is { } now ? HuaweiMessages.Noise(now) : null;

        ReportedNoiseMode? noise = null;
        if (model.HasNoiseMode
            && await link.AskAsync(HuaweiCommands.ReadNoiseMode, m => HuaweiMessages.Noise(m) is not null, ReplyTimeout, cancellationToken) is { } noiseReply
            && HuaweiMessages.Noise(noiseReply) is { } mode)
        {
            Remember(noiseReply);
            noise = new ReportedNoiseMode([NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency], mode, ReadOnlyMessage)
            {
                Switch = new NoiseSwitch(ChangeAsync, ReadNoiseAsync, link.Time),
            };
        }

        var battery = new ReportedBattery(
            single ? [BatteryComponent.Combined] : [BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case],
            levels,
            async ct =>
            {
                await link.SendAsync(HuaweiCommands.ReadBattery, ct);
                if (noise is not null)
                {
                    await link.SendAsync(HuaweiCommands.ReadNoiseMode, ct);
                }
            },
            link.DisposeAsync);

        link.Message += message =>
        {
            if (Levels(message) is { } readings)
            {
                battery.Report(readings);
            }
            else if (HuaweiMessages.Noise(message) is { } reported)
            {
                Remember(message);
                noise?.Report(reported);
            }
            else if (noise is not null && HuaweiMessages.SaysNoiseChanged(message))
            {
                _ = link.SendAsync(HuaweiCommands.ReadNoiseMode, CancellationToken.None);
            }
        };
        link.Release();
        return noise is null ? [battery] : [battery, noise];
    }

    private static async Task DisposeQuietlyAsync(FrameLink<HuaweiMessage>? link)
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
