using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Features.Overview;
using Samaat.App.Shell;

namespace Samaat.App.Shared.Parts;

public partial class LinkMenu : UserControl
{
    private DeviceViewModel? _open;
    private bool _byKeyboard;

    public LinkMenu() => InitializeComponent();

    private void OnOpening(object? sender, EventArgs e) => _byKeyboard = ((IPseudoClasses)Chip.Classes).Contains(":focus-visible");

    private void OnOpened(object? sender, EventArgs e)
    {
        if (_byKeyboard)
        {
            Dispatcher.UIThread.Post(ShowWhereFocusIs, DispatcherPriority.Input);
        }

        _open = DataContext as DeviceViewModel;
        if (_open is not null)
        {
            _open.PropertyChanged += OnDeviceChanged;
        }
    }

    // The panel puts the focus on its first button without a ring around it: someone on the keyboard couldn't see where they are.
    private void ShowWhereFocusIs()
    {
        if (Choices.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled) is { } first)
        {
            Chip.Focus();
            first.Focus(NavigationMethod.Tab);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_open is not null)
        {
            _open.PropertyChanged -= OnDeviceChanged;
            _open = null;
        }
    }

    // The answer is on the page itself (LinkNote), so the panel is done once there is one.
    private void OnDeviceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeviceViewModel.IsLinkBusy) && sender is DeviceViewModel { IsLinkBusy: false })
        {
            Chip.Flyout?.Hide();
        }
    }

    private void OnAllLinks(object? sender, RoutedEventArgs e)
    {
        Chip.Flyout?.Hide();
        if (TopLevel.GetTopLevel(this) is { DataContext: MainWindowViewModel main })
        {
            main.NavigateCommand.Execute(AppSection.Connections);
        }
    }
}
