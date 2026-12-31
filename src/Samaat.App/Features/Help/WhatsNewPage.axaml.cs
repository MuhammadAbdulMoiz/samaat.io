using Avalonia.Controls;
using Avalonia.Threading;

namespace Samaat.App.Features.Help;

public partial class WhatsNewPage : UserControl
{
    public WhatsNewPage()
    {
        InitializeComponent();
        // FocusOn skips what is visible from the start, and after an update this page is.
        Loaded += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (DoneButton.IsEffectivelyVisible)
            {
                DoneButton.Focus();
            }
        }, DispatcherPriority.Loaded);
    }
}
