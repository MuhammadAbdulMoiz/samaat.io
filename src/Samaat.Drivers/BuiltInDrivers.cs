using Samaat.Core.Drivers;
using Samaat.Protocols.Bose;
using Samaat.Protocols.FastPair;
using Samaat.Protocols.Huawei;
using Samaat.Protocols.Jieli;
using Samaat.Protocols.Samsung;
using Samaat.Protocols.Nothing;
using Samaat.Protocols.Oppo;
using Samaat.Protocols.Serial;
using Samaat.Protocols.Soundcore;
using Samaat.Protocols.Sony;

namespace Samaat.Drivers;

/// <summary>
/// The drivers Samaat ships, in one place. A new vendor protocol is registered here and nowhere else:
/// every composition root (app, CLI, tests) builds its <see cref="DriverRegistry"/> through this class.
/// </summary>
public static class BuiltInDrivers
{
    /// <summary>
    /// A fresh instance of every shipped driver. Drivers hold no shared state, but each registry gets its own.
    /// The owner decided on Dec 30, 2026 that the noise mode may be changed on every model whose command is known
    /// (docs/decisions/2026-12-30-noise-switching.md). Everything else stays read-only until it is checked on hardware.
    /// </summary>
    public static IReadOnlyList<IEarbudDriver> Create() =>
    [
        new JieliDriver(),
        new FastPairDriver(),
        new BoseBmapDriver(),
        new SamsungDriver(allowWrites: true),
        new SoundcoreDriver(allowWrites: true),
        new SonyDriver(allowWrites: true),
        new NothingDriver(),
        new OppoDriver(),
        new HuaweiDriver(),
        new GaiaDriver(),
        new EarFunDriver(),
        new EdifierDriver(),
        new OneMoreDriver(),
        new RaceDriver(),
        new AbMateDriver(),
        new JblDriver(),
        new JblProtocol4Driver(),
        new QcyDriver(),
        new BaseusDriver(),
    ];

    /// <summary>
    /// A registry with every shipped driver and the device catalog from <paramref name="devicesDirectory"/>
    /// (normally the <c>devices/</c> folder copied next to the executable). A missing folder gives an empty catalog.
    /// </summary>
    public static DriverRegistry CreateRegistry(string devicesDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(devicesDirectory);

        var registry = new DriverRegistry(DeviceCatalog.FromDirectory(devicesDirectory));
        foreach (var driver in Create())
        {
            registry.Register(driver);
        }

        return registry;
    }
}
