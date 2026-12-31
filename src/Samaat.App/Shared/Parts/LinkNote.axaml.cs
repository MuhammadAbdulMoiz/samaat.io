using Avalonia.Controls;
using Avalonia.Interactivity;
using Samaat.App.Shared.Controls;

namespace Samaat.App.Shared.Parts;

public partial class LinkNote : UserControl
{
    public LinkNote() => InitializeComponent();

    private void OnPressed(object? sender, RoutedEventArgs e) => LinkFocus.Follow((Button)sender!);
}
