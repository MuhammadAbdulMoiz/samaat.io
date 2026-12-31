// SPDX-License-Identifier: GPL-3.0-or-later
// Written for Samaat from docs/protocols/sony.md (clean-room: behaviour learned from Gadgetbridge, no code copied).

using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Sony;

/// <summary>
/// Sony headphones and earbuds over RFCOMM (protocols v1 and v2): battery, and the current noise mode where the model
/// has one. The headset's own init reply says which protocol it speaks. With <c>allowWrites</c> false (the default) only
/// init, queries and ACKs are ever written; with it true the noise mode can be changed too, on the models it is known to
/// work on.
/// </summary>
public sealed class SonyDriver(bool allowWrites = false, TimeSpan? commandTimeout = null) : IEarbudDriver
{
    public const string DriverId = "sony-mdr";

    internal const string ReadOnlyMessage = "Changing this on Sony headphones isn't supported yet.";

    private static readonly Guid ServiceV1 = Guid.Parse("96CC203E-5068-46AD-B32D-E316F5E069BA");
    private static readonly Guid ServiceV2 = Guid.Parse("956C7B26-D49A-4BA8-B03F-B17D393CB6E2");
    private static readonly TimeSpan InitWait = TimeSpan.FromSeconds(3);

    public string Id => DriverId;

    public string DisplayName => "Sony headphones";

