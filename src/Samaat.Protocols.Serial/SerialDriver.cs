// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.CompilerServices;
using Samaat.Core.Battery;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Serial;

/// <summary>
/// One question for the earbuds: the frame to send, and how to tell its answer from anything else they say. A frame
/// that depends on an earlier answer is made when it is sent; null leaves the question out.
/// </summary>
internal sealed record SerialQuestion<TMessage>(Func<byte[]?> Frame, Func<TMessage, bool> IsReply)
{
    public SerialQuestion(byte[] frame, Func<TMessage, bool> isReply)
        : this(() => frame, isReply)
    {
    }
}

/// <summary>
/// One message that changes the noise mode. <paramref name="IsReply"/> tells its acknowledgement, null when none is
/// known; <paramref name="Refuses"/> tells an acknowledgement that says no.
/// </summary>
internal sealed record SerialCommand<TMessage>(byte[] Frame, Func<TMessage, bool>? IsReply = null, Func<TMessage, bool>? Refuses = null);

/// <summary>
/// What one model needs. The services are tried in order until one answers a battery question.
/// <see cref="Battery"/> and <see cref="Noise"/> read any message, whether it answers a question or was pushed, and
/// return null for one that isn't theirs. A plan belongs to one link, so it may remember what earlier messages said.
/// </summary>
internal sealed record SerialPlan<TMessage>(
    IReadOnlyList<Guid> Services,
    Func<IFrameReader<TMessage>> Reader,
    IReadOnlyList<SerialQuestion<TMessage>> BatteryQuestions,
    Func<TMessage, DateTimeOffset, IReadOnlyList<BatteryReading>?> Battery)
{
    /// <summary>Sent first and waited for, but the link goes on whatever the answer. Asked again on every refresh.</summary>
    public IReadOnlyList<SerialQuestion<TMessage>> Hello { get; init; } = [];

    public IReadOnlyList<SerialQuestion<TMessage>> NoiseQuestions { get; init; } = [];

    public Func<TMessage, NoiseMode?> Noise { get; init; } = _ => null;

    public IReadOnlyList<NoiseMode> NoiseModes { get; init; } = [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency];

    /// <summary>
    /// The messages that change the noise mode, sent in order; the mode is then read back. Null on models whose command
    /// nobody has published after trying it on real ones: their mode is only shown.
    /// </summary>
    public Func<NoiseMode, IReadOnlyList<SerialCommand<TMessage>>>? SetNoise { get; init; }

    /// <summary>For earbuds that take their time to switch: how long to wait before each time the mode is read back.</summary>
    public IReadOnlyList<TimeSpan> NoiseWaits { get; init; } = NoiseSwitch.UsualWaits;

    /// <summary>Asks the earbuds for their own Bluetooth address: the proof that a device found nearby is the paired one.</summary>
    public SerialQuestion<TMessage>? WhoAreYou { get; init; }

    /// <summary>The address in such an answer, in every byte order it could be in; null when it holds none.</summary>
    public Func<TMessage, IReadOnlyList<ulong>?> Address { get; init; } = _ => null;

    /// <summary>Asks the earbuds to announce their own changes. Sent last; no answer is needed.</summary>
    public IReadOnlyList<byte[]> Listen { get; init; } = [];
}

/// <summary>How sure the driver is that a link leads to the paired earbuds, before it has asked them anything.</summary>
internal enum Ownership
{
    /// <summary>It was opened at the paired address, or the advert named that address.</summary>
    Paired,

    /// <summary>The only one of its model nearby, and close by. Good enough when the earbuds don't tell their address.</summary>
    OnlyOneClose,

    /// <summary>One of several, or far away: it has to tell the paired address.</summary>
    Unknown,
}

internal sealed record SerialWay(IRfcommChannel Channel, Ownership Ownership);

