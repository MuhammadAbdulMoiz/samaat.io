using Samaat.Handoff.Protocol;

namespace Samaat.Handoff.Moving;

/// <summary>
/// Where the earbuds are between the computer (0) and the phone (1), for the picture both apps draw. The stops say what
/// is known: on one side, leaving it, between the two, arrived. They are not a guess at how long is left.
/// </summary>
public sealed class HandoffTrack
{
    public const double Computer = 0;
    public const double Between = 0.5;
    public const double Phone = 1;

    private const double Leaving = 0.25;

    private bool _moving;
    private bool _arrived;

    public double Position { get; private set; } = Between;

    /// <summary>A move reported where it has got to.</summary>
    public void Follow(HandoffDirection direction, HandoffProgress progress)
    {
        _moving = progress.Stage != HandoffStage.Done;
        _arrived = !_moving && progress is { Outcome: null or HandoffOutcome.Moved };
        double? travelled = progress.Stage switch
        {
            HandoffStage.Releasing or HandoffStage.RollingBack => Leaving,
            HandoffStage.Connecting => Between,
            HandoffStage.Done when _arrived => 1,
            // Checking hasn't moved anything, and a failed move leaves the earbuds wherever the two sides say they are.
            _ => null,
        };
        if (travelled is { } t)
        {
            Position = direction == HandoffDirection.ToPhone ? t : 1 - t;
        }
    }

    /// <summary>What the two sides report. Ignored during a move, when they change one after the other.</summary>
    public void Rest(bool onComputer, bool onPhone)
    {
        var settled = onComputer != onPhone;
        // Right after a move, the side that received the earbuds can take a moment to say so: stay where the move ended.
        if (_moving || (_arrived && !settled))
        {
            return;
        }

        _arrived = false;
        Position = !settled ? Between : onPhone ? Phone : Computer;
    }
}
