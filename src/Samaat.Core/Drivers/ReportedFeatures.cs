using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.NoiseControl;

namespace Samaat.Core.Drivers;

/// <summary>
/// The battery of a device that answers when asked and reports changes by itself. The driver parses the messages and
/// calls <see cref="Report"/>; a component a report leaves out keeps its last reading. It owns the link: disposing it
/// runs <c>close</c> once.
/// </summary>
public sealed class ReportedBattery : IBatteryFeature, IAsyncDisposable
{
    private readonly Func<CancellationToken, Task> _refresh;
    private readonly Func<ValueTask> _close;
    private readonly Lock _gate = new();
    private BatteryState _current;
    private int _disposed;

    public ReportedBattery(IEnumerable<BatteryComponent> components, IEnumerable<BatteryReading> first, Func<CancellationToken, Task> refresh, Func<ValueTask> close)
    {
        Components = components.ToHashSet();
        _current = BatteryState.Empty.With(first.Where(r => Components.Contains(r.Component)));
        _refresh = refresh;
        _close = close;
    }

    public IReadOnlySet<BatteryComponent> Components { get; }

    public bool ComponentsAreExhaustive => true;

    public CapabilitySource Source => CapabilitySource.RuntimeQuery;

    public Verification Verification => Verification.Unverified;

    public BatteryState Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public event EventHandler<BatteryState>? Changed;

    public void Report(IEnumerable<BatteryReading> readings)
    {
        var known = readings.Where(r => Components.Contains(r.Component)).ToList();
        if (known.Count == 0)
        {
            return;
        }

        BatteryState updated;
        lock (_gate)
        {
            updated = _current = _current.With(known);
        }

        Changed?.Invoke(this, updated);
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default) => _refresh(cancellationToken);

    public ValueTask DisposeAsync() => Interlocked.Exchange(ref _disposed, 1) == 0 ? _close() : ValueTask.CompletedTask;
}

/// <summary>
/// The current noise mode of a device that answers when asked. With a <see cref="Switch"/> the mode can be changed, and
/// what is shown stays what the device reports; without one every setter answers with the reason and sends nothing.
/// </summary>
public sealed class ReportedNoiseMode(IReadOnlyList<NoiseMode> modes, NoiseMode first, string readOnlyMessage) : INoiseControlFeature
{
    private readonly Lock _gate = new();
    private NoiseControlState _current = new(first);

    public NoiseControlOptions Options { get; } = new(modes);

    /// <summary>False when the device has more modes than Samaat can name.</summary>
    public bool OptionsAreExhaustive { get; init; } = true;

    /// <summary>Null when Samaat can't change this device's mode.</summary>
    public NoiseSwitch? Switch { get; init; }

    public TimeSpan CommandTimeout => Switch?.Timeout ?? CommandRunner.DefaultTimeout;

    public CapabilitySource Source => CapabilitySource.RuntimeQuery;

    public Verification Verification => Verification.Unverified;

    public CapabilityAccess Access => Switch is null ? CapabilityAccess.ReadOnly : CapabilityAccess.ReadWrite;

    public NoiseControlState Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public event EventHandler<NoiseControlState>? Changed;

    public void Report(NoiseMode mode)
    {
        NoiseControlState state;
        lock (_gate)
        {
            if (_current.Mode == mode || !Options.Supports(mode))
            {
                return;
            }

            state = _current = _current with { Mode = mode };
        }

        Changed?.Invoke(this, state);
    }

    public Task<CommandResult> SetModeAsync(NoiseMode mode, CancellationToken cancellationToken = default) =>
        Options.ValidateMode(mode) is { } invalid ? Task.FromResult(invalid) : Switch?.ToAsync(mode, cancellationToken) ?? ReadOnly();

    public Task<CommandResult> SetAncLevelAsync(int level, CancellationToken cancellationToken = default) => ReadOnly();

    public Task<CommandResult> SetAmbientLevelAsync(int level, CancellationToken cancellationToken = default) => ReadOnly();

    public Task<CommandResult> SetWindReductionAsync(bool enabled, CancellationToken cancellationToken = default) => ReadOnly();

    public Task<CommandResult> SetConversationAwarenessAsync(bool enabled, CancellationToken cancellationToken = default) => ReadOnly();

    private Task<CommandResult> ReadOnly() => Task.FromResult(CommandResult.Unsupported(readOnlyMessage));
}
