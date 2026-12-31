using Samaat.Core.Devices;
using Samaat.Transport;

namespace Samaat.Core.Drivers;

/// <summary>What a driver gets when it opens a device.</summary>
public sealed record DriverContext(DeviceSignals Signals, CatalogEntry Entry, IDeviceTransports Transports, TimeProvider Time);

/// <summary>
/// A vendor protocol family. It turns transports into feature modules (battery, noise control, ...).
/// The UI discovers what it can show from those features, so adding a driver needs no UI changes.
/// </summary>
public interface IEarbudDriver
{
    /// <summary>Matches <see cref="CatalogEntry.Driver"/>.</summary>
    string Id { get; }

    string DisplayName { get; }

    /// <summary>True when the driver's features re-open their own session after the earbuds return (on RefreshAsync). False: the platform rebuilds the device on reconnect.</summary>
    bool ReconnectsItself => false;

    /// <summary>How long opening may take, for a driver that first has to look for the earbuds. Null: the platform's own limit.</summary>
    TimeSpan? OpenBudget => null;

    Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default);
}

public enum DriverResolutionKind
{
    /// <summary>Not in the catalog: only standard and OS-level information.</summary>
    Generic,

    /// <summary>A known model whose driver isn't implemented and no protocol driver matches it.</summary>
    KnownModelNoDriver,

    /// <summary>A known model with its own driver, or with a matching protocol driver (generic entry) when it has none.</summary>
    Driver,
}

public sealed record DriverResolution(DriverResolutionKind Kind, CatalogEntry? Entry, IEarbudDriver? Driver, bool ProtocolFallback = false)
{
    public string Description => Kind switch
    {
        DriverResolutionKind.Driver => $"{Entry!.DisplayName} · {Driver!.DisplayName} driver",
        DriverResolutionKind.KnownModelNoDriver => $"Recognised as {Entry!.DisplayName}; its Samaat adapter is not built yet",
        _ => "Not in Samaat's device catalog; using standard Bluetooth information",
    };
}

/// <summary>Picks the catalog entry and driver for a device.</summary>
public sealed class DriverRegistry(DeviceCatalog catalog)
{
    private readonly Dictionary<string, IEarbudDriver> _drivers = new(StringComparer.OrdinalIgnoreCase);

    public DeviceCatalog Catalog { get; } = catalog;

    public IReadOnlyCollection<IEarbudDriver> Drivers => _drivers.Values;

    public void Register(IEarbudDriver driver)
    {
        if (!_drivers.TryAdd(driver.Id, driver))
        {
            throw new ArgumentException($"A driver with id '{driver.Id}' is already registered.", nameof(driver));
        }
    }

    public DriverResolution Resolve(DeviceSignals signals)
    {
        var entry = Catalog.Match(signals);
        if (entry is null)
        {
            return new DriverResolution(DriverResolutionKind.Generic, null, null);
        }

        // The best protocol driver the signals match, whatever the model says.
        var protocolDriver = Catalog.Entries
            .Where(e => e.Generic && _drivers.ContainsKey(e.Driver))
            .Select(e => (e.Driver, Score: e.Match.Score(signals)))
            .Where(x => x.Score is not null)
            .OrderByDescending(x => x.Score)
            .Select(x => _drivers[x.Driver])
            .FirstOrDefault();

        if (_drivers.TryGetValue(entry.Driver, out var driver))
        {
            // An unverified model's own driver may give nothing on real earbuds; the protocol driver is then the second try.
            var useBoth = !entry.Generic && !entry.Verified && protocolDriver is not null && protocolDriver != driver;
            return new DriverResolution(DriverResolutionKind.Driver, entry, useBoth ? new DriverWithFallback(driver, protocolDriver!) : driver);
        }

        // A model with no driver of its own gets the protocol driver; the model entry keeps the identity.
        return protocolDriver is null
            ? new DriverResolution(DriverResolutionKind.KnownModelNoDriver, entry, null)
            : new DriverResolution(DriverResolutionKind.Driver, entry, protocolDriver, ProtocolFallback: true);
    }
}

/// <summary>Optional feature every device source should provide: what was observed and how it was resolved.</summary>
public interface IDeviceDiagnostics : IFeature
{
    DeviceSignals Signals { get; }

    DriverResolution Resolution { get; }

    /// <summary>The driver didn't open and gets another try by itself (<see cref="DriverRetrySchedule"/>).</summary>
    bool RetryComing => false;
}

public sealed record DeviceDiagnostics(DeviceSignals Signals, DriverResolution Resolution) : IDeviceDiagnostics
{
    private volatile bool _retryComing;

    public bool RetryComing
    {
        get => _retryComing;
        internal set => _retryComing = value;
    }
}
