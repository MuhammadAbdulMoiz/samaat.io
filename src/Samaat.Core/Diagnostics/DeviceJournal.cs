namespace Samaat.Core.Diagnostics;

public enum DeviceEventKind
{
    /// <summary>What Samaat tried and what went wrong: identification, driver open, reconnects, failed commands.</summary>
    Diagnostic,

    /// <summary>What the device reported: battery, noise mode, audio source. Frequent, so kept apart.</summary>
    Reading,
}

/// <param name="Text">Plain words, for the screen.</param>
/// <param name="Detail">The exception's type and message, for the copied report only.</param>
public sealed record DeviceEvent(DateTimeOffset Time, LogLevel Level, string Text, string? Detail = null);

/// <summary>
/// A bounded, in-memory history per device, so a rebuilt device keeps its story. Recording is a lock and a queue
/// append: no I/O, no callbacks, and it never throws, so it can't slow or break a Bluetooth operation. Readers pull
/// (<see cref="Version"/> then <see cref="For"/>); nothing is pushed.
/// </summary>
public sealed class DeviceJournal(TimeProvider? time = null)
{
    public const int MaxDiagnostics = 100;
    public const int MaxReadings = 50;
    public const int MaxDevices = 32;
    public const int MaxTextLength = 300;

    private static readonly AsyncLocal<(DeviceJournal Journal, string DeviceId)?> Current = new();

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _devices = [];
    private long _clock;

    /// <summary>The app's journal. Tests make their own.</summary>
    public static DeviceJournal Shared { get; } = new();

    public void Record(string deviceId, LogLevel level, string text, DeviceEventKind kind = DeviceEventKind.Diagnostic, Exception? error = null)
    {
        try
        {
            if (string.IsNullOrEmpty(deviceId) || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var detail = error is null ? null : Shorten($"{error.GetType().Name}: {error.Message}");
            var entry = new DeviceEvent(_time.GetUtcNow(), level, Shorten(text), detail);
            lock (_gate)
            {
                if (!_devices.TryGetValue(deviceId, out var device))
                {
                    if (_devices.Count >= MaxDevices)
                    {
                        _devices.Remove(_devices.MinBy(p => p.Value.Touched).Key);
                    }

                    _devices[deviceId] = device = new Entry();
                }

                device.Touched = ++_clock;
                device.Version++;
                var (events, max) = kind == DeviceEventKind.Reading ? (device.Readings, MaxReadings) : (device.Diagnostics, MaxDiagnostics);
                events.Enqueue(entry);
                if (events.Count > max)
                {
                    events.Dequeue();
                }
            }
        }
        catch (Exception)
        {
            // Diagnostics must never break what they describe.
        }
    }

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<DeviceEvent> For(string deviceId, DeviceEventKind kind = DeviceEventKind.Diagnostic)
    {
        lock (_gate)
        {
            return _devices.TryGetValue(deviceId, out var device)
                ? [.. kind == DeviceEventKind.Reading ? device.Readings : device.Diagnostics]
                : [];
        }
    }

    /// <summary>Changes whenever something is recorded for the device, so a reader can skip an unchanged history.</summary>
    public long Version(string deviceId)
    {
        lock (_gate)
        {
            return _devices.TryGetValue(deviceId, out var device) ? device.Version : 0;
        }
    }

    /// <summary>
    /// Until disposed, log lines written on this async flow are also recorded for the device. That is how a driver's
    /// own messages reach the device's history without the driver knowing which device it serves.
    /// </summary>
    public IDisposable Scope(string deviceId)
    {
        var previous = Current.Value;
        Current.Value = (this, deviceId);
        return new Restore(previous);
    }

    /// <summary>Called by <see cref="SamaatLog"/> for every line.</summary>
    internal static void Capture(LogLevel level, string source, string message, Exception? error)
    {
        if (Current.Value is { } scope)
        {
            scope.Journal.Record(scope.DeviceId, level, $"{source}: {message}", error: error);
        }
    }

    private static string Shorten(string text)
    {
        text = text.ReplaceLineEndings(" ");
        if (text.Length <= MaxTextLength)
        {
            return text;
        }

        // Before the cut: half an address or a name would no longer be recognised when the report is redacted.
        text = DiagnosticRedactor.Redact(text);
        return text.Length > MaxTextLength ? text[..MaxTextLength] + "…" : text;
    }

    private sealed class Entry
    {
        public Queue<DeviceEvent> Diagnostics { get; } = new();

        public Queue<DeviceEvent> Readings { get; } = new();

        public long Version { get; set; }

        public long Touched { get; set; }
    }

    private sealed class Restore((DeviceJournal, string)? previous) : IDisposable
    {
        public void Dispose() => Current.Value = previous;
    }
}
