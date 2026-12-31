using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Devices;
using Samaat.Simulator;

namespace Samaat.App.Tests;

/// <summary>
/// The clock the docs screenshots run on: still at one instant, so "Updated" ages, event times and the simulator's
/// battery levels (it drains on a timer) are the same on every run. Commands get no simulated latency, since their
/// delays would wait on this clock, which never moves.
/// </summary>
internal static class ScreenshotClock
{
    public static readonly DateTimeOffset Instant = new(2026, 11, 2, 9, 41, 0, TimeSpan.Zero);

    public static FakeTimeProvider Create() => new(Instant);

    /// <summary>A made-up day for the simulated earbuds (used, charged, used again), so the docs show the battery line drawn.</summary>
    public static void SaveHistory(string folder)
    {
        var clock = new HandClock();
        var history = new BatteryHistory(Path.Combine(folder, "battery-history.json"), clock);
        void Run(string id, double hoursAgo, double hours, int from, int to, bool charging = false)
        {
            for (var minute = 0; minute <= hours * 60; minute += 2)
            {
                clock.Now = Instant.AddHours(-hoursAgo).AddMinutes(minute);
                history.Add(id, (int)Math.Round(from + (to - from) * minute / (hours * 60)), charging);
            }
        }

        Run("sim-buds-pro", 9, 1.6, 71, 52);
        Run("sim-buds-pro", 6.2, 0.8, 52, 100, charging: true);
        Run("sim-buds-pro", 2.4, 2.38, 100, 81);
        Run("sim-buds-lite", 5, 4.98, 78, 17);
        history.Save();
    }

    public static IReadOnlyList<IDeviceSource> Sources(TimeProvider clock) =>
        [new SimulatorDeviceSource(TimeSpan.FromSeconds(2), clock, commandLatency: TimeSpan.Zero)];

    /// <summary>Set by hand, backwards too (FakeTimeProvider only goes forward).</summary>
    private sealed class HandClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
