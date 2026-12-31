using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;

namespace Samaat.UI.Controls;

/// <summary>
/// Keeps keyboard focus in place when one control gives way to another, such as "Forget" to "Forget / Keep":
/// a control with <c>FocusOn.Shown="True"</c> takes focus when it appears, unless it was visible from the start.
/// </summary>
public static class FocusOn
{
    public static readonly AttachedProperty<bool> ShownProperty =
        AvaloniaProperty.RegisterAttached<InputElement, bool>("Shown", typeof(FocusOn));

    static FocusOn()
    {
        InputElement.IsVisibleProperty.Changed.AddClassHandler<InputElement>((element, e) =>
        {
            if (element.GetValue(ShownProperty) && e.GetNewValue<bool>() && element.IsLoadedInTree())
            {
                // After layout: a control that just became visible can't take focus yet.
                Dispatcher.UIThread.Post(() => element.Focus(), DispatcherPriority.Loaded);
            }
        });
    }

    public static bool GetShown(InputElement element) => element.GetValue(ShownProperty);

    public static void SetShown(InputElement element, bool value) => element.SetValue(ShownProperty, value);

    private static bool IsLoadedInTree(this InputElement element) => element is Avalonia.Controls.Control { IsLoaded: true };
}
