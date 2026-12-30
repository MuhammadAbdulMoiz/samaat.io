// SPDX-License-Identifier: GPL-3.0-or-later
// Written for Samaat from docs/protocols/sony.md (clean-room: behaviour learned from Gadgetbridge, no code copied).

using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Sony;

/// <summary>
/// Off, noise cancelling and transparency from the noise replies and pushes. Read-only unless the driver allows
/// writes for this model; a change is then read back. It shares the battery feature's session; disposing it
/// only detaches its handler.
/// </summary>
public sealed class SonyNoiseControlFeature : INoiseControlFeature, IAsyncDisposable
{
    private readonly SonySession _session;
    private readonly NoiseSwitch? _switch;
    private readonly Lock _gate = new();
    private NoiseControlState _current;
    private SonyNoiseReport _last;

    internal SonyNoiseControlFeature(SonySession session, SonyNoiseReport first, Func<CancellationToken, Task<NoiseMode?>> read)
    {
        _session = session;
        _switch = session.AllowWrites && (!session.IsV2 || first.TypeV2 == SonyNoiseCommand.TypeV2) ? new NoiseSwitch(SendAsync, read, session.Time) : null;
        _last = first;
        _current = new NoiseControlState(first.Mode);
        _session.Message += OnMessage;
    }

    public NoiseControlOptions Options { get; } = new([NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency]);

    public bool OptionsAreExhaustive => true;

    public CapabilitySource Source => CapabilitySource.RuntimeQuery;

    public Verification Verification => Verification.Unverified;

    public CapabilityAccess Access => _switch is null ? CapabilityAccess.ReadOnly : CapabilityAccess.ReadWrite;

    public TimeSpan CommandTimeout => _switch?.Timeout ?? CommandRunner.DefaultTimeout;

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

    public Task<CommandResult> SetModeAsync(NoiseMode mode, CancellationToken cancellationToken = default) =>
        Options.ValidateMode(mode) is { } invalid ? Task.FromResult(invalid)
        : _switch?.ToAsync(mode, cancellationToken) ?? Task.FromResult(CommandResult.Unsupported(SonyDriver.ReadOnlyMessage));

    public Task<CommandResult> SetAncLevelAsync(int level, CancellationToken cancellationToken = default) =>
        Task.FromResult(Options.ValidateAncLevel(level) ?? CommandResult.Unsupported());

    public Task<CommandResult> SetAmbientLevelAsync(int level, CancellationToken cancellationToken = default) =>
        Task.FromResult(Options.ValidateAmbientLevel(level) ?? CommandResult.Unsupported());

    public Task<CommandResult> SetWindReductionAsync(bool enabled, CancellationToken cancellationToken = default) =>
        Task.FromResult(CommandResult.Unsupported("Wind reduction isn't available on this device."));

    public Task<CommandResult> SetConversationAwarenessAsync(bool enabled, CancellationToken cancellationToken = default) =>
        Task.FromResult(CommandResult.Unsupported("Conversation awareness isn't available on this device."));

    public ValueTask DisposeAsync()
    {
        _session.Message -= OnMessage;
        return ValueTask.CompletedTask;
    }

    private async Task<CommandResult?> SendAsync(NoiseMode mode, CancellationToken cancellationToken)
    {
        SonyNoiseReport last;
        lock (_gate)
        {
            last = _last;
        }

        // The ACK only says the bytes arrived; a missing one doesn't mean the change was refused.
        var sent = await _session.SendCommandAsync(_session.IsV2 ? SonyNoiseCommand.V2(mode, last) : SonyNoiseCommand.V1(mode, last), cancellationToken);
        return sent.Status == CommandStatus.Failed ? sent : null;
    }

    private void OnMessage(byte[] payload)
    {
        if (SonyNoiseReport.TryParse(payload, _session.IsV2) is not { } report)
        {
            return;
        }

        lock (_gate)
        {
            // Outside ambient sound some headsets report a level of 0; the one used last is kept for the next time.
            _last = report.AmbientLevel == 0 ? report with { AmbientLevel = _last.AmbientLevel } : report;
        }

        Apply(report.Mode);
    }

    private void Apply(NoiseMode mode)
    {
        NoiseControlState state;
        lock (_gate)
        {
            if (_current.Mode == mode)
            {
                return;
            }

            state = _current = _current with { Mode = mode };
        }

        Changed?.Invoke(this, state);
    }
}
