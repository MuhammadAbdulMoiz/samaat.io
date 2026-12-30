using Samaat.Handoff.Moving;
using Samaat.Handoff.Protocol;

namespace Samaat.Handoff.Tests;

/// <summary>The picture of a move: it may only show what the two sides have said.</summary>
public class HandoffTrackTests
{
    private static HandoffProgress At(HandoffStage stage, HandoffOutcome? outcome = null) => new(stage, "", outcome);

    [Theory]
    [InlineData(true, false, HandoffTrack.Computer)]
    [InlineData(false, true, HandoffTrack.Phone)]
    [InlineData(true, true, HandoffTrack.Between)]
    [InlineData(false, false, HandoffTrack.Between)]
    public void AtRest_ShowsWhatBothSidesReport(bool onComputer, bool onPhone, double position)
    {
        var track = new HandoffTrack();
        track.Rest(onComputer, onPhone);
        Assert.Equal(position, track.Position);
    }

    [Theory]
    [InlineData(HandoffDirection.ToPhone, true)]
    [InlineData(HandoffDirection.ToComputer, false)]
    public void AMove_OnlyGoesForward_AndIgnoresHalfNews(HandoffDirection direction, bool startsOnComputer)
    {
        var track = new HandoffTrack();
        track.Rest(startsOnComputer, !startsOnComputer);
        double Travelled() => direction == HandoffDirection.ToPhone ? track.Position : 1 - track.Position;
        var stops = new List<double> { Travelled() };

        foreach (var progress in new[] { At(HandoffStage.Checking), At(HandoffStage.Releasing), At(HandoffStage.Connecting), At(HandoffStage.Done, HandoffOutcome.Moved) })
        {
            track.Follow(direction, progress);
            // Between the two sides' reports the earbuds are on neither: that must not throw the picture about.
            track.Rest(false, false);
            stops.Add(Travelled());
        }

        Assert.Equal(stops.Order(), stops);
        Assert.Equal(0, stops[0]);
        Assert.Equal(1, stops[^1]);
    }

    [Theory]
    [InlineData(HandoffOutcome.NotStarted)]
    [InlineData(HandoffOutcome.RolledBack)]
    [InlineData(HandoffOutcome.Stranded)]
    public void AFailedMove_ShowsWhereTheEarbudsReallyAre(HandoffOutcome outcome)
    {
        var track = new HandoffTrack();
        track.Rest(true, false);
        track.Follow(HandoffDirection.ToPhone, At(HandoffStage.Connecting));
        track.Follow(HandoffDirection.ToPhone, At(HandoffStage.Done, outcome));

        track.Rest(outcome != HandoffOutcome.Stranded, false);

        Assert.Equal(outcome == HandoffOutcome.Stranded ? HandoffTrack.Between : HandoffTrack.Computer, track.Position);
    }

    [Fact]
    public void AfterAMove_LaterNewsStillCounts()
    {
        var track = new HandoffTrack();
        track.Follow(HandoffDirection.ToPhone, At(HandoffStage.Done, HandoffOutcome.Moved));
        track.Rest(false, true);
        track.Rest(false, false);

        Assert.Equal(HandoffTrack.Between, track.Position);
    }
}
