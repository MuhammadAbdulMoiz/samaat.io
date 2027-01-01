using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.UI.Solids;

namespace Samaat.UI.Controls;

/// <summary>
/// A picture of something that stands on the floor. An earbud's stem leans, so the picture's middle isn't where it touches
/// the ground; this moves the picture until that spot is over its ring's middle, or as near as its place allows.
/// On a <see cref="Turntable"/>, and once the model of its <see cref="Solid"/> is built, it shows that instead: the same
/// view, drawn for exactly the pixels it takes up, and from any side. Whenever that isn't possible the picture stays.
/// </summary>
public sealed class StandingImage : Image
{
    /// <summary>How far the picture may lean out of its own place on either side.</summary>
    public static readonly StyledProperty<double> OverhangProperty = AvaloniaProperty.Register<StandingImage, double>(nameof(Overhang), 28);

    /// <summary>The piece in 3D, or null for a picture that only stands.</summary>
    public static readonly StyledProperty<SolidPiece?> SolidProperty = AvaloniaProperty.Register<StandingImage, SolidPiece?>(nameof(Solid));

    private const int Sample = 32;

    /// <summary>The model is never drawn with more pixels across than this; a larger one is stretched.</summary>
    private const int MostPixels = 720;

    private static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(180);

    /// <summary>
    /// How finely a moving model is drawn, as a share of the pixels it takes up. It follows how fast this computer is, so the
    /// movement stays smooth, and what stands still is always drawn in full.
    /// </summary>
    private static double _movingShare = 1;

    private readonly WriteableBitmap?[] _canvases = new WriteableBitmap?[2];
    private CancellationTokenSource _wanted = new(); // ends when another model, or none, is asked for
    private Turntable? _table;
    private ModelPainter? _painter;
    private IImage? _still;
    private uint[] _pixels = [];
    private int _shown = -1, _version;
    private double _fade, _angle;
    private bool _moving, _painting, _again, _quick;
    private (int Frame, double Angle, bool Fine) _drawn;
    private (int Frame, int Left, int Top) _place; // where the picture's frame is on the canvas on show

    static StandingImage()
    {
        AffectsArrange<StandingImage>(OverhangProperty);
        ClipToBoundsProperty.OverrideDefaultValue<StandingImage>(false); // a turning earbud swings out of its picture's frame
    }

    protected override Type StyleKeyOverride => typeof(Image);

    public double Overhang
    {
        get => GetValue(OverhangProperty);
        set => SetValue(OverhangProperty, value);
    }

    public SolidPiece? Solid
    {
        get => GetValue(SolidProperty);
        set => SetValue(SolidProperty, value);
    }

    /// <summary>The model itself is on show, not its picture.</summary>
    public bool IsSolid => _shown >= 0;

