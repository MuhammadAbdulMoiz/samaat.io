using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Samaat.UI.Controls;

/// <summary>
/// The place on the stage where a model can be turned: every <see cref="StandingImage"/> on it that has a model in 3D
/// turns with it, each about the spot it stands on. It follows a drag one to one, glides on when let go, and comes to rest
/// facing the front when it ends up close to it. Left and Right turn it in steps, Home brings the front back. With "Reduce
/// motion" it still follows the hand, but nothing moves by itself.
/// </summary>
public sealed class Turntable : Panel
{
    /// <summary>The earbuds have just connected: they swing round to the front while they come out of their case.</summary>
    public static readonly StyledProperty<bool> ArrivesProperty = AvaloniaProperty.Register<Turntable, bool>(nameof(Arrives));

    public static readonly DirectProperty<Turntable, bool> CanTurnProperty =
        AvaloniaProperty.RegisterDirect<Turntable, bool>(nameof(CanTurn), t => t.CanTurn);

    /// <summary>How far a drag turns it: across one piece (164 pixels) is half a turn.</summary>
    private const double PerPixel = 180.0 / 164;

    private const double KeyStep = 30, Fastest = 720, CloseToFront = 24, ArrivesFrom = -70;
    private const double Slack = 4; // a press that moves less than this is not a drag
    private static readonly TimeSpan OneTurn = TimeSpan.FromSeconds(4.2);

    private readonly List<StandingImage> _pieces = [];
    private readonly Stopwatch _clock = new();
    private readonly Queue<(double At, double X)> _trail = [];
    private double _speed, _target, _stiffness;
    private (double From, double To)? _round; // a whole turn that is under way
    private (double X, double Angle, bool Dragging)? _held;
    private bool _running;
    private double _seen;

    public Turntable()
    {
        Background = Brushes.Transparent; // the floor between the pieces can be grabbed too
    }

    public bool Arrives
    {
        get => GetValue(ArrivesProperty);
        set => SetValue(ArrivesProperty, value);
    }

    /// <summary>There is a model in 3D on it. Until then, and where only a picture is known, it's an ordinary panel.</summary>
    public bool CanTurn
    {
        get;
        private set
        {
            if (SetAndRaise(CanTurnProperty, ref field, value))
            {
                Focusable = value;
                Cursor = value ? new Cursor(StandardCursorType.SizeWestEast) : null;
            }
        }
    }

    /// <summary>How far it's turned, in degrees; 0 is the front.</summary>
    public double Angle { get; private set; }

    /// <summary>It's being turned, or still moving.</summary>
    public bool IsMoving => _running || _held is { Dragging: true };

    internal void Add(StandingImage piece)
    {
        _pieces.Add(piece);
        PiecesChanged();
    }

    internal void Remove(StandingImage piece)
    {
        _pieces.Remove(piece);
        PiecesChanged();
    }

    internal void PiecesChanged() => CanTurn = _pieces.Any(p => p.IsSolid);

    /// <summary>Another model: it starts from the front.</summary>
    internal void Reset()
    {
        if (!Arrives)
        {
            Stop();
            Turn(0);
        }
    }

    /// <summary>One calm turn all the way round; asked again while it turns, it comes to rest at the front.</summary>
    public void TurnAround()
    {
        if (!CanTurn)
        {
            return;
        }

        if (!Motion.IsOn(this))
        {
            Stop();
            Turn(Angle + 45); // step by step: every press shows another side
            return;
        }

        if (_round is not null)
        {
            _round = null;
            Settle(Math.Ceiling(Angle / 360) * 360, 5);
            return;
        }

        var front = Math.Round(Angle / 360) * 360;
        _round = (Angle, front + 360);
        Run();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ArrivesProperty && Arrives && CanTurn && Motion.IsOn(this))
        {
            _round = null;
            (Angle, _speed) = (ArrivesFrom, 0);
            Settle(0, 3.4);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Stop();
        _held = null;
        Angle = 0;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (CanTurn && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && !e.Handled)
        {
            // Caught where it is, also while it glides
            Stop();
            _held = (e.GetPosition(this).X, Angle, false);
            _trail.Clear();
            _clock.Restart();
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_held is not { } held)
        {
            return;
        }

        var x = e.GetPosition(this).X;
        if (!held.Dragging)
        {
            if (Math.Abs(x - held.X) < Slack)
            {
                return;
            }

            _held = held = (x, held.Angle, true); // from here, so it doesn't jump by the slack
            e.Pointer.Capture(this);
            ToolTip.SetServiceEnabled(this, false); // no words over the model while it's turned
        }

        e.Handled = true;
        _trail.Enqueue((_clock.Elapsed.TotalSeconds, x));
        while (_trail.Peek().At < _clock.Elapsed.TotalSeconds - 0.1)
        {
            _trail.Dequeue();
        }

        Turn(held.Angle + ((x - held.X) * PerPixel));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Handled |= _held is { Dragging: true };
        LetGo();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        LetGo();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!CanTurn || e.Handled || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        var from = _running && _round is null ? _target : Angle;
        double? to = e.Key switch
        {
            Key.Left => from - KeyStep,
            Key.Right => from + KeyStep,
            Key.Home => Math.Round(from / 360) * 360,
            _ => null,
        };
        if (to is { } angle)
        {
            e.Handled = true;
            _round = null;
            Settle(angle, 9);
        }
    }

