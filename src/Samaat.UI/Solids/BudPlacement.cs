using Avalonia.Threading;

namespace Samaat.UI.Solids;

/// <summary>A bud on a stage, as a page shows it: where it is, and which movement is under way.</summary>
public interface IStagedBud
{
    /// <summary>It's in the case, or not connected.</summary>
    bool IsPutAway { get; set; }

    /// <summary>On its way out of the case.</summary>
    bool IsLeaving { get; set; }

    /// <summary>On its way back into it.</summary>
    bool IsEntering { get; set; }
}

/// <summary>
/// Where one bud stands on the stage: on its ring while it's in use, in the case while it isn't. It comes out at once. It
/// goes back only when the earbuds still say so a little later, so a reading that drops out for a moment moves nothing.
/// </summary>
public sealed class BudPlacement(IStagedBud bud, TimeProvider time, Action moved) : IDisposable
{
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    /// <summary>How long the movements in Styles/Motion.axaml take, with a little to spare for coming out.</summary>
    private static readonly TimeSpan Leaves = TimeSpan.FromSeconds(1.2), Enters = TimeSpan.FromSeconds(0.66), Fades = TimeSpan.FromSeconds(0.14);

    /// <summary>The case is to be drawn with this bud in it: from the moment the bud fades into it.</summary>
    public bool IsInCase { get; private set; }

    private bool? _asked;
    private ITimer? _next;

    public void Report(bool putAway)
    {
        if (_asked == putAway)
        {
            return;
        }

        var first = _asked is null;
        _asked = putAway;
        _next?.Dispose();
        _next = null;
        if (first)
        {
            IsInCase = putAway;
            bud.IsPutAway = putAway; // how it is when Samaat first looks isn't a movement
            moved();
        }
        else if (putAway && !bud.IsPutAway)
        {
            bud.IsLeaving = false;
            Later(Patience, () =>
            {
                bud.IsEntering = true;
                Later(Enters, () =>
                {
                    IsInCase = true;
                    moved();
                    Later(Fades, () =>
                    {
                        bud.IsPutAway = true;
                        bud.IsEntering = false;
                    });
                });
            });
        }
        else if (!putAway)
        {
            bud.IsEntering = false;
            if (IsInCase)
            {
                IsInCase = false;
                bud.IsLeaving = true;
                bud.IsPutAway = false;
                moved();
                Later(Leaves, () => bud.IsLeaving = false);
            }
        }
    }

    /// <summary>Another device's bud, or none: the next report is a first one.</summary>
    public void Dispose()
    {
        _next?.Dispose();
        _next = null;
    }

    private void Later(TimeSpan wait, Action then)
    {
        ITimer? mine = null;
        mine = time.CreateTimer(_ => Dispatcher.UIThread.Post(() =>
        {
            if (_next == mine)
            {
                _next = null;
                then();
            }
        }), null, wait, Timeout.InfiniteTimeSpan);
        _next = mine;
    }
}
