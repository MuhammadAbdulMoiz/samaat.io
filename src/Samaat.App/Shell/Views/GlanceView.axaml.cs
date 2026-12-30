using Avalonia.Controls;

namespace Samaat.App.Shell.Views;

public partial class GlanceView : UserControl
{
    /// <summary>Below this width Glance is the small window beside other work: levels and noise control only.</summary>
    public const double RoomyWidth = 640;

    public GlanceView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Classes.Set("roomy", e.NewSize.Width >= RoomyWidth);
    }
}
