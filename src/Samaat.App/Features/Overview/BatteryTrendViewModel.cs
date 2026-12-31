using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Samaat.Core.Battery;
using Samaat.UI.Controls;

namespace Samaat.App.Features.Overview;

/// <summary>The battery over the last day and a guess at the time left, both only from levels Samaat really saw.</summary>
public sealed partial class BatteryTrendViewModel : ObservableObject
{
    /// <summary>At least this many hours, so one reading isn't a bar as wide as the card.</summary>
    private const int Fewest = 8;

    private const int Most = 24;

    /// <summary>One bar for each hour on the clock since the first level of the last day; the last is the hour it is now.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLevels), nameof(ShowsCharging), nameof(ShowsAway))]
    public partial IReadOnlyList<DayBar> Bars { get; private set; } = [];

    public bool HasLevels => Bars.Any(b => b.Level is not null);

    /// <summary>One bar alone says nothing the level doesn't: the bars wait for a full hour and a second one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardText))]
    public partial bool ShowsBars { get; private set; }

    /// <summary>The key under the title names only what the bars show.</summary>
    public bool ShowsCharging => Bars.Any(b => b.Charging);

    public bool ShowsAway => HasLevels && Bars.Any(b => b.Level is null);

    /// <summary>"Last 24 hours", or fewer while there is less to show.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "Battery";

    /// <summary>The clock times under the bars.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DayMark> Marks { get; private set; } = [];

    /// <summary>What the stage says under the level: the time left, or that it's charging. Null when there is nothing to add.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardText), nameof(WaitingTitle), nameof(WaitingNote))]
    public partial string? StageText { get; private set; }

    /// <summary>What the bars' own card says: nothing the stage already does.</summary>
    public string CardText => ShowsBars && StageText is null ? Headline : "";

    /// <summary>What stands where the bars will be: the time left is still coming or, when the stage has it, the bars are.</summary>
    public string WaitingTitle => StageText is null ? Headline : "The chart is coming";

    public string WaitingNote => StageText is null ? Note : "It gets a bar for each hour, so it starts after your first hour.";

    /// <summary>"About 3 h 20 min left", or what stands in the way of a guess.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardText), nameof(WaitingTitle))]
    public partial string Headline { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WaitingNote))]
    public partial string Note { get; private set; } = "";

    /// <summary>What a screen reader says for the picture.</summary>
    [ObservableProperty]
    public partial string AccessibleText { get; private set; } = "No battery levels seen yet";

    public void Update(IReadOnlyList<BatterySample> samples, DateTimeOffset now, TimeZoneInfo zone, bool isConnected, bool hasLevel, int low = 20)
    {
        ShowBars(samples, now, zone, low);
        var guess = isConnected && hasLevel ? BatteryHistory.TimeLeft(samples, now) : null;
        StageText = guess is { } time ? TimeLeftText(time) : isConnected && hasLevel && samples.Count > 0 && samples[^1].IsCharging ? "Charging" : null;
        (Headline, Note) = samples.Count == 0 || !hasLevel
            ? ("Nothing to show yet", isConnected ? "The day fills in from the first battery level" : "Connect the earbuds to start the day")
            : !isConnected ? ("Not connected", "The day fills in again when the earbuds connect")
            : samples[^1].IsCharging ? ("Charging", "The time left shows once they're off the charger")
            : guess is { } left ? (TimeLeftText(left), "A guess, from how fast it has been falling")
            : ("Time left is coming", $"Samaat first watches how fast the battery drops. That takes at least {BatteryHistory.MinimumWatched.TotalMinutes:0} minutes.");
    }

    /// <summary>Rounded to what a guess can honestly claim: 5 minutes under an hour, 10 above.</summary>
    public static string TimeLeftText(TimeSpan left)
    {
        if (left < TimeSpan.FromMinutes(5))
        {
            return "Almost empty";
        }

        var step = left < TimeSpan.FromHours(1) ? 5 : 10;
        var minutes = (int)Math.Round(left.TotalMinutes / step) * step;
        return minutes < 60 ? $"About {minutes} min left"
            : minutes % 60 == 0 ? $"About {minutes / 60} h left"
            : $"About {minutes / 60} h {minutes % 60} min left";
    }

    private void ShowBars(IReadOnlyList<BatterySample> samples, DateTimeOffset now, TimeZoneInfo zone, int low)
    {
        if (samples.Count == 0)
        {
            (Bars, Marks, ShowsBars, Title, AccessibleText) = ([], [], false, "Battery", "No battery levels seen yet");
            return;
        }

        // Whole hours on the clock, not on UTC: some places are half an hour off.
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var thisHour = now - TimeSpan.FromTicks(local.TimeOfDay.Ticks % TimeSpan.TicksPerHour);
        var hours = Math.Clamp((int)Math.Ceiling((thisHour - samples[0].At) / TimeSpan.FromHours(1)) + 1, Fewest, Most);
        var first = thisHour - TimeSpan.FromHours(hours - 1);
        var bars = new DayBar[hours];
        foreach (var sample in samples)
        {
            var hour = (int)Math.Floor((sample.At - first) / TimeSpan.FromHours(1));
            if (hour >= 0 && hour < hours)
            {
                bars[hour] = new DayBar(sample.Percent / 100.0, bars[hour].Charging || sample.IsCharging, sample.Percent <= low);
            }
        }

        Bars = bars;
        ShowsBars = now - samples[0].At >= TimeSpan.FromHours(1) && bars.Count(b => b.Level is not null) > 1;
        Title = ShowsBars ? $"Last {hours} hours" : "Battery";
        var every = hours > 18 ? 6 : hours > 9 ? 3 : 2;
        Marks = [.. from hour in Enumerable.Range(0, hours)
                    let at = TimeZoneInfo.ConvertTime(first + TimeSpan.FromHours(hour), zone)
                    where at.Hour % every == 0
                    select new DayMark(hour, HourText(at))];
        AccessibleText = $"Battery over the last day: from {samples[0].Percent} to {samples[^1].Percent} percent";
    }

    // "6 PM" where the clock has twelve hours, "18:00" where it has twenty-four.
    private static string HourText(DateTimeOffset at) =>
        CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('t') ? at.ToString("h tt") : at.ToString("t");
}
