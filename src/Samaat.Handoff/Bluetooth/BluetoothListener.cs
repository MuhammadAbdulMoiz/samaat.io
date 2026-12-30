using Samaat.Core.Diagnostics;

namespace Samaat.Handoff.Bluetooth;

/// <summary>
/// Keeps this side's Bluetooth service on offer while it's wanted and Bluetooth is usable, and picks it up again when
/// Bluetooth comes back. Offering costs nothing while nobody connects.
/// </summary>
internal sealed class BluetoothListener : IAsyncDisposable
{
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromSeconds(30);

    private readonly IBluetoothLink _link;
    private readonly Func<bool> _wanted;
    private readonly Action<BluetoothConnection> _connected;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _disposed = new();
    private CancellationTokenSource? _listening;
    private Task _loop = Task.CompletedTask;

    public BluetoothListener(IBluetoothLink link, Func<bool> wanted, Action<BluetoothConnection> connected, TimeProvider time)
    {
        _link = link;
        _wanted = wanted;
        _connected = connected;
        _time = time;
        _link.Changed += OnLinkChanged;
    }

    public bool IsListening
    {
        get
        {
            lock (_gate)
            {
                return _listening is not null;
            }
        }
    }

    /// <summary>Call when what <c>wanted</c> looks at has changed.</summary>
    public void Update()
    {
        var wanted = _wanted() && _link.Blocker is null;
        lock (_gate)
        {
            if (_disposed.IsCancellationRequested)
            {
                return;
            }

            if (wanted && _listening is null)
            {
                var listening = _listening = CancellationTokenSource.CreateLinkedTokenSource(_disposed.Token);
                var previous = _loop;
                _loop = Task.Run(() => RunAsync(previous, listening));
            }
            else if (!wanted && _listening is { } running)
            {
                _listening = null;
                running.Cancel();
            }
        }
    }

    private async Task RunAsync(Task previous, CancellationTokenSource listening)
    {
        var ct = listening.Token;
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        try
        {
            while (!ct.IsCancellationRequested && _link.Blocker is null)
            {
                try
                {
                    await _link.ListenAsync(_connected, ct);
                }
                catch (IOException ex)
                {
                    SamaatLog.Info("Phone link", "Couldn't listen over Bluetooth", ex);
                }

                // A service that ends at once (another app holds it, the radio is restarting) mustn't be retried in a tight loop.
                await Task.Delay(RetryAfterFailure, _time, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Not wanted any more, or disposed.
        }
        catch (Exception ex)
        {
            SamaatLog.Warn("Phone link", "Listening over Bluetooth stopped", ex);
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_listening, listening))
                {
                    _listening = null;
                }
            }

            listening.Dispose();
        }
    }

    private void OnLinkChanged(object? sender, EventArgs e) => Update();

    public async ValueTask DisposeAsync()
    {
        _link.Changed -= OnLinkChanged;
        await _disposed.CancelAsync();
        Task loop;
        lock (_gate)
        {
            _listening = null;
            loop = _loop;
        }

        await loop.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _disposed.Dispose();
    }
}
