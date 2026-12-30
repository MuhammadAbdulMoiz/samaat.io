using Samaat.App.Tray;
using Samaat.Core.Battery;

namespace Samaat.App.Tests;

public class TrayTests
{
    private static TrayDevice Device(string name, bool connected = true, params (BatteryComponent Piece, int? Percent, ChargingState Charging)[] levels)
    {
        var state = BatteryState.Empty.With(levels.Select(l => new BatteryReading(l.Piece, l.Percent, DateTimeOffset.UnixEpoch, l.Charging)));
        return new TrayDevice(name, state.SummaryPercent is { } p ? $"{p}%" : "?", connected) { Levels = state };
    }

    private static TrayDevice Headset(string name, int percent, ChargingState charging = ChargingState.Unknown, bool connected = true) =>
        Device(name, connected, (BatteryComponent.Combined, percent, charging));

    private static TrayDevice Buds(string name, int left, int right, ChargingState leftCharging = ChargingState.Unknown, ChargingState rightCharging = ChargingState.Unknown) =>
        Device(name, true, (BatteryComponent.Left, left, leftCharging), (BatteryComponent.Right, right, rightCharging));

    private static TrayBadge? Badge(params TrayDevice[] devices) => TraySummary.Badge(devices, 20, 10);

    // What the icon shows

    [Fact]
    public void Badge_IsTheLowerBud() => Assert.Equal(new TrayBadge(64), Badge(Buds("Buds", 80, 64)));

    [Fact]
    public void Badge_IsPlainLogo_WithoutALevel()
    {
        Assert.Null(Badge());
        Assert.Null(Badge(Headset("Away", 50, connected: false)));
        Assert.Null(Badge(Device("Quiet")));
        Assert.Null(Badge(Device("Case only", true, (BatteryComponent.Case, 70, ChargingState.Charging))));
    }

    [Theory]
    [InlineData(ChargingState.Unknown, false)]
    [InlineData(ChargingState.NotCharging, false)]
    [InlineData(ChargingState.Full, false)]
    [InlineData(ChargingState.Charging, true)]
    public void Badge_ChargesOnlyWhenReported(ChargingState reported, bool charging) =>
        Assert.Equal(charging ? TrayBatteryState.Charging : TrayBatteryState.Normal, Badge(Headset("Headset", 50, reported))!.Value.State);

    [Theory]
    [InlineData(20, 64)] // the bud in use is the lower one
    [InlineData(64, 64)] // the same level: the one in use counts
    public void Badge_DoesntChargeBecauseTheOtherBudDoes(int inUse, int inCase) =>
        Assert.Equal(new TrayBadge(inUse, inUse <= 20 ? TrayBatteryState.Low : TrayBatteryState.Normal), Badge(Buds("Buds", inCase, inUse, ChargingState.Charging)));

    [Theory]
    [InlineData(21, ChargingState.NotCharging, TrayBatteryState.Normal)]
    [InlineData(20, ChargingState.NotCharging, TrayBatteryState.Low)]
    [InlineData(11, ChargingState.NotCharging, TrayBatteryState.Low)]
    [InlineData(10, ChargingState.NotCharging, TrayBatteryState.Critical)]
    [InlineData(0, ChargingState.Unknown, TrayBatteryState.Critical)]
    [InlineData(5, ChargingState.Charging, TrayBatteryState.Charging)] // it is being dealt with
    public void Badge_FollowsTheThresholds(int percent, ChargingState charging, TrayBatteryState state) =>
        Assert.Equal(state, Badge(Headset("Headset", percent, charging))!.Value.State);

    [Fact]
    public void Badge_WithSeveral_IsTheLowestInUse()
    {
        TrayDevice[] devices = [Headset("High", 90), Headset("Lowest but charging", 10, ChargingState.Charging), Headset("Low", 40), Headset("Away", 1, connected: false), Device("Quiet")];

        Assert.Equal(new TrayBadge(40), Badge(devices));
        Assert.Equal(new TrayBadge(10, TrayBatteryState.Charging), Badge(devices[1]));
    }