/// <summary>
/// A driver for earbuds that answer simple questions on a Bluetooth serial link: battery first, then the noise mode.
/// Apart from the noise mode, on models that have a <see cref="SerialPlan{TMessage}.SetNoise"/>, it only asks and
/// listens. A model gets only the features its earbuds gave a well-formed answer for, and nothing at all when they
/// don't answer the battery question.
/// </summary>
public abstract class SerialDriver<TMessage> : IEarbudDriver
    where TMessage : class
{
    internal const string ReadOnlyMessage = "Changing this on these earbuds isn't supported yet.";

    internal static readonly Guid SerialPort = Guid.Parse("00001101-0000-1000-8000-00805f9b34fb");

    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(1000);

    private protected SerialDriver()
    {
    }

    public abstract string Id { get; }

    public abstract string DisplayName { get; }

    /// <summary>A new plan for this catalog entry, or null when the driver doesn't know it.</summary>
    private protected abstract SerialPlan<TMessage>? PlanFor(string entryId);

    public virtual TimeSpan? OpenBudget => null;

    /// <summary>Returns the features the earbuds answered for. Never throws except on cancellation.</summary>
    public async Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default)
    {
        if (PlanFor(context.Entry.Id) is not { } first)
        {
            return [];
        }

        await foreach (var way in WaysAsync(context, first, cancellationToken))
        {
            // A plan may remember what was said on its link, so each link gets its own.
            if (await TryAsync(context, PlanFor(context.Entry.Id)!, way, cancellationToken) is { Count: > 0 } features)
            {
                return features;
            }
        }

        return [];
    }

    /// <summary>The links to try, in order. Each is opened when the one before it gave nothing; whoever takes it closes it.</summary>
    private protected virtual async IAsyncEnumerable<SerialWay> WaysAsync(DriverContext context, SerialPlan<TMessage> plan, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var service in plan.Services)
        {
            if (await QuietlyAsync(() => context.Transports.OpenRfcommAsync(service, cancellationToken), cancellationToken) is { } channel)
            {
                yield return new SerialWay(channel, Ownership.Paired);
            }
        }
    }

    /// <summary>Bluetooth errors on the way to a link all just mean there is none; only the caller's own cancel gets through.</summary>
    private protected async Task<T?> QuietlyAsync<T>(Func<Task<T?>> open, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return await open();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            SamaatLog.Info(Id, "The link didn't open", ex);
            return null;
        }
    }

    private async Task<IReadOnlyList<IFeature>> TryAsync(DriverContext context, SerialPlan<TMessage> plan, SerialWay way, CancellationToken cancellationToken)
    {
        FrameLink<TMessage>? link = null;
        try
        {
            link = new FrameLink<TMessage>(way.Channel, plan.Reader(), context.Time, Id);
            link.Attach();
            var features = await IsPairedAsync(link, plan, way.Ownership, context.Transports.Address, cancellationToken)
                ? await ReadAsync(link, plan, cancellationToken)
                : [];
            if (features.Count == 0)
            {
                SamaatLog.Info(Id, "The earbuds sent no battery level");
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
            SamaatLog.Info(Id, "The link didn't answer", ex);
            await DisposeQuietlyAsync(link);
            return [];
        }
    }

    /// <summary>Whether the link leads to the paired earbuds and not to someone else's of the same model.</summary>
    private async Task<bool> IsPairedAsync(FrameLink<TMessage> link, SerialPlan<TMessage> plan, Ownership ownership, ulong? paired, CancellationToken cancellationToken)
    {
        if (ownership == Ownership.Paired)
        {
            return true;
        }

        if (plan.WhoAreYou is { } question
            && question.Frame() is { } frame
            && await link.AskAsync(frame, question.IsReply, ReplyTimeout, cancellationToken) is { } reply
            && plan.Address(reply) is { } addresses)
        {
            var own = paired is { } address && addresses.Contains(address);
            if (!own)
            {
                SamaatLog.Info(Id, "Earbuds of this model are nearby, but they aren't the paired ones");
            }

            return own;
        }

        if (ownership == Ownership.OnlyOneClose)
        {
            return true;
        }

        SamaatLog.Info(Id, "Couldn't tell whether the earbuds nearby are the paired ones, so they were left alone");
        return false;
    }

    private static async Task<IReadOnlyList<IFeature>> ReadAsync(FrameLink<TMessage> link, SerialPlan<TMessage> plan, CancellationToken cancellationToken)
    {
        // One question at a time: some firmware drops a question that arrives before it answered the last one.
        async Task<TMessage?> AskAsync(SerialQuestion<TMessage> question, CancellationToken ct) =>
            question.Frame() is { } frame ? await link.AskAsync(frame, question.IsReply, ReplyTimeout, ct) : null;

        foreach (var hello in plan.Hello)
        {
            await AskAsync(hello, cancellationToken);
        }

        var levels = new Dictionary<BatteryComponent, BatteryReading>();
        foreach (var question in plan.BatteryQuestions)
        {
            var reply = await AskAsync(question, cancellationToken);
            foreach (var reading in reply is null ? [] : plan.Battery(reply, link.Time.GetUtcNow()) ?? [])
            {
                levels[reading.Component] = reading;
            }

            if (reply is null && question == plan.BatteryQuestions[0])
            {
                // Not this protocol, or not on this service: the other questions would only spend the time.
                return [];
            }
        }

        if (levels.Values.All(l => l.Percent is null))
        {
            return [];
        }

        NoiseMode? mode = null;
        foreach (var question in plan.NoiseQuestions)
        {
            if (await AskAsync(question, cancellationToken) is { } reply)
            {
                mode = plan.Noise(reply) ?? mode;
            }
        }

        var noise = mode is { } first && plan.NoiseModes.Contains(first)
            ? new ReportedNoiseMode(plan.NoiseModes, first, ReadOnlyMessage) { Switch = SwitchFor(link, plan) }
            : null;
        var refresh = plan.Hello.Concat(plan.BatteryQuestions).Concat(noise is null ? [] : plan.NoiseQuestions).ToList();
        var battery = new ReportedBattery(
            levels.Keys,
            levels.Values,
            async ct =>
            {
                foreach (var question in refresh)
                {
                    await AskAsync(question, ct);
                }
            },
            link.DisposeAsync);

        link.Message += message =>
        {
            if (plan.Battery(message, link.Time.GetUtcNow()) is { } readings)
            {
                battery.Report(readings);
            }
            else if (plan.Noise(message) is { } reported)
            {
                noise?.Report(reported);
            }
        };
        link.Release();
        foreach (var frame in plan.Listen)
        {
            await link.SendAsync(frame, cancellationToken);
        }

        return noise is null ? [battery] : [battery, noise];
    }

    private static NoiseSwitch? SwitchFor(FrameLink<TMessage> link, SerialPlan<TMessage> plan)
    {
        if (plan.SetNoise is not { } setNoise)
        {
            return null;
        }

        async Task<CommandResult?> SendAsync(NoiseMode mode, CancellationToken ct)
        {
            foreach (var command in setNoise(mode))
            {
                if (command.IsReply is not { } isReply)
                {
                    if (!await link.SendAsync(command.Frame, ct))
                    {
                        return new CommandResult(CommandStatus.Failed, "The earbuds' connection failed.");
                    }
                }
                else if (await link.AskAsync(command.Frame, isReply, ReplyTimeout, ct) is { } reply && command.Refuses?.Invoke(reply) == true)
                {
                    return CommandResult.Rejected("The earbuds refused the change.");
                }
            }

            return null;
        }

        async Task<NoiseMode?> ReadAsync(CancellationToken ct)
        {
            NoiseMode? mode = null;
            foreach (var question in plan.NoiseQuestions)
            {
                if (question.Frame() is { } frame && await link.AskAsync(frame, question.IsReply, ReplyTimeout, ct) is { } reply)
                {
                    mode = plan.Noise(reply) ?? mode;
                }
            }

            return mode;
        }

        return new NoiseSwitch(SendAsync, ReadAsync, link.Time) { Waits = plan.NoiseWaits };
    }

    private static async Task DisposeQuietlyAsync(FrameLink<TMessage>? link)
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

/// <summary>The battery levels these protocols share.</summary>
internal static class Levels
{
    /// <summary>A percent, or one with the top bit set while charging. Anything over 100 (usually FF) means the part isn't reporting.</summary>
    public static BatteryReading Packed(BatteryComponent component, byte raw, DateTimeOffset now) =>
        raw != 0xFF && (raw & 0x7F) <= 100
            ? new(component, raw & 0x7F, now, (raw & 0x80) != 0 ? ChargingState.Charging : ChargingState.Unknown)
            : Absent(component, now);

    /// <summary>A plain percent, where 0 means the part isn't there.</summary>
    public static BatteryReading Plain(BatteryComponent component, byte raw, DateTimeOffset now, ChargingState charging = ChargingState.Unknown) =>
        raw is > 0 and <= 100 ? new(component, raw, now, charging) : Absent(component, now);

    private static BatteryReading Absent(BatteryComponent component, DateTimeOffset now) =>
        new(component, null, now, ChargingState.Unknown, component is BatteryComponent.Left or BatteryComponent.Right ? BudStatus.Disconnected : BudStatus.Unknown);
}