    /// <summary>What touches the ground, from 0 (the picture's left edge) to 1.</summary>
    public (double From, double To) Ground { get; private set; } = (0.3, 0.7);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty)
        {
            if (Source is not SolidImage)
            {
                _still = Source;
                Ground = GroundOf(Source as Bitmap);
            }
        }
        else if (change.Property == SolidProperty)
        {
            var (was, now) = change.GetOldAndNewValue<SolidPiece?>();
            if (_shown >= 0 && was is not null && now is not null && was with { Holds = now.Holds } == now)
            {
                Refill(now); // the same case with another bud in it: it stays on show, turned as it is
                return;
            }

            Forget();
            _table?.Reset();
            Show();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _table = this.FindAncestorOfType<Turntable>();
        _table?.Add(this);
        _angle = _table?.Angle ?? 0;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Forget();
        _table?.Remove(this);
        _table = null;
    }

    /// <summary>The model turned to an angle; while it moves it may be drawn more roughly, and then once more in full.</summary>
    internal void ShowSide(double angle, bool moving)
    {
        (_angle, _moving) = (angle, moving);
        Paint();
    }

    /// <summary>Whatever is being built for this control isn't wanted any more.</summary>
    private CancellationToken Anew()
    {
        _wanted.Cancel();
        _wanted = new CancellationTokenSource();
        return _wanted.Token;
    }

    private void Forget()
    {
        _version++;
        Anew();
        _painter = null;
        _shown = -1;
        _again = false;
        if (Source is SolidImage)
        {
            SetCurrentValue(SourceProperty, _still); // the binding stays: the next picture arrives as before
        }

        foreach (ref var canvas in _canvases.AsSpan())
        {
            canvas?.Dispose();
            canvas = null;
        }

        _table?.PiecesChanged();
        InvalidateVisual();
    }

    /// <summary>Has the model built once it's really on show, and drawn.</summary>
    private async void Show()
    {
        if (Solid is not { } solid || _table is null || !IsEffectivelyVisible || Bounds.Width < 1)
        {
            return;
        }

        if (_painter is null)
        {
            var version = _version;
            var painter = await solid.PainterAsync(_wanted.Token);
            if (version != _version)
            {
                return; // another model by now, or the page is gone
            }

            _painter = painter;
        }

        Paint();
    }

    private async void Refill(SolidPiece solid)
    {
        var version = _version;
        var painter = await solid.PainterAsync(Anew());
        if (painter is not null && version == _version && Solid == solid)
        {
            _painter = painter;
            _drawn = default;
            _quick = true; // at once, as while it moves: the bud is on its way already. Then in full.
            Paint();
        }
    }

    /// <summary>The pixels the picture's frame takes up on the screen.</summary>
    private int PixelsAcross() => TopLevel.GetTopLevel(this) is { } root && this.TransformToVisual(root) is { } place
        ? (int)Math.Round(Bounds.Width * Math.Sqrt(Math.Abs(place.GetDeterminant())) * root.RenderScaling)
        : 0;

    private async void Paint()
    {
        if (_painting)
        {
            _again = true; // the one that is on its way first, then the newest angle
            return;
        }

        var full = Math.Min(PixelsAcross(), MostPixels);
        if (_painter is not { } painter || full < 8)
        {
            return;
        }

        var (angle, fine, version) = (_angle, !_moving && !_quick, _version);
        _again |= _quick;
        _quick = false;
        var frame = fine ? full : Math.Max(8, (int)(full * _movingShare));
        if (_shown >= 0 && _drawn == (frame, angle, fine))
        {
            return;
        }

        _painting = true;
        var (width, height, left, top) = painter.Canvas(frame);
        if (_pixels.Length < width * height)
        {
            _pixels = new uint[width * height];
        }

        var pixels = _pixels;
        var from = Stopwatch.GetTimestamp();
        try
        {
            await Task.Run(() => painter.Paint(pixels, frame, (float)angle, fine ? 3 : 2));
        }
        finally
        {
            _painting = false; // also when it fails: one bad drawing mustn't hold up every model after it
        }

        var took = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
        if (version != _version)
        {
            _again = false;
            Show(); // nothing to do unless another model is waiting
            return;
        }

        if (!fine)
        {
            // Slowly back up, so it doesn't swing
            _movingShare = took > 20 ? Math.Max(0.6, _movingShare * 0.85) : took < 10 ? Math.Min(1, _movingShare * 1.03) : _movingShare;
        }

        _place = (frame, left, top);
        Put(pixels, width, height);
        if (painter == _painter)
        {
            _drawn = (frame, angle, fine);
        }

        if (_again)
        {
            _again = false;
            Paint();
        }
    }

    /// <summary>Shows a finished drawing: on the canvas that isn't on the screen now.</summary>
    private void Put(uint[] pixels, int width, int height)
    {
        var next = _shown == 0 ? 1 : 0;
        ref var canvas = ref _canvases[next];
        if (canvas?.PixelSize != new PixelSize(width, height))
        {
            canvas?.Dispose();
            canvas = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        }

        using (var target = canvas.Lock())
        {
            var bytes = MemoryMarshal.AsBytes(pixels.AsSpan());
            var row = new byte[width * 4];
            for (var y = 0; y < height; y++)
            {
                bytes.Slice(y * row.Length, row.Length).CopyTo(row);
                Marshal.Copy(row, 0, target.Address + (y * target.RowBytes), row.Length);
            }
        }

        _shown = next;
        if (Source is not SolidImage && _still is not null)
        {
            _fade = 0;
            SetCurrentValue(SourceProperty, new SolidImage(this, _still));
            _table?.PiecesChanged();
            Glide.Run(this, FadeIn, share =>
            {
                _fade = share;
                InvalidateVisual();
            });
        }

        InvalidateVisual();
    }

    private void DrawSolid(DrawingContext context, Rect place)
    {
        if (_shown < 0 || _canvases[_shown] is not { } canvas)
        {
            return;
        }

        // The frame of the picture is this control's place; what swings out of it is drawn around it
        var (frame, left, top) = _place;
        var pixel = place.Width / frame;
        using (context.PushOpacity(_fade))
        {
            context.DrawImage(canvas, new Rect(canvas.Size),
                new Rect(place.X - (left * pixel), place.Y - (top * pixel), canvas.PixelSize.Width * pixel, canvas.PixelSize.Height * pixel));
        }
    }

    /// <summary>What the control shows in place of the picture: the model, over the picture while it fades in.</summary>
    private sealed class SolidImage(StandingImage owner, IImage still) : IImage
    {
        public Size Size { get; } = still.Size;

        public void Draw(DrawingContext context, Rect sourceRect, Rect destRect)
        {
            if (owner._fade < 1)
            {
                using (context.PushOpacity(1 - owner._fade))
                {
                    still.Draw(context, sourceRect, destRect);
                }
            }

            owner.DrawSolid(context, destRect);
        }
    }

    protected override void ArrangeCore(Rect finalRect)
    {
        var width = DesiredSize.Width - Margin.Left - Margin.Right;
        var room = Math.Max(0, (finalRect.Width - DesiredSize.Width) / 2) + Overhang;
        var shift = (0.5 - ((Ground.From + Ground.To) / 2)) * width;
        base.ArrangeCore(finalRect.Translate(new Vector(Math.Clamp(shift, -room, room), 0)));
        if (Solid is not null)
        {
            Dispatcher.UIThread.Post(Show, DispatcherPriority.Background); // on show for the first time, or in another size
        }
    }

    /// <summary>The part of the picture's width its lowest eighth takes up.</summary>
    public static (double From, double To) GroundOf(Bitmap? picture)
    {
        if (picture is null || picture.PixelSize.Width < 1 || picture.PixelSize.Height < 1)
        {
            return (0.3, 0.7);
        }

        try
        {
            using var small = picture.CreateScaledBitmap(new PixelSize(Sample, Sample), BitmapInterpolationMode.MediumQuality);
            var pixels = new byte[Sample * Sample * 4];
            var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                small.CopyPixels(new PixelRect(0, 0, Sample, Sample), pinned.AddrOfPinnedObject(), pixels.Length, Sample * 4);
            }
            finally
            {
                pinned.Free();
            }

            bool Solid(int x, int y) => pixels[(((y * Sample) + x) * 4) + 3] > 128;
            var lowest = Enumerable.Range(0, Sample).LastOrDefault(y => Enumerable.Range(0, Sample).Any(x => Solid(x, y)), -1);
            var touching = Enumerable.Range(0, Sample)
                .Where(x => Enumerable.Range(Math.Max(0, lowest - (Sample / 8)), Math.Min(lowest, Sample / 8) + 1).Any(y => Solid(x, y)))
                .ToList();
            return touching.Count == 0 ? (0.3, 0.7) : ((double)touching[0] / Sample, (touching[^1] + 1.0) / Sample);
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return (0.3, 0.7); // a picture that can't be read just stands as it is
        }
    }
}
