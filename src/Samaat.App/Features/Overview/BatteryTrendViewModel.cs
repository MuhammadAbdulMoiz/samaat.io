using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using Samaat.Core.Battery;

namespace Samaat.App.Features.Overview;

/// <summary>The battery over the last day and a guess at the time left, both only from levels Samaat really saw.</summary>
public sealed partial class BatteryTrendViewModel : ObservableObject
{
    /// <summary>The line covers at least this much time, so two readings a minute apart don't fill the whole width.</summary>
    private static readonly TimeSpan ShortestSpan = TimeSpan.FromHours(1);

    /// <summary>Each watched stretch as points from 0 to 1, oldest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLine))]
    public partial IReadOnlyList<IReadOnlyList<Point>> Runs { get; private set; } = [];

    public bool HasLine => Runs.Count > 0;

    /// <summary>"About 3 h 20 min left", or what stands in the way of a guess.</summary>
    [ObservableProperty]
    public partial string Headline { get; private set; } = "";

    [ObservableProperty]
    public partial string Note { get; private set; } = "";

    /// <summary>The clock time at the left end of the line.</summary>
    [ObservableProperty]
    public partial string StartText { get; private set; } = "";

    /// <summary>What a screen reader says for the picture.</summary>
    [ObservableProperty]
    public partial string AccessibleText { get; private set; } = "No battery levels seen yet";

    public void Update(IReadOnlyList<BatterySample> samples, DateTimeOffset now, TimeZoneInfo zone, bool isConnected, bool hasLevel)
    {
        ShowLine(samples, now, zone);
        (Headline, Note) = samples.Count == 0 || !hasLevel
            ? ("Nothing to draw yet", isConnected ? "The line starts with the first battery level" : "Connect the earbuds to start the line")
            : !isConnected ? ("Not connected", "The line carries on when the earbuds connect")
            : samples[^1].IsCharging ? ("Charging", "The time left shows once they're off the charger")
            : BatteryHistory.TimeLeft(samples, now) is { } left ? (TimeLeftText(left), "A guess, from how fast it has been falling")
            : ("Too early to say", $"Samaat needs to watch it fall for about {BatteryHistory.MinimumWatched.TotalMinutes:0} minutes first");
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

    private void ShowLine(IReadOnlyList<BatterySample> samples, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (samples.Count == 0)
        {
            Runs = [];
            StartText = "";
            AccessibleText = "No battery levels seen yet";
            return;
        }

        var start = now - samples[0].At < ShortestSpan ? now - ShortestSpan : samples[0].At;
        var runs = new List<IReadOnlyList<Point>>();
        List<Point> run = [];
        for (var i = 0; i < samples.Count; i++)
        {
            if (i > 0 && samples[i].At - samples[i - 1].At > BatteryHistory.Gap)
            {
                runs.Add(run);
                run = [];
            }

            run.Add(new Point((samples[i].At - start) / (now - start), samples[i].Percent / 100.0));
        }

        runs.Add(run);
        Runs = runs;
        StartText = TimeZoneInfo.ConvertTime(start, zone).ToString("t");
        AccessibleText = $"Battery since {StartText}: from {samples[0].Percent} to {samples[^1].Percent} percent";
    }
}
