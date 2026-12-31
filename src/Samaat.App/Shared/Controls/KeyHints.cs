using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Samaat.App.Shared.Controls;

/// <summary>
/// Holding Ctrl or Alt for a moment shows each control's keys on the control itself, and letting go hides them. They are
/// drawn over the page, so nothing moves and nobody who doesn't look for them sees them.
/// </summary>
public sealed class KeyHints : Control
{
    /// <summary>The keys that do what this control does, such as "Ctrl+2".</summary>
    public static readonly AttachedProperty<string?> KeysProperty = AvaloniaProperty.RegisterAttached<KeyHints, Control, string?>("Keys");

    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<KeyHints, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<KeyHints, IBrush?>(nameof(Ink));

    /// <summary>Long enough that using a shortcut you know never flashes them.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(450);

    private readonly DispatcherTimer _wait;
    private Window? _window;

    static KeyHints() => AffectsRender<KeyHints>(FillProperty, InkProperty, IsVisibleProperty);

    public KeyHints()
    {
        IsHitTestVisible = false;
        IsVisible = false;
        _wait = new DispatcherTimer(Wait, DispatcherPriority.Input, (_, _) => Show());
        _wait.Stop();
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public IBrush? Ink
    {
        get => GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    public static string? GetKeys(Control control) => control.GetValue(KeysProperty);

    public static void SetKeys(Control control, string? value) => control.SetValue(KeysProperty, value);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = e.Root as Window;
        if (_window is not null)
        {
            _window.AddHandler(KeyDownEvent, OnDown, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
            _window.AddHandler(KeyUpEvent, OnUp, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
            _window.Deactivated += OnLeft;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Hide();
        if (_window is not null)
        {
            _window.RemoveHandler(KeyDownEvent, OnDown);
            _window.RemoveHandler(KeyUpEvent, OnUp);
            _window.Deactivated -= OnLeft;
            _window = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private static bool IsHeld(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt;

    private void OnDown(object? sender, KeyEventArgs e)
    {
        if (!IsHeld(e.Key))
        {
            _wait.Stop(); // they know the shortcut
        }
        else if (!IsVisible && !_wait.IsEnabled)
        {
            _wait.Start();
        }
    }

    private void OnUp(object? sender, KeyEventArgs e)
    {
        if (IsHeld(e.Key))
        {
            Hide();
        }
    }

    private void OnLeft(object? sender, EventArgs e) => Hide();

    private void Show()
    {
        _wait.Stop();
        IsVisible = true;
    }

    private void Hide()
    {
        _wait.Stop();
        IsVisible = false;
    }

    public override void Render(DrawingContext context)
    {
        if (_window is null)
        {
            return;
        }

        foreach (var control in _window.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c.IsEffectivelyEnabled))
        {
            if (GetKeys(control) is not { Length: > 0 } keys || control.TransformToVisual(this) is not { } place)
            {
                continue;
            }

            var on = new Rect(control.Bounds.Size).TransformToAABB(place);
            var text = new FormattedText(keys, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold), 11, Ink);
            var size = new Size(text.Width + 10, text.Height + 4);
            // On the control's top right corner, but never off the window.
            var at = new Point(
                Math.Clamp(on.Right - (size.Width * 0.75), 2, Math.Max(2, Bounds.Width - size.Width - 2)),
                Math.Clamp(on.Top - (size.Height * 0.35), 2, Math.Max(2, Bounds.Height - size.Height - 2)));
            context.DrawRectangle(Fill, null, new RoundedRect(new Rect(at, size), 5), BoxShadows.Parse("0 1 4 0 #40000000"));
            context.DrawText(text, at + new Point(5, 2));
        }
    }
}
