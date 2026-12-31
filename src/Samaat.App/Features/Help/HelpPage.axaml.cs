using Avalonia.Controls;
using Avalonia.Threading;

namespace Samaat.App.Features.Help;

public partial class HelpPage : UserControl
{
    public HelpPage()
    {
        InitializeComponent();
        // Help opens ready to type in.
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => SearchBox.Focus(), DispatcherPriority.Loaded);
    }
}
