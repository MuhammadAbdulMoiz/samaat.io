using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Samaat.UI.Controls;

/// <summary>
/// A list pulled past its end by a finger gives a little and springs back, so the end feels like an end and not like a
/// screen that stopped answering. Put <c>ui:EdgeStretch.IsOn="True"</c> on the scroll viewer. Off with "Reduce motion".
/// </summary>
public static class EdgeStretch
{
    public static readonly AttachedProperty<bool> IsOnProperty = AvaloniaProperty.RegisterAttached<ScrollViewer, bool>("IsOn", typeof(EdgeStretch));

    /// <summary>However hard someone pulls, it gives no more than this.</summary>
    public const double Most = 56;

    private static readonly TimeSpan BackDuration = TimeSpan.FromMilliseconds(320);
    private static readonly ConditionalWeakTable<ScrollViewer, Edge> Edges = [];

    static EdgeStretch() => IsOnProperty.Changed.AddClassHandler<ScrollViewer>((viewer, e) =>
    {
        if (e.GetNewValue<bool>())
        {
            Edges.GetValue(viewer, v => new Edge(v));
        }
    });

    public static bool GetIsOn(ScrollViewer viewer) => viewer.GetValue(IsOnProperty);

    public static void SetIsOn(ScrollViewer viewer, bool value) => viewer.SetValue(IsOnProperty, value);

    private sealed class Edge
    {
        private readonly ScrollViewer _viewer;
        private double _pulled;
        private Glide? _back;

        public Edge(ScrollViewer viewer)
        {
            _viewer = viewer;
            viewer.AddHandler(Gestures.ScrollGestureEvent, OnPulled, handledEventsToo: true);
            viewer.AddHandler(Gestures.ScrollGestureInertiaStartingEvent, (_, _) => LetGo(), handledEventsToo: true);
            viewer.AddHandler(Gestures.ScrollGestureEndedEvent, (_, _) => LetGo(), handledEventsToo: true);
        }

        private void OnPulled(object? sender, ScrollGestureEventArgs e)
        {
            if (_viewer.Content is not Visual content || !Motion.IsOn(_viewer))
            {
                return;
            }

            var y = _viewer.Offset.Y;
            var end = Math.Max(0, _viewer.Extent.Height - _viewer.Viewport.Height);
            var pull = -e.Delta.Y; // the finger's way: down is positive
            if ((pull > 0 && y <= 0.5) || (pull < 0 && y >= end - 0.5) || _pulled != 0)
            {
                _back?.Stop();
                var before = _pulled;
                _pulled += pull;
                if (before != 0 && Math.Sign(before) != Math.Sign(_pulled))
                {
                    _pulled = 0; // back where it was: from here on the list scrolls again
                }

                Motion.SetRise(content, Math.Sign(_pulled) * Most * (1 - Math.Exp(-Math.Abs(_pulled) / 160)));
            }
        }

        private void LetGo()
        {
            if (_pulled == 0 || _viewer.Content is not Visual content)
            {
                return;
            }

            _pulled = 0;
            var from = Motion.GetRise(content);
            _back = Glide.Run(_viewer, BackDuration, progress => Motion.SetRise(content, from * (1 - progress)));
        }
    }
}
