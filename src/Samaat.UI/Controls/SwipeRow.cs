using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.GestureRecognizers;

namespace Samaat.UI.Controls;

/// <summary>
/// A row that follows a finger to the left and shows what lies under it: the one thing people do most with it. Letting
/// go past <see cref="Far"/> does it, letting go earlier doesn't, and either way the row springs back. Scrolling up and
/// down still wins unless the finger clearly goes sideways. The same action must exist as a button elsewhere.
/// </summary>
public sealed class SwipeRow : Border
{
    public static readonly StyledProperty<ICommand?> CommandProperty = AvaloniaProperty.Register<SwipeRow, ICommand?>(nameof(Command));

    public static readonly StyledProperty<bool> CanSwipeProperty = AvaloniaProperty.Register<SwipeRow, bool>(nameof(CanSwipe), true);

    public static readonly DirectProperty<SwipeRow, bool> IsPastProperty = AvaloniaProperty.RegisterDirect<SwipeRow, bool>(nameof(IsPast), r => r.IsPast);

    /// <summary>How far the row has to go before letting go does something.</summary>
    public const double Far = 104;

    private static readonly TimeSpan BackDuration = TimeSpan.FromMilliseconds(320);

    private Glide? _back;

    public SwipeRow() => GestureRecognizers.Add(new Sideways(this));

    protected override Type StyleKeyOverride => typeof(Border);

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public bool CanSwipe
    {
        get => GetValue(CanSwipeProperty);
        set => SetValue(CanSwipeProperty, value);
    }

    /// <summary>Far enough: letting go now does it. What lies under the row lights up on this.</summary>
    public bool IsPast
    {
        get;
        private set => SetAndRaise(IsPastProperty, ref field, value);
    }

    private void Follow(double way)
    {
        _back?.Stop();
        var left = Math.Max(0, -way);
        Place(left <= Far ? left : Far + ((left - Far) * 0.3)); // past the point it gets heavier, so it is felt
        IsPast = left >= Far;
    }

    private void Place(double left) => Motion.SetSlide(this, -left);

    private void LetGo(bool act)
    {
        var from = -Motion.GetSlide(this);
        var does = act && IsPast && CanSwipe && Command is { } command && command.CanExecute(null) ? command : null;
        IsPast = false;
        _back = Glide.Run(this, BackDuration, progress => Place(from * (1 - progress)));
        does?.Execute(null);
    }

    private sealed class Sideways(SwipeRow row) : GestureRecognizer
    {
        private const double Slop = 12;

        private IPointer? _pointer;
        private Point _start;
        private bool _swiping;

        protected override void PointerPressed(PointerPressedEventArgs e)
        {
            // A mouse has the button on the page; here it would only get in the way of a click.
            if (row.CanSwipe && _pointer is null && e.Pointer.Type is PointerType.Touch or PointerType.Pen)
            {
                (_pointer, _start, _swiping) = (e.Pointer, e.GetPosition(row.Parent as Visual), false);
            }
        }

        protected override void PointerMoved(PointerEventArgs e)
        {
            if (e.Pointer != _pointer)
            {
                return;
            }

            var way = e.GetPosition(row.Parent as Visual) - _start;
            if (!_swiping)
            {
                if (Math.Abs(way.Y) > Slop)
                {
                    _pointer = null; // the list scrolls
                    return;
                }

                if (way.X > -Slop || Math.Abs(way.X) < Math.Abs(way.Y) * 1.5)
                {
                    return;
                }

                _swiping = true;
                Capture(e.Pointer); // the row's button lets go: this is no tap
                e.PreventGestureRecognition();
            }

            row.Follow(way.X + Slop);
            e.Handled = true;
        }

        protected override void PointerReleased(PointerReleasedEventArgs e)
        {
            if (e.Pointer == _pointer)
            {
                End(act: true);
            }
        }

        protected override void PointerCaptureLost(IPointer pointer)
        {
            if (pointer == _pointer)
            {
                End(act: false);
            }
        }

        private void End(bool act)
        {
            _pointer = null;
            if (_swiping)
            {
                _swiping = false;
                row.LetGo(act);
            }
        }
    }
}
