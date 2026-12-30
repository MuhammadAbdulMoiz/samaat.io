using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;

namespace Samaat.UI.Controls;

/// <summary>
/// Rows that stay when another one goes slide into the room it left, instead of jumping there. Put
/// <c>ui:Settle.Rows="True"</c> on the panel that holds the rows. Only a row coming or going moves the others: a window
/// being resized doesn't.
/// </summary>
public static class Settle
{
    public static readonly AttachedProperty<bool> RowsProperty = AvaloniaProperty.RegisterAttached<Panel, bool>("Rows", typeof(Settle));

    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(260);
    private static readonly ConditionalWeakTable<Panel, Watcher> Watchers = [];

    static Settle() => RowsProperty.Changed.AddClassHandler<Panel>((panel, e) =>
    {
        if (e.GetNewValue<bool>())
        {
            Watchers.GetValue(panel, p => new Watcher(p));
        }
    });

    public static bool GetRows(Panel panel) => panel.GetValue(RowsProperty);

    public static void SetRows(Panel panel, bool value) => panel.SetValue(RowsProperty, value);

    private sealed class Watcher
    {
        private readonly Panel _panel;
        private readonly Dictionary<Control, Glide> _moving = [];
        private Dictionary<Control, Point>? _before;

        public Watcher(Panel panel)
        {
            _panel = panel;
            panel.Children.CollectionChanged += OnRowsChanged;
            panel.LayoutUpdated += (_, _) => OnLaidOut();
        }

        private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // Where the rows stood before the change; several changes before the next layout count as one.
            _before ??= _panel.IsEffectivelyVisible && Motion.IsOn(_panel)
                ? _panel.Children.Where(c => c.Bounds.Height > 0).ToDictionary(c => c, Shown)
                : null;
        }

        private static Point Shown(Control row) => row.Bounds.Position + new Point(Motion.GetSlide(row), Motion.GetRise(row));

        private void OnLaidOut()
        {
            if (_before is not { } before)
            {
                return;
            }

            _before = null;
            foreach (var row in _panel.Children)
            {
                if (before.TryGetValue(row, out var was) && was - row.Bounds.Position is var way && (Math.Abs(way.X) > 0.5 || Math.Abs(way.Y) > 0.5))
                {
                    Move(row, way);
                }
            }
        }

        private void Move(Control row, Point way)
        {
            if (_moving.Remove(row, out var earlier))
            {
                earlier.Stop();
            }

            _moving[row] = Glide.Run(row, Duration, progress =>
            {
                Motion.SetSlide(row, way.X * (1 - progress));
                Motion.SetRise(row, way.Y * (1 - progress));
            }, () => _moving.Remove(row));
        }
    }
}
