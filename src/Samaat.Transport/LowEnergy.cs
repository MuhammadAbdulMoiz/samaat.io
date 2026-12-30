namespace Samaat.Transport;

/// <summary>
/// What one Bluetooth LE device nearby says about itself, with its advertisement and its scan response put together.
/// Some earbuds keep their control service on an LE address of their own, which the paired address doesn't lead to.
/// </summary>
/// <param name="Address">The address it advertises from. Often random, and changed every few minutes: never store it.</param>
/// <param name="RandomAddress">Whether that address is a random one; connecting needs to know.</param>
/// <param name="Manufacturer">Manufacturer data by company id, without the id.</param>
/// <param name="SignalStrength">In dBm; closer to 0 is closer by.</param>
public sealed record LowEnergyAdvert(
    ulong Address,
    bool RandomAddress,
    string? Name,
    IReadOnlySet<Guid> Services,
    IReadOnlyDictionary<ushort, byte[]> Manufacturer,
    int SignalStrength)
{
    /// <summary>Puts a later packet from the same address on top of this one: neither has to say everything.</summary>
    public LowEnergyAdvert With(LowEnergyAdvert later) => later with
    {
        Name = string.IsNullOrEmpty(later.Name) ? Name : later.Name,
        Services = Services.Union(later.Services).ToHashSet(),
        Manufacturer = Manufacturer.Concat(later.Manufacturer).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Last().Value),
        SignalStrength = Math.Max(SignalStrength, later.SignalStrength),
    };
}

/// <summary>A connection to an LE device found by listening. Disposing it lets go of the device.</summary>
public interface ILowEnergyLink : IGattClient, IAsyncDisposable;
