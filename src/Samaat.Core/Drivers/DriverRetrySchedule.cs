using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;

namespace Samaat.Core.Drivers;

/// <summary>
/// Gives a model's own driver a few more tries while its earbuds stay connected, without anyone pressing Refresh. The
/// platform calls <see cref="Track"/> after each try and looks again when <paramref name="raise"/> is called.
/// </summary>
/// <remarks>
/// The tries are few and further and further apart, so earbuds that never answer aren't kept busy and another app that
/// holds the connection isn't fought over. They end when the driver opens or the earbuds disconnect, and start over on
/// the next connection (<see cref="DriverRetry.WatchForReconnect"/>).
/// </remarks>
public sealed class DriverRetrySchedule(TimeProvider time, Action raise, DeviceJournal? journal = null) : IDisposable
{
    /// <summary>How long to wait after each failed try. When they are used up, Samaat stops trying by itself.</summary>
    public static IReadOnlyList<TimeSpan> Waits { get; } = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(45)];

    private readonly DeviceJournal _journal = journal ?? DeviceJournal.Shared;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _entries = [];
    private readonly HashSet<string> _due = [];
    private bool _disposed;

    /// <summary>
    /// How a try ended. <paramref name="device"/> is null when the device couldn't be built at all, which counts as a
    /// failed try for earbuds that were being tried and is ignored for anything else.
    /// </summary>
    public void Track(string deviceId, IEarbudDevice? device)
    {
        lock (_gate)
        {
            var failures = Remove(deviceId)?.Failures;
            if (_disposed || (device is null ? failures is null : !DriverRetry.NeedsDriverRetry(device)))
            {
                return;
            }

            var entry = new Entry(this, deviceId, device, (failures ?? 0) + 1);
            _entries[deviceId] = entry;
            if (!entry.Watch())
            {
                // Not connected: connecting is what gives the driver its next try.
                Remove(deviceId);
                return;
            }

            if (entry.Failures > Waits.Count)
            {
                _journal.Record(deviceId, LogLevel.Info, $"Samaat stopped trying by itself after {entry.Failures} tries. Refreshing the devices or reconnecting the earbuds tries again");
                return;
            }

            var wait = Waits[entry.Failures - 1];
            _journal.Record(deviceId, LogLevel.Info, $"Samaat tries again by itself in {wait.TotalSeconds:0} seconds (try {entry.Failures + 1} of {Waits.Count + 1})");
            entry.Start(time, wait);
        }
    }

    /// <summary>
    /// The devices whose next try is due, or null when nobody's is and the round is an ordinary one. Call it once at the
    /// start of each round, so a try for one pair doesn't disturb the others (<see cref="DriverRetry.CanReuse(IEarbudDevice, IReadOnlySet{string})"/>).
    /// </summary>
    public IReadOnlySet<string>? TakeRound()
    {
        lock (_gate)
        {
            if (_due.Count == 0)
            {
                return null;
            }

            var round = _due.ToHashSet();
            _due.Clear();
            return round;
        }
    }

    /// <summary>The device is no longer paired.</summary>
    public void Forget(string deviceId)
    {
        lock (_gate)
        {
            Remove(deviceId);
            _due.Remove(deviceId);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            foreach (var id in _entries.Keys.ToList())
            {
                Remove(id);
            }

            _due.Clear();
        }
    }

    private Entry? Remove(string deviceId)
    {
        if (_entries.Remove(deviceId, out var entry))
        {
            entry.Stop();
        }

        return entry;
    }

    private void OnDue(Entry entry)
    {
        bool first;
        lock (_gate)
        {
            if (!IsCurrent(entry))
            {
                return;
            }

            // A round that is already on its way takes this device along.
            first = _due.Count == 0;
            _due.Add(entry.DeviceId);
        }

        if (first)
        {
            raise();
        }
    }

    private void OnConnectionChanged(Entry entry)
    {
        lock (_gate)
        {
            if (IsCurrent(entry) && !entry.IsConnected)
            {
                Remove(entry.DeviceId);
                _due.Remove(entry.DeviceId);
            }
        }
    }

    private bool IsCurrent(Entry entry) => _entries.TryGetValue(entry.DeviceId, out var current) && ReferenceEquals(current, entry);

    private sealed class Entry(DriverRetrySchedule owner, string deviceId, IEarbudDevice? device, int failures)
    {
        private readonly DeviceDiagnostics? _diagnostics = device?.GetFeature<DeviceDiagnostics>();
        private ITimer? _timer;

        public string DeviceId => deviceId;

        /// <summary>Failed tries since the earbuds connected.</summary>
        public int Failures => failures;

        public bool IsConnected => device is null || device.Connection == ConnectionState.Connected;

        /// <summary>False when the earbuds aren't connected. Subscribes first, so a disconnect in between isn't missed.</summary>
        public bool Watch()
        {
            if (device is not null)
            {
                device.ConnectionChanged += OnChanged;
            }

            return IsConnected;
        }

        public void Start(TimeProvider time, TimeSpan wait)
        {
            if (_diagnostics is not null)
            {
                _diagnostics.RetryComing = true;
            }

            _timer = time.CreateTimer(_ => owner.OnDue(this), null, wait, Timeout.InfiniteTimeSpan);
        }

        public void Stop()
        {
            _timer?.Dispose();
            if (_diagnostics is not null)
            {
                _diagnostics.RetryComing = false;
            }

            if (device is not null)
            {
                device.ConnectionChanged -= OnChanged;
            }
        }

        private void OnChanged(object? sender, EventArgs e) => owner.OnConnectionChanged(this);
    }
}
