using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Features.Overview;

namespace Samaat.App.Shared.Controls;

/// <summary>
/// Disconnect gives way to Connect and the other way round, and both are off while the earbuds answer. Someone on the
/// keyboard would lose their place each time, so the focus goes to what can be pressed next: a button with the class
/// "linkAction" for the same device. After the mouse the focus stays away from it: a stray Space must not end the link.
/// </summary>
internal static class LinkFocus
{
    public static void Follow(Button pressed)
    {
        if (!pressed.IsFocused || !((IPseudoClasses)pressed.Classes).Contains(":focus-visible") || pressed.DataContext is not DeviceViewModel device)
        {
            return;
        }

        var top = TopLevel.GetTopLevel(pressed) is PopupRoot popup ? popup.ParentTopLevel : TopLevel.GetTopLevel(pressed);
        device.PropertyChanged += OnChanged;

        void OnChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DeviceViewModel.IsLinkBusy) && !device.IsLinkBusy)
            {
                device.PropertyChanged -= OnChanged;
                Dispatcher.UIThread.Post(() => GoTo(top, device), DispatcherPriority.Background); // after the new button is laid out
            }
        }
    }

    private static void GoTo(TopLevel? top, DeviceViewModel device) => top?.GetVisualDescendants().OfType<Button>()
        .FirstOrDefault(b => b.Classes.Contains("linkAction") && b.IsEffectivelyVisible && b.IsEffectivelyEnabled && ReferenceEquals(b.DataContext, device))
        ?.Focus(NavigationMethod.Tab);
}
