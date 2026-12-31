using Samaat.Core.Battery;
using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Drivers;
using Samaat.Transport;

namespace Samaat.Core.Tests;

/// <summary>Whatever a driver does while opening, the device stays and its history says how the try ended.</summary>
public class DriverOpeningTests
{
    private readonly DeviceJournal _journal = new();

    private sealed class Driver(Func<CancellationToken, Task<IReadOnlyList<IFeature>>> open) : IEarbudDriver
    {
        public string Id => "acme";

        public string DisplayName => "Acme";

        public Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default) => open(cancellationToken);
    }

    private sealed class NoTransports : IDeviceTransports
    {
        public IGattClient? Gatt => null;

        public Task<IRfcommChannel?> OpenRfcommAsync(Guid serviceUuid, CancellationToken cancellationToken = default) => Task.FromResult<IRfcommChannel?>(null);
    }

    private Task<IReadOnlyList<IFeature>> Open(Func<CancellationToken, Task<IReadOnlyList<IFeature>>> open, CancellationToken budget = default, CancellationToken caller = default)
    {
        var entry = new CatalogEntry("acme.buds", "Acme Buds", "Acme", "acme", new DeviceMatch(NamePattern: "x"), false, [], new HashSet<Capabilities.FeatureId>());
        var context = new DriverContext(new DeviceSignals("Buds"), entry, new NoTransports(), TimeProvider.System);
        return DriverOpening.OpenAsync(new Driver(open), context, "buds", budget, caller, _journal);
    }

    [Fact]
    public async Task ADriverThatOpens_GivesItsFeatures()
    {
        IFeature battery = new FakeBattery([BatteryComponent.Left], true);

        Assert.Equal([battery], await Open(_ => Task.FromResult<IReadOnlyList<IFeature>>([battery])));

        Assert.StartsWith("The Acme driver opened: battery", Assert.Single(_journal.For("buds")).Text);
    }

    [Fact]
    public async Task ADriverThatGivesNothing_IsRecorded()
    {
        Assert.Empty(await Open(_ => Task.FromResult<IReadOnlyList<IFeature>>([])));

        var line = Assert.Single(_journal.For("buds"));
        Assert.Equal(LogLevel.Warning, line.Level);
        Assert.StartsWith("The Acme driver gave nothing", line.Text);
    }

    [Fact]
    public async Task RunningOutOfTime_GivesNothing_InsteadOfLosingTheDevice()
    {
        using var budget = new CancellationTokenSource(20);

        Assert.Empty(await Open(async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return [];
        }, budget.Token));

        var line = Assert.Single(_journal.For("buds"));
        Assert.Equal(LogLevel.Warning, line.Level);
        Assert.StartsWith("The Acme driver ran out of time", line.Text);
    }

    [Fact]
    public async Task ADriverThatThrows_GivesNothing_AndTheReasonIsForTheReportOnly()
    {
        Assert.Empty(await Open(_ => throw new InvalidOperationException("0x80070005")));

        var line = Assert.Single(_journal.For("buds"));
        Assert.StartsWith("The Acme driver failed", line.Text);
        Assert.DoesNotContain("0x80070005", line.Text);
        Assert.Contains("0x80070005", line.Detail);
    }

    [Fact]
    public async Task TheCallersOwnCancel_GetsThrough()
    {
        using var caller = new CancellationTokenSource();
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Open(ct => Task.FromCanceled<IReadOnlyList<IFeature>>(ct), caller.Token, caller.Token));
    }
}
