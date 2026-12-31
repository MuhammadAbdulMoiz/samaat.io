using Avalonia.Controls;
using Avalonia.Interactivity;
using Samaat.Core.Diagnostics;
using Samaat.UI.Controls;

namespace Samaat.App.Features.Details;

public partial class BluetoothDetailsPage : UserControl
{
    public BluetoothDetailsPage()
    {
        InitializeComponent();
    }

    private void OnCopyRow(object? sender, RoutedEventArgs e) => _ = SamaatLog.Guard("Bluetooth details", "Copying a value", async () =>
    {
        if (sender is Button { DataContext: DetailsRow row } button && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(row.Value);
            ToolTip.SetTip(button, "Copied");
            if (button.Content is SwapIcon icon)
            {
                icon.IsOther = true;
                await Task.Delay(TimeSpan.FromSeconds(2));
                icon.IsOther = false;
                ToolTip.SetTip(button, row.CopyLabel);
            }
        }
    });
}