    private void LetGo()
    {
        if (_held is not { } held)
        {
            return;
        }

        _held = null;
        ToolTip.SetServiceEnabled(this, true);
        if (!held.Dragging)
        {
            Turn(Angle); // caught and let go: it stays, and is drawn finely again
            return;
        }

        const double stiffness = 4.5;
        var (last, now) = (_trail.Count > 1 ? _trail.Peek() : default, _clock.Elapsed.TotalSeconds);
        var end = _trail.Count > 1 ? _trail.Last() : default;
        // A hand that rested before it let go doesn't throw
        _speed = end.At - last.At > 0.01 && now - end.At < 0.06 ? Math.Clamp((end.X - last.X) / (end.At - last.At) * PerPixel, -Fastest, Fastest) : 0;
        var rests = Angle + (Motion.IsOn(this) ? _speed / stiffness : 0);
        var front = Math.Round(rests / 360) * 360;
        Settle(Math.Abs(rests - front) < CloseToFront ? front : rests, stiffness);
    }

    /// <summary>Goes to an angle like something heavy on a good bearing: with the speed it has, and without swinging past.</summary>
    private void Settle(double target, double stiffness)
    {
        (_target, _stiffness) = (target, stiffness);
        if (!Motion.IsOn(this))
        {
            Stop();
            Turn(target);
            return;
        }

        Run();
    }

    private void Stop() => (_running, _round, _speed) = (false, null, 0);

    private void Turn(double angle)
    {
        Angle = angle;
        foreach (var piece in _pieces)
        {
            piece.ShowSide(angle, IsMoving);
        }
    }

    private void Run()
    {
        _clock.Restart();
        _seen = 0;
        if (!_running && TopLevel.GetTopLevel(this) is { } root)
        {
            _running = true;
            root.RequestAnimationFrame(_ => Next(root));
        }
    }

    private void Next(TopLevel root)
    {
        if (!_running)
        {
            return;
        }

        var now = _clock.Elapsed.TotalSeconds;
        var step = Math.Min(now - _seen, 0.05); // after a pause it goes on, it doesn't jump
        _seen = now;
        var angle = Angle;
        if (_round is { } round)
        {
            var t = Math.Min(now / OneTurn.TotalSeconds, 1);
            var share = t * t * t * ((t * ((6 * t) - 15)) + 10); // starts and ends without a jolt
            var before = angle;
            angle = round.From + ((round.To - round.From) * share);
            _speed = step > 0 ? (angle - before) / step : 0;
            _running = t < 1;
        }
        else
        {
            // A spring that is just stiff enough not to overshoot
            var away = angle - _target;
            var pull = (_speed + (_stiffness * away)) * step;
            var fade = Math.Exp(-_stiffness * step);
            _speed = (_speed - (_stiffness * pull)) * fade;
            angle = _target + ((away + pull) * fade);
            _running = Math.Abs(angle - _target) > 0.1 || Math.Abs(_speed) > 1;
        }

        if (!_running)
        {
            angle = _round?.To ?? _target;
            Stop();
            angle %= 360;
        }

        Turn(angle);
        if (_running)
        {
            root.RequestAnimationFrame(_ => Next(root));
        }
    }
}
