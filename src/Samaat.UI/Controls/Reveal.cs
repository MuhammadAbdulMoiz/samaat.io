using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Samaat.UI.Controls;

/// <summary>
/// Shows a change from the place it was asked for: a picture of the screen as it was stays on top, and a hole in it grows
/// from the pressed button (another theme) or the tapped card (its page) until the new screen is all there is.
/// </summary>
public sealed class Reveal : Control
{
    /// <summary>On a button that changes the theme: its click spreads the new one from the button.</summary>
    public static readonly AttachedProperty<bool> SpreadsProperty = AvaloniaProperty.RegisterAttached<Button, bool>("Spreads", typeof(Reveal));

    /// <summary>
    /// A picture of the screen that takes longer than this would make the tap itself feel slow. Then the change is shown
    /// without it, from the next time on.
    /// </summary>
    private static readonly TimeSpan SlowestPicture = TimeSpan.FromMilliseconds(120);

    private static bool _tooSlowHere;

    private readonly RenderTargetBitmap _before;
    private readonly Rect _from;
    private readonly double _round;
    private double _progress;

    static Reveal() => Button.ClickEvent.AddClassHandler<Button>((button, _) =>
    {
        if (button.GetValue(SpreadsProperty) && TopLevel.GetTopLevel(button) is { } root && button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), root) is { } middle)
        {
            var theme = root.ActualThemeVariant;
            // The button's command runs right after this, before the screen is drawn again.
            Start(root, new Rect(middle, default(Size)), 0, TimeSpan.FromMilliseconds(520), () => root.ActualThemeVariant != theme);
        }
    });

    private Reveal(RenderTargetBitmap before, Rect from, double round)
    {
        (_before, _from, _round) = (before, from, round);
        IsHitTestVisible = false;
    }

    public static bool GetSpreads(Button button) => button.GetValue(SpreadsProperty);

    public static void SetSpreads(Button button, bool value) => button.SetValue(SpreadsProperty, value);

    /// <summary>
    /// Call before the change. <paramref name="from"/> is where the hole starts, in the window; a size of nothing makes it
    /// a circle. False when it won't be shown (Reduce motion, or a device that is too slow for it).
    /// </summary>
    /// <param name="worthIt">Asked once after the change: false when nothing changed after all.</param>
    public static bool Start(TopLevel root, Rect from, double round, TimeSpan duration, Func<bool>? worthIt = null)
    {
        var content = root.Content as Visual ?? root;
        if (_tooSlowHere || !Motion.IsOn(content) || OverlayLayer.GetOverlayLayer(content) is not { } layer || root.ClientSize is not { Width: >= 1, Height: >= 1 } size)
        {
            return false;
        }

        foreach (var earlier in layer.Children.OfType<Reveal>().ToList())
        {
            earlier.Remove();
        }

        var took = Stopwatch.StartNew();
        var scale = root.RenderScaling;
        var picture = new RenderTargetBitmap(PixelSize.FromSize(size, scale), new Vector(96 * scale, 96 * scale));
        picture.Render(root);
        _tooSlowHere = took.Elapsed > SlowestPicture;

        var reveal = new Reveal(picture, from, round) { Width = size.Width, Height = size.Height };
        layer.Children.Add(reveal);
        Dispatcher.UIThread.Post(() =>
        {
            if (worthIt?.Invoke() == false)
            {
                reveal.Remove();
                return;
            }

            Glide.Run(content, duration, progress =>
            {
                reveal._progress = progress;
                reveal.InvalidateVisual();
            }, reveal.Remove);
        }, DispatcherPriority.Loaded);
        return true;
    }

    private void Remove()
    {
        if (Parent is Panel layer)
        {
            layer.Children.Remove(this);
            // The last frame may still be drawing the picture.
            Dispatcher.UIThread.Post(_before.Dispose, DispatcherPriority.Background);
        }
    }

    public override void Render(DrawingContext context)
    {
        var all = new Rect(Bounds.Size);
        using (context.PushGeometryClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), Hole(all))))
        {
            context.DrawImage(_before, all);
        }
    }

    private Geometry Hole(Rect all)
    {
        if (_from.Width <= 0)
        {
            // A circle that reaches the farthest corner.
            var reach = new[] { all.TopLeft, all.TopRight, all.BottomLeft, all.BottomRight }.Max(c => Point.Distance(c, _from.Position));
            return new EllipseGeometry { Center = _from.Position, RadiusX = reach * _progress, RadiusY = reach * _progress };
        }

        var hole = new Rect(
            new Point(_from.X * (1 - _progress), _from.Y * (1 - _progress)),
            new Point(_from.Right + ((all.Right - _from.Right) * _progress), _from.Bottom + ((all.Bottom - _from.Bottom) * _progress)));
        return new RectangleGeometry(hole, _round * (1 - _progress), _round * (1 - _progress));
    }
}
