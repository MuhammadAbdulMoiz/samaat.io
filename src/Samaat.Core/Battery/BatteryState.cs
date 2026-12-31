namespace Samaat.Core.Battery;

public enum BatteryComponent
{
    /// <summary>A single level for the whole device, used when buds aren't reported separately.</summary>
    Combined,
    Left,
    Right,
    Case,
}

public enum ChargingState
{
    Unknown,
    NotCharging,
    Charging,
    Full,
}

/// <summary>Where an individual bud is, when the device reports it.</summary>
public enum BudStatus
{
    Unknown,
    Connected,
    InCase,
    Disconnected,
}

/// <summary>
/// One battery value. <see cref="Percent"/> is null when the component exists but its level is
/// not currently known, e.g. a closed case or a disconnected bud.
/// </summary>
public sealed record BatteryReading
{
    public BatteryReading(
        BatteryComponent component,
        int? percent,
        DateTimeOffset updatedAt,
        ChargingState charging = ChargingState.Unknown,
        BudStatus status = BudStatus.Unknown)
    {
        if (percent is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(percent), percent, "Battery percent must be between 0 and 100.");
        }

        Component = component;
        Percent = percent;
        UpdatedAt = updatedAt;
        Charging = charging;
        Status = status;
    }

    public BatteryComponent Component { get; }

    public int? Percent { get; }

    public DateTimeOffset UpdatedAt { get; }

    public ChargingState Charging { get; }

    public BudStatus Status { get; }

    public bool IsCharging => Charging is ChargingState.Charging;

    public bool IsStale(DateTimeOffset now, TimeSpan maxAge) => now - UpdatedAt > maxAge;
}

/// <summary>Immutable snapshot of every battery component a device reports.</summary>
public sealed class BatteryState
{
    private readonly Dictionary<BatteryComponent, BatteryReading> _readings;

    private BatteryState(Dictionary<BatteryComponent, BatteryReading> readings)
    {
        _readings = readings;
    }

    public static BatteryState Empty { get; } = new([]);

    public IReadOnlyCollection<BatteryReading> Readings => _readings.Values;

    public BatteryReading? Get(BatteryComponent component) => _readings.GetValueOrDefault(component);

    public BatteryState With(BatteryReading reading) => new(new(_readings) { [reading.Component] = reading });

    public BatteryState With(IEnumerable<BatteryReading> readings)
    {
        var copy = new Dictionary<BatteryComponent, BatteryReading>(_readings);
        foreach (var reading in readings)
        {
            copy[reading.Component] = reading;
        }

        return new(copy);
    }

    /// <summary>The bud isn't connected any more: its last level stays, with the time it was read.</summary>
    public BatteryState WithAbsent(BatteryComponent bud, bool isAbsent, DateTimeOffset now) =>
        !isAbsent ? this
            : With(new BatteryReading(bud, Get(bud)?.Percent, Get(bud)?.UpdatedAt ?? now, ChargingState.Unknown, BudStatus.Disconnected));

    /// <summary>
    /// The earbuds say that this bud isn't in use: it's in the case, or not connected to the other one. Charging says so too,
    /// since a bud charges only in the case. False also when they say nothing about it.
    /// </summary>
    public static bool IsPutAway(BatteryReading? bud) => bud?.Status switch
    {
        BudStatus.InCase or BudStatus.Disconnected => true,
        BudStatus.Connected or null => false,
        _ => bud.IsCharging,
    };

    /// <summary>The level to show in compact places (tray, device list): lowest bud, else combined.</summary>
    public int? SummaryPercent => Summary?.Percent;

    /// <summary>
    /// The reading behind <see cref="SummaryPercent"/>; null when no level is known. Of two buds at the same level it is the one
    /// that isn't charging, so a bud in use is never reported as charging because the other one is. A bud that isn't connected
    /// counts only when no other has a level: it's an old one.
    /// </summary>
    public BatteryReading? Summary =>
        new[] { Get(BatteryComponent.Left), Get(BatteryComponent.Right) }
            .Where(r => r?.Percent is not null)
            .OrderBy(r => r!.Status == BudStatus.Disconnected).ThenBy(r => r!.Percent).ThenBy(r => r!.IsCharging)
            .FirstOrDefault()
        ?? (Get(BatteryComponent.Combined) is { Percent: not null } whole ? whole : null);
}
