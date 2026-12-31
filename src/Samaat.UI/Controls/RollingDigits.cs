using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Samaat.UI.Controls;

/// <summary>
/// A level that rolls like an odometer when it changes: only the digits that changed move, up when it rises and down when
/// it falls. Another device's level, a dash, and any change with "Reduce motion" on are simply there.
/// </summary>
public class RollingDigits : TextBlock
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(420);

    private bool _switching;
    private Glide? _roll;
    private double _progress = 1;
    private string _from = "";
    private bool _rising;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    /// <summary>Digits are moving right now.</summary>
    public bool IsRolling => _progress < 1;

    protected override void OnDataContextBeginUpdate()
    {
        base.OnDataContextBeginUpdate();
        _switching = true;
    }

    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        _switching = false;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
        {
            var (from, to) = change.GetOldAndNewValue<string?>();
            Roll(from ?? "", to ?? "");
        }
    }

    /// <summary>False while the text changes for another reason than the level: another device, or counting up.</summary>
    protected virtual bool CanRoll => !_switching;

    private void Roll(string from, string to)
    {
        _roll?.Stop();
        _progress = 1;
        if (!CanRoll || !IsLoaded || !IsEffectivelyVisible || !Motion.IsOn(this) || Number(from) is not { } old || Number(to) is not { } now || old == now)
        {
            return;
        }

        (_from, _rising) = (from, now > old);
        _roll = Glide.Run(this, Duration, progress =>
        {
            _progress = progress;
            InvalidateVisual();
        });
    }

    /// <summary>The number in "81" or "81%"; null when there is none.</summary>
    private static int? Number(string text) =>
        int.TryParse(text.TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        if (_progress >= 1 || Text is not { Length: > 0 } text)
        {
            base.RenderTextLayout(context, origin);
            return;
        }

        var height = TextLayout.Height;
        using (context.PushClip(new Rect(origin, new Size(Math.Max(TextLayout.WidthIncludingTrailingWhitespace, 1), height))))
        {
            for (var i = 0; i < text.Length; i++)
            {
                // Digits are paired from the right: 100 to 99 changes the ones and the tens, and the hundreds just go.
                var was = i - text.Length + _from.Length;
                var old = was >= 0 ? _from[was] : ' ';
                var place = origin + new Point(TextLayout.HitTestTextPosition(i).X, 0);
                if (old == text[i])
                {
                    Draw(text[i], place, 1);
                    continue;
                }

                var travel = _rising ? height : -height;
                Draw(old, place - new Point(0, travel * _progress), 1 - _progress);
                Draw(text[i], place + new Point(0, travel * (1 - _progress)), _progress);
            }
        }

        void Draw(char character, Point at, double opacity)
        {
            if (character == ' ')
            {
                return;
            }

            using var layout = new TextLayout(character.ToString(), new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontFeatures, FontSize, Foreground);
            using (context.PushOpacity(opacity))
            {
                layout.Draw(context, at);
            }
        }
    }
}
