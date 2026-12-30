using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;

namespace Samaat.Core.Tests;

public sealed class BatteryHistoryTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _time = new(Start);
    private readonly string _path = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"), "battery-history.json");

    public void Dispose()
    {
        if (Path.GetDirectoryName(_path) is { } directory && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>A reading every minute for each level given, and the clock left where the last one was.</summary>
    private void Watch(BatteryHistory history, IEnumerable<int> levels, bool charging = false)
    {
        foreach (var level in levels)
        {
            history.Add("buds", level, charging);
            _time.Advance(TimeSpan.FromMinutes(1));
        }
    }

    private TimeSpan? Left(BatteryHistory history) => BatteryHistory.TimeLeft(history.For("buds"), _time.GetUtcNow());

    // One percent every five minutes.
    private static IEnumerable<int> Falling(int from, int minutes) => Enumerable.Range(0, minutes).Select(m => from - (m / 5));

    [Fact]
    public void TimeLeft_FollowsThePaceItSaw()
    {
        var history = new BatteryHistory(null, _time);

        Watch(history, Falling(80, 61));

        // 68 percent at 5 minutes each, less the minute since the last step.
        Assert.Equal(68 * 5, Left(history)!.Value.TotalMinutes, 2.0);
    }

    [Fact]
    public void TimeLeft_SaysNothing_UntilItHasWatchedLongEnough()
    {
        var history = new BatteryHistory(null, _time);
        Assert.Null(Left(history));

        Watch(history, Falling(80, 12)); // two steps, ten minutes
        Assert.Null(Left(history));

        Watch(history, Enumerable.Repeat(78, 90)); // a level that stands still is no pace
        Assert.Null(Left(history));
    }

    [Fact]
    public void TimeLeft_IgnoresWhatCameBeforeACharge_AndIsSilentWhileCharging()
    {
        var history = new BatteryHistory(null, _time);
        Watch(history, Falling(80, 61));

        Watch(history, [70, 80, 90, 100], charging: true);
        Assert.Null(Left(history));

        Watch(history, Falling(100, 8));
        Assert.Null(Left(history)); // the pace from before the charge doesn't count
    }

    [Fact]
    public void TimeLeft_DoesNotMeasureAcrossATimeNobodyWatched()
    {
        var history = new BatteryHistory(null, _time);
        Watch(history, Falling(90, 61));
        _time.Advance(TimeSpan.FromHours(3));

        Watch(history, Falling(40, 7));

        Assert.Null(Left(history));
    }

    [Fact]
    public void TimeLeft_IsSilent_OnceTheReadingsStop()
    {
        var history = new BatteryHistory(null, _time);
        Watch(history, Falling(80, 61));

        _time.Advance(TimeSpan.FromMinutes(20));

        Assert.Null(Left(history));
    }

    /// <summary>Most earbuds take longer than a gap's five minutes over one percent. That is watched time, not a gap.</summary>
    [Theory]
    [InlineData(7)]
    [InlineData(12)]
    [InlineData(25)]
    public void ASlowBattery_IsStillOneWatchedStretch(int minutesPerPercent)
    {
        var history = new BatteryHistory(null, _time);

        Watch(history, Enumerable.Range(0, minutesPerPercent * 6).Select(m => 80 - (m / minutesPerPercent)));

        var samples = history.For("buds");
        Assert.All(samples.Skip(1).Zip(samples), pair => Assert.True(pair.First.At - pair.Second.At <= BatteryHistory.Gap));
        Assert.Equal(75 * minutesPerPercent, Left(history)!.Value.TotalMinutes, minutesPerPercent + 1.0);
    }

    [Fact]
    public void AStandingLevel_KeepsFewReadings()
    {
        var history = new BatteryHistory(null, _time);

        Watch(history, Enumerable.Repeat(55, 240));

        Assert.InRange(history.For("buds").Count, 2, 240 / 4);
        Assert.Equal(Start, history.For("buds")[0].At);
        Assert.Equal(Start.AddMinutes(239), history.For("buds")[^1].At);
    }

    [Fact]
    public void OnlyTheLastDayIsKept()
    {
        var history = new BatteryHistory(null, _time);
        Watch(history, [90, 89]);
        _time.Advance(TimeSpan.FromHours(25));

        Watch(history, [40]);

        Assert.Equal([40], history.For("buds").Select(s => s.Percent));
    }

    [Fact]
    public void ItSurvivesARestart()
    {
        var first = new BatteryHistory(_path, _time);
        Watch(first, Falling(80, 30));
        first.Save();

        var second = new BatteryHistory(_path, _time);

        Assert.Equal(first.For("buds"), second.For("buds"));
        Assert.Empty(second.For("other"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"buds":null}""")]
    [InlineData("""{"buds":[{"At":"2026-12-30T08:00:00+00:00","Percent":900,"IsCharging":false}]}""")]
    [InlineData("""{"buds":[{"At":"2031-01-01T08:00:00+00:00","Percent":50,"IsCharging":false}]}""")]
    public void ADamagedFile_StartsANewHistory(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, text);

        var history = new BatteryHistory(_path, _time);

        Assert.Empty(history.For("buds"));
        history.Add("buds", 50, false);
        history.Save();
        Assert.Equal(50, Assert.Single(new BatteryHistory(_path, _time).For("buds")).Percent);
    }

    [Fact]
    public void AClockSetBack_StartsAgain()
    {
        var clock = new SettableTime(Start);
        var history = new BatteryHistory(null, clock);
        history.Add("buds", 60, false);
        clock.Now = Start.AddHours(-2);

        history.Add("buds", 59, false);

        Assert.Equal(59, Assert.Single(history.For("buds")).Percent);
    }

    // FakeTimeProvider refuses to go back, which a computer's clock does.
    private sealed class SettableTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
