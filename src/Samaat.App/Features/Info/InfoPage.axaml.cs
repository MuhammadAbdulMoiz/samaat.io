using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Samaat.App.Features.Overview;
using Samaat.Core.Diagnostics;

namespace Samaat.App.Features.Info;

public partial class InfoPage : UserControl
{
    public InfoPage()
    {
        InitializeComponent();
    }

    private void OnCopyReport(object? sender, RoutedEventArgs e) => _ = SamaatLog.Guard("Diagnostics", "Copying the report", async () =>
    {
        if (DataContext is DeviceViewModel { Info: { } info } && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(info.BuildReport());
            (CopyLabel.Text, CopyIcon.IsOther) = ("Copied", true);
            await Task.Delay(TimeSpan.FromSeconds(2));
            (CopyLabel.Text, CopyIcon.IsOther) = ("Copy report", false);
        }
    });

    private void OnSaveReport(object? sender, RoutedEventArgs e) => _ = SamaatLog.Guard("Diagnostics", "Saving the report", async () =>
    {
        if (DataContext is not DeviceViewModel { Info: { } info } || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save diagnostics report",
            SuggestedFileName = $"samaat-report-{DateTime.Now:yyyyMMdd-HHmm}.txt",
            DefaultExtension = "txt",
        });
        if (file is null)
        {
            return;
        }

        try
        {
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(info.BuildReport());
        }
        catch
        {
            SaveLabel.Text = "Couldn't save";
            throw; // Guard logs it
        }

        SaveLabel.Text = "Saved";
        await Task.Delay(TimeSpan.FromSeconds(2));
        SaveLabel.Text = "Save report";
    });
}
