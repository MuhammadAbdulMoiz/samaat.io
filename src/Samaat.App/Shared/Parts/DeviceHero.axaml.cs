using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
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
}
