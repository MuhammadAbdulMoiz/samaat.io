using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Drivers;

namespace Samaat.Core.Tests;

/// <summary>A driver that didn't open while the earbuds stay connected gets a few more tries by itself.</summary>
public sealed class DriverRetryScheduleTests : IDisposable
{
    private readonly FakeTimeProvider _time = new();
    private readonly DeviceJournal _journal;
    private readonly DriverRetrySchedule _schedule;
    private int _raised;

    public DriverRetryScheduleTests()
    {
        _journal = new DeviceJournal(_time);
        _schedule = new DriverRetrySchedule(_time, () => _raised++, _journal);
    }

    public void Dispose() => _schedule.Dispose();

    private static FakeDevice Device(SupportTier tier = SupportTier.Basic, string id = "buds", bool fallback = false, DriverResolutionKind kind = DriverResolutionKind.Driver) =>
        new(new FakeBattery([BatteryComponent.Combined], true),
            extraFeatures: [new DeviceDiagnostics(new DeviceSignals("Buds"), new DriverResolution(kind, null, null, fallback))])
        {
            Identity = new DeviceIdentity(id, "Fake Buds", Tier: tier),
        };

    /// <summary>What a platform does on each try: builds the device again and hands it over.</summary>
    private FakeDevice Try(FakeDevice device)
    {
        _schedule.Track(device.Identity.Id, device);
        return device;
    }

    private static void Drop(FakeDevice device)
    {
        device.Connection = ConnectionState.Disconnected;
        device.RaiseConnectionChanged();
    }

    [Fact]
    public void AFailedFirstTry_IsTriedAgainAFewSecondsLater()
    {
        var device = Try(Device());
        Assert.True(DriverRetry.IsRetrying(device));

        _time.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(0, _raised);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _raised);
        Assert.Equal(["buds"], _schedule.TakeRound()!);
    }

    [Fact]
    public void TheTriesAreFewAndFurtherApart_ThenItStops()
    {
        var waits = new List<double>();
        var device = Try(Device());
        while (DriverRetry.IsRetrying(device) && waits.Count < 10)
        {
            var before = _raised;
            var started = _time.GetUtcNow();
            while (_raised == before)
            {
                _time.Advance(TimeSpan.FromSeconds(1));
            }

            waits.Add((_time.GetUtcNow() - started).TotalSeconds);
            _schedule.TakeRound();
            device = Try(Device());
        }

        Assert.Equal([5, 15, 45], waits);
        Assert.True(DriverRetry.GaveUp(device));

        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(3, _raised);
    }

    [Fact]
    public void ADriverThatOpens_EndsTheTries()
    {
        Try(Device());
        _time.Advance(TimeSpan.FromSeconds(5));
        _schedule.TakeRound();

        var working = Try(Device(SupportTier.Full));
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(1, _raised);
        Assert.False(DriverRetry.IsRetrying(working));
        Assert.False(DriverRetry.GaveUp(working));
    }

    [Fact]
    public void Disconnecting_EndsTheTries_AndTheNextConnectionStartsOver()
    {
        Try(Device());
        _time.Advance(TimeSpan.FromSeconds(5));
        var second = Try(Device());

        Drop(second);
        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(1, _raised);
        Assert.False(DriverRetry.IsRetrying(second));

        Try(Device());
        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(2, _raised);
    }

    [Fact]
    public void ADisconnectedDevice_IsNotTried()
    {
        var device = Device();
        device.Connection = ConnectionState.Disconnected;
        Try(device);

        _time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, _raised);
        Assert.Empty(_journal.For("buds"));
    }

    [Theory]
    [InlineData(DriverResolutionKind.Generic, false)]
    [InlineData(DriverResolutionKind.KnownModelNoDriver, false)]
    [InlineData(DriverResolutionKind.Driver, true)]
    public void EarbudsWithoutADriverOfTheirOwn_AreNotTried(DriverResolutionKind kind, bool fallback)
    {
        var device = Try(Device(kind: kind, fallback: fallback));
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, _raised);
        Assert.False(DriverRetry.IsRetrying(device));
        Assert.False(DriverRetry.GaveUp(device));
    }

    [Fact]
    public void ARefreshWhileATryIsWaiting_ReplacesIt()
    {
        Try(Device());
        _time.Advance(TimeSpan.FromSeconds(3));
        Try(Device()); // the person pressed Refresh; it failed too

        _time.Advance(TimeSpan.FromSeconds(14));
        Assert.Equal(0, _raised);
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _raised);
    }

    [Fact]
    public void ATryThatEndsWithoutADevice_StillCounts_AndTheNextOneComes()
    {
        Try(Device());
        _time.Advance(TimeSpan.FromSeconds(5));
        _schedule.TakeRound();
        _schedule.Track("buds", null);

        _time.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(2, _raised);

        _schedule.TakeRound();
        _schedule.Track("buds", null);
        _time.Advance(TimeSpan.FromSeconds(45));
        _schedule.TakeRound();
        _schedule.Track("buds", null);
        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(3, _raised);
    }

    [Fact]
    public void AnUnknownDeviceThatFailsToBuild_IsLeftAlone()
    {
        _schedule.Track("mouse", null);
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, _raised);
    }

    [Fact]
    public void AForgottenDevice_IsNotTried()
    {
        Try(Device());
        _schedule.Forget("buds");
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, _raised);
    }

    [Fact]
    public void Disposed_NothingIsTried()
    {
        Try(Device());
        _schedule.Dispose();
        _time.Advance(TimeSpan.FromHours(1));
        Try(Device());
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, _raised);
    }

    [Fact]
    public void TwoDevicesDueTogether_ShareOneRound()
    {
        Try(Device(id: "a"));
        Try(Device(id: "b"));
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(1, _raised);
        Assert.Equal(["a", "b"], _schedule.TakeRound()!.Order());
        Assert.Null(_schedule.TakeRound());
    }

    [Fact]
    public void ARound_LeavesTheOtherDevicesAlone()
    {
        var due = Device(id: "a");
        var other = Device(id: "b");
        var working = Device(SupportTier.Full, "c");
        IReadOnlySet<string> round = new HashSet<string> { "a" };

        Assert.False(DriverRetry.CanReuse(due, round));
        Assert.True(DriverRetry.CanReuse(other, round));
        Assert.True(DriverRetry.CanReuse(working, round));

        // A refresh the person asked for looks at everything again.
        Assert.False(DriverRetry.CanReuse(other, null));
        Assert.True(DriverRetry.CanReuse(working, null));
    }

    [Fact]
    public void TheHistorySaysWhatComesNext()
    {
        Try(Device());
        Assert.Equal("Samaat tries again by itself in 5 seconds (try 2 of 4)", _journal.For("buds")[^1].Text);

        foreach (var seconds in new[] { 5, 15, 45 })
        {
            _time.Advance(TimeSpan.FromSeconds(seconds));
            Try(Device());
        }

        Assert.Equal("Samaat stopped trying by itself after 4 tries. Refreshing the devices or reconnecting the earbuds tries again", _journal.For("buds")[^1].Text);
    }
}
