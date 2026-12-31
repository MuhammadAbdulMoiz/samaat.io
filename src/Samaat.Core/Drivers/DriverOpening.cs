using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;

namespace Samaat.Core.Drivers;

/// <summary>One try at opening a device's driver, the same on every platform.</summary>
public static class DriverOpening
{
    /// <summary>
    /// Opens the driver and records in the device's history how it went. A driver that runs out of time or throws gives
    /// nothing, so the device keeps its place in the list with what the operating system knows, and can be tried again.
    /// Only the <paramref name="caller"/>'s own cancel gets through.
    /// </summary>
    /// <param name="budget">Expires when the driver should give up.</param>
    public static async Task<IReadOnlyList<IFeature>> OpenAsync(
        IEarbudDriver driver, DriverContext context, string deviceId, CancellationToken budget, CancellationToken caller, DeviceJournal? journal = null)
    {
        journal ??= DeviceJournal.Shared;
        var started = context.Time.GetTimestamp();
        try
        {
            var opened = await driver.OpenAsync(context, budget);
            journal.Record(deviceId, opened.Count > 0 ? LogLevel.Info : LogLevel.Warning,
                DriverOutcome.Describe(driver.DisplayName, opened, context.Time.GetElapsedTime(started)));
            return opened;
        }
        catch (Exception ex) when (!caller.IsCancellationRequested)
        {
            var what = ex is OperationCanceledException ? "ran out of time" : "failed";
            journal.Record(deviceId, LogLevel.Warning,
                $"The {driver.DisplayName} driver {what} ({DriverOutcome.Seconds(context.Time.GetElapsedTime(started))})", error: ex);
            return [];
        }
    }
}
