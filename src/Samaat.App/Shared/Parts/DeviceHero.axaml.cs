using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Samaat.App.Features.Overview;
using Samaat.UI.Controls;

namespace Samaat.App.Shared.Parts;

public partial class DeviceHero : UserControl
{
    public DeviceHero() => InitializeComponent();

    // The light sits behind the page's header too, so it belongs to the page; it follows whatever stands here.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (this.GetVisualAncestors().OfType<Panel>().SelectMany(p => p.Children).OfType<LitStage>().FirstOrDefault() is { } stage)
        {
            stage.Anchor = FloorPlan;
        }
    }

    private void OnTurnAround(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => FloorPlan.TurnAround();

    private void OnLooksOpened(object? sender, EventArgs e) => SetLooksOpen(true);

    private void OnLooksClosed(object? sender, EventArgs e) => SetLooksOpen(false);

    private void SetLooksOpen(bool open)
    {
        if (DataContext is DeviceViewModel device)
        {
            device.IsLookMenuOpen = open;
        }
    }
}
