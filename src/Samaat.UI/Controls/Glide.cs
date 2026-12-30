using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;

namespace Samaat.UI.Controls;

/// <summary>
/// One movement from 0 to 1 on the shared ease-out, for controls that draw or place something themselves. Its clock
/// starts with the first frame, so a page that takes a while to build doesn't skip it. With "Reduce motion" on, or
/// without a window, it is at its end at once.
/// </summary>
internal sealed class Glide
{
    private static readonly SplineEasing Ease = new(0.23, 1, 0.32, 1);

    private readonly TopLevel? _root;
    private readonly TimeSpan _duration;
    private readonly Action<double> _step;
    private readonly Action? _done;
    private readonly Stopwatch _clock = new();
    private bool _over;

    private Glide(TopLevel? root, TimeSpan duration, Action<double> step, Action? done) =>
        (_root, _duration, _step, _done) = (root, duration, step, done);

    public static Glide Run(Visual visual, TimeSpan duration, Action<double> step, Action? done = null)
    {
        var glide = new Glide(Motion.IsOn(visual) ? TopLevel.GetTopLevel(visual) : null, duration, step, done);
        if (glide._root is null)
        {
            glide.End();
        }
        else
        {
            step(0);
            glide.Next();
        }

        return glide;
    }

    /// <summary>Leaves it where it is; whoever stops it says what comes next.</summary>
    public void Stop() => _over = true;

    /// <summary>Goes straight to the end.</summary>
    public void End()
    {
        if (_over)
        {
            return;
        }

        _over = true;
        _step(1);
        _done?.Invoke();
    }

    private void Next() => _root!.RequestAnimationFrame(_ =>
    {
        if (_over)
        {
            return;
        }

        _clock.Start();
        if (_clock.Elapsed >= _duration)
        {
            End();
            return;
        }

        _step(Ease.Ease(_clock.Elapsed / _duration));
        Next();
    });
}
