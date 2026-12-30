using Samaat.Core.Battery;

namespace Samaat.App.Tray;

public sealed record TrayDevice(string Name, string SummaryText, bool Connected, bool HasLink = false)
{
    public BatteryState Levels { get; init; } = BatteryState.Empty;
}

public static class TraySummary
{
    /// <summary>Windows cuts notification-area tooltips at 127 characters.</summary>
    public const int MaxLength = 127;

    private const int LongestName = 56, LongestOtherName = 30;

    /// <summary>
    /// What the icon shows: the lowest bud of the connected device with the least charge. Earbuds in use come before any that
    /// are charging. The thresholds are the user's. Null (the plain logo) when nothing is connected or nothing connected reports a level.
    /// </summary>
    public static TrayBadge? Badge(IEnumerable<TrayDevice> devices, int lowThreshold, int criticalThreshold) =>
        Ordered(devices).FirstOrDefault()?.Levels.Summary is { Percent: { } percent } level
            ? new TrayBadge(percent, level.IsCharging ? TrayBatteryState.Charging
                : percent <= criticalThreshold ? TrayBatteryState.Critical
                : percent <= lowThreshold ? TrayBatteryState.Low
                : TrayBatteryState.Normal)
            : null;

    /// <summary>
    /// The tooltip: the icon's device by name with each piece on the next line, then one line per other connected device. What
    /// doesn't fit is counted, never cut through a number.
    /// </summary>
    public static string Text(IEnumerable<TrayDevice> devices)
    {
        var connected = Ordered(devices).ToList();
        if (connected.Count == 0)
        {
            return "Samaat\nNo earbuds connected";
        }

        var text = $"{Shorten(connected[0].Name, LongestName)}\n{Pieces(connected[0].Levels)}";
        for (var i = 1; i < connected.Count; i++)
        {
            var line = $"\n{Shorten(connected[i].Name, LongestOtherName)} {Level(connected[i].Levels.Summary)}";
            var left = connected.Count - i - 1;
            if (text.Length + line.Length + (left > 0 ? More(left).Length : 0) > MaxLength)
            {
                return text + More(left + 1);
            }

            text += line;
        }

        return text;
    }

    public static string MenuLine(TrayDevice device) =>
        $"{device.Name} · {device.SummaryText}{(device.Levels.Summary?.IsCharging == true ? " charging" : "")} · {(device.Connected ? "Connected" : "Disconnected")}";

    // A device that reports no level comes last; it can't be on the icon.
    private static IEnumerable<TrayDevice> Ordered(IEnumerable<TrayDevice> devices) =>
        devices.Where(d => d.Connected)
            .OrderBy(d => d.Levels.Summary is null)
            .ThenBy(d => d.Levels.Summary?.Charging is ChargingState.Charging or ChargingState.Full)
            .ThenBy(d => d.Levels.SummaryPercent);

    private static string More(int count) => $"\n+{count} more";

    private static string Pieces(BatteryState levels)
    {
        var parts = new List<string>();
        var (left, right) = (levels.Get(BatteryComponent.Left), levels.Get(BatteryComponent.Right));
        if (left?.Percent is not null || right?.Percent is not null)
        {
            // One bud without a level is worth a dash; a bud the device never mentions isn't.
            parts.AddRange(new[] { ("Left", left), ("Right", right) }.Where(p => p.Item2 is not null).Select(p => $"{p.Item1} {Level(p.Item2)}"));
        }
        else if (levels.Summary is { } whole)
        {
            parts.Add($"Battery {Level(whole)}");
        }

        if (levels.Get(BatteryComponent.Case) is { Percent: not null } box)
        {
            parts.Add($"Case {Level(box)}");
        }

        return parts.Count == 0 ? "No battery level reported" : string.Join(" · ", parts);
    }

    private static string Level(BatteryReading? reading) =>
        reading?.Percent is { } percent ? $"{percent}%{(reading.IsCharging ? " charging" : "")}" : "–";

    private static string Shorten(string name, int longest)
    {
        if (name.Length <= longest)
        {
            return name;
        }

        var end = char.IsHighSurrogate(name[longest - 2]) ? longest - 2 : longest - 1; // never half an emoji
        return name[..end].TrimEnd() + "…";
    }

    /// <summary>The one connect-or-disconnect menu item for a device; null when the device has no link feature.</summary>
    public static string? LinkItem(TrayDevice device) =>
        !device.HasLink ? null : device.Connected ? $"Disconnect {device.Name}" : $"Connect {device.Name}";

    /// <summary>The tray's way into pairing; only offered when the phone handoff ships (<see cref="AppOptions.PhoneHandoff"/>).</summary>
    public const string PairPhoneItem = "Pair a phone…";

    /// <summary>The app-level menu items below the devices, in order.</summary>
    public static IReadOnlyList<string> AppItems(bool phoneHandoff) =>
        phoneHandoff ? ["Open Samaat", PairPhoneItem, "Refresh devices", "Quit"] : ["Open Samaat", "Refresh devices", "Quit"];
}