    // The tooltip

    [Fact]
    public void Text_NothingConnected()
    {
        Assert.Equal("Samaat\nNo earbuds connected", TraySummary.Text([]));
        Assert.Equal("Samaat\nNo earbuds connected", TraySummary.Text([Headset("Away", 50, connected: false)]));
    }

    [Fact]
    public void Text_NamesEachPiece() =>
        Assert.Equal("Buds\nLeft 80% · Right 64% charging · Case 45% charging", TraySummary.Text([Device("Buds", true,
            (BatteryComponent.Left, 80, ChargingState.NotCharging), (BatteryComponent.Right, 64, ChargingState.Charging), (BatteryComponent.Case, 45, ChargingState.Charging))]));

    [Fact]
    public void Text_MissingLevels()
    {
        Assert.Equal("Buds\nLeft 80% · Right –", TraySummary.Text([Device("Buds", true,
            (BatteryComponent.Left, 80, default), (BatteryComponent.Right, null, default), (BatteryComponent.Case, null, default))]));
        Assert.Equal("Headset\nBattery 55%", TraySummary.Text([Headset("Headset", 55)]));
        Assert.Equal("Quiet\nNo battery level reported", TraySummary.Text([Device("Quiet")]));
    }

    [Fact]
    public void Text_StartsWithTheDeviceOnTheIcon() =>
        Assert.Equal("Low\nBattery 40%\nHigh 90%\nCharging 10% charging\nQuiet –",
            TraySummary.Text([Device("Quiet"), Headset("High", 90), Headset("Charging", 10, ChargingState.Charging), Headset("Low", 40)]));

    [Fact]
    public void Text_CountsWhatDoesntFit()
    {
        var text = TraySummary.Text(Enumerable.Range(10, 30).Select(i => Headset($"Headphones number {i}", i)));

        Assert.InRange(text.Length, 1, TraySummary.MaxLength);
        Assert.StartsWith("Headphones number 10\nBattery 10%\nHeadphones number 11 11%", text);
        Assert.EndsWith(" more", text);
        Assert.Equal(30, text.Split('\n').Count(l => l.StartsWith("Headphones", StringComparison.Ordinal)) + int.Parse(text.Split('+')[1].Split(' ')[0]));
    }

    [Fact]
    public void Text_LongestCaseFits_AndKeepsEveryLevel()
    {
        var name = string.Concat(Enumerable.Repeat("🎧", 100));
        var worst = Device(name, true, (BatteryComponent.Left, 100, ChargingState.Charging), (BatteryComponent.Right, 100, ChargingState.Charging), (BatteryComponent.Case, 100, ChargingState.Charging));

        var text = TraySummary.Text(Enumerable.Repeat(worst, 100));

        Assert.InRange(text.Length, 1, TraySummary.MaxLength);
        Assert.Contains("…\nLeft 100% charging · Right 100% charging · Case 100% charging", text);
        Assert.DoesNotContain('\uFFFD', System.Text.Encoding.UTF8.GetString(System.Text.Encoding.UTF8.GetBytes(text))); // no half emoji
    }

    [Fact]
    public void MenuLine_SaysCharging() =>
        Assert.Equal("Headset · 50% charging · Connected", TraySummary.MenuLine(Headset("Headset", 50, ChargingState.Charging)));

    [Theory]
    [InlineData(true, "Quantum · 90% · Connected")]
    [InlineData(false, "Quantum · 90% · Disconnected")]
    public void MenuLine_ShowsConnection(bool connected, string expected) =>
        Assert.Equal(expected, TraySummary.MenuLine(new("Quantum", "90%", connected)));

    [Theory]
    [InlineData(false, false, CloseAction.Exit)]
    [InlineData(false, true, CloseAction.Hide)]
    [InlineData(true, true, CloseAction.Exit)]
    [InlineData(true, false, CloseAction.Exit)]
    public void CloseBehavior_Decides(bool quitting, bool closeToTray, CloseAction expected) =>
        Assert.Equal(expected, CloseBehavior.Decide(quitting, closeToTray));
}