    /// <summary>Returns the features once the headset answers init and the queries; otherwise nothing. Never throws except on cancellation.</summary>
    public async Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default)
    {
        if (!SonyModels.TryGet(context.Entry.Id, out var model))
        {
            return [];
        }

        IRfcommChannel? channel = null;
        SonySession? session = null;
        try
        {
            // Some models moved to the other service with a firmware update, so the second one is worth a try.
            channel = await context.Transports.OpenRfcommAsync(model.IsV2 ? ServiceV2 : ServiceV1, cancellationToken)
                ?? await context.Transports.OpenRfcommAsync(model.IsV2 ? ServiceV1 : ServiceV2, cancellationToken);
            if (channel is null)
            {
                return [];
            }

            session = new SonySession(channel, allowWrites && model.Switches, context.Time, commandTimeout ?? TimeSpan.FromSeconds(2));
            session.Attach();
            var features = await QueryFeaturesAsync(session, model, cancellationToken);
            if (features.Count == 0)
            {
                SamaatLog.Info("Sony", "The headset gave nothing Samaat can show");
                await DisposeQuietlyAsync(session, channel);
            }

            return features;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await DisposeQuietlyAsync(session, channel);
            throw;
        }
        catch (Exception ex)
        {
            // A closed channel and Bluetooth errors all just mean no driver features.
            SamaatLog.Info("Sony", "The Sony link didn't open", ex);
            await DisposeQuietlyAsync(session, channel);
            return [];
        }
    }

    private static async Task<IReadOnlyList<IFeature>> QueryFeaturesAsync(SonySession session, SonyModel model, CancellationToken cancellationToken)
    {
        var init = await AskAsync(session, SonyCommands.Init, InitReplyOf, InitWait, cancellationToken)
            ?? await AskAsync(session, SonyCommands.Init, InitReplyOf, InitWait, cancellationToken);
        if (init is null)
        {
            SamaatLog.Info("Sony", "The headset didn't answer init");
            return [];
        }

        switch (init.Length)
        {
            case SonyCommands.InitReplyLengthV1:
                break;
            case SonyCommands.InitReplyLengthV2:
                session.IsV2 = true;
                return await QueryV2Async(session, model, cancellationToken);
            default:
                SamaatLog.Info("Sony", "Neither protocol v1 nor v2");
                return [];
        }

        var batteries = new List<SonyBatteryReport>();
        byte[] types = model.Battery switch { SonyBatteryKind.BudsAndCase => [1, 2], SonyBatteryKind.Buds => [1], _ => [0] };
        foreach (var type in types)
        {
            var report = await AskAsync(session, SonyCommands.BatteryQuery(type), p => p is [SonyCommands.BatteryReply, ..] && SonyBatteryReport.TryParse(p) is { } r && r.Type == type ? r : null, session.CommandTimeout, cancellationToken);
            if (report is not null)
            {
                batteries.Add(report);
            }
            else if (type != 2)
            {
                return [];
            }
        }

        var features = new List<IFeature> { new SonyBatteryFeature(session, batteries) };
        if (model.Noise
            && await AskAsync(session, SonyCommands.NoiseQuery, p => p is [SonyCommands.NoiseReply, ..] ? SonyNoiseReport.TryParse(p) : null, session.CommandTimeout, cancellationToken) is { } noise)
        {
            features.Add(new SonyNoiseControlFeature(session, noise, ct => ReadNoiseAsync(session, SonyCommands.NoiseQuery, ct)));
        }

        return features;
    }

    private static async Task<IReadOnlyList<IFeature>> QueryV2Async(SonySession session, SonyModel model, CancellationToken cancellationToken)
    {
        Task<SonyBatteryReport?> BatteryAsync(byte subtype) => AskAsync(
            session,
            [SonyCommands.BatteryQueryV2, subtype],
            p => p is [SonyCommands.BatteryReplyV2, var s, ..] && s == subtype ? SonyBatteryReport.TryParse(p, v2: true) : null,
            session.CommandTimeout,
            cancellationToken);

        var batteries = new List<SonyBatteryReport>();
        if (model.Battery == SonyBatteryKind.Headset)
        {
            if (await BatteryAsync(0x00) is not { } level)
            {
                return [];
            }

            batteries.Add(level);
        }
        else
        {
            // Earbuds use one of two numbers for the same layout.
            if ((await BatteryAsync(model.BudsType) ?? await BatteryAsync((byte)(model.BudsType == 0x09 ? 0x01 : 0x09))) is not { } buds)
            {
                return [];
            }

            batteries.Add(buds);
            if (model.Battery == SonyBatteryKind.BudsAndCase && await BatteryAsync(0x0A) is { } box)
            {
                batteries.Add(box);
            }
        }

        var features = new List<IFeature> { new SonyBatteryFeature(session, batteries) };
        if (!model.Noise)
        {
            return features;
        }

        foreach (var type in model.NoiseTypes ?? SonyModel.UsualNoiseTypes)
        {
            // Any answer of this type ends the wait; one that isn't a state (all zeros) means trying the next type.
            var reply = await AskAsync(session, [0x66, type], p => p is [SonyCommands.NoiseReply, var t, ..] && t == type ? p : null, session.CommandTimeout, cancellationToken);
            if (reply is not null && SonyNoiseReport.TryParseV2(reply) is { } noise)
            {
                features.Add(new SonyNoiseControlFeature(session, noise, ct => ReadNoiseAsync(session, [0x66, type], ct)));
                break;
            }
        }

        return features;
    }

    private static async Task<NoiseMode?> ReadNoiseAsync(SonySession session, byte[] query, CancellationToken cancellationToken) =>
        (await AskAsync(session, query, p => p is [SonyCommands.NoiseReply, ..] ? SonyNoiseReport.TryParse(p, session.IsV2) : null, session.CommandTimeout, cancellationToken))?.Mode;

    private static byte[]? InitReplyOf(byte[] payload) => payload is [SonyCommands.InitReply, ..] ? payload : null;

    /// <summary>Sends one command and waits for the first inbound command <paramref name="parse"/> accepts. Null on no match in time, or when the channel closes.</summary>
    private static async Task<T?> AskAsync<T>(SonySession session, byte[] command, Func<byte[], T?> parse, TimeSpan wait, CancellationToken cancellationToken)
        where T : class
    {
        var reply = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnMessage(byte[] payload)
        {
            if (parse(payload) is { } value)
            {
                reply.TrySetResult(value);
            }
        }

        session.Message += OnMessage;
        try
        {
            // No ACK means no seq handoff: a reply that arrived anyway isn't trusted.
            if (!(await session.SendCommandAsync(command, cancellationToken)).Succeeded)
            {
                return null;
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var finished = await Task.WhenAny(reply.Task, session.Closed, Task.Delay(wait, session.Time, timeoutCts.Token));
            await timeoutCts.CancelAsync();
            if (finished == reply.Task)
            {
                return await reply.Task;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
        finally
        {
            session.Message -= OnMessage;
        }
    }

    private static async Task DisposeQuietlyAsync(SonySession? session, IRfcommChannel? channel)
    {
        try
        {
            if (session is not null)
            {
                await session.DisposeAsync();
            }
            else if (channel is not null)
            {
                await channel.DisposeAsync();
            }
        }
        catch (Exception)
        {
            // Releasing a dead channel can fail; discovery must not.
        }
    }
}
