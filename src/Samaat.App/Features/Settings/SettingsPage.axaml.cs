using Avalonia.Controls;

namespace Samaat.App.Features.Settings;

public partial class SettingsPage : UserControl
{
    /// <summary>Below this width the groups sit above the settings instead of beside them.</summary>
    public const double NarrowWidth = 640;

    public SettingsPage()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Groups.Classes.Set("narrow", e.NewSize.Width < NarrowWidth);
    }
}
