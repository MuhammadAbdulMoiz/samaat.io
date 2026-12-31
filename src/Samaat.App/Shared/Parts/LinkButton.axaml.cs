using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Samaat.App.Shared.Controls;

namespace Samaat.App.Shared.Parts;

public partial class LinkButton : UserControl
{
    public static readonly StyledProperty<bool> ShowsConnectProperty = AvaloniaProperty.Register<LinkButton, bool>(nameof(ShowsConnect));

    public LinkButton() => InitializeComponent();

    /// <summary>Connect takes the place of Disconnect once they're away. Off where a <see cref="LinkNote"/> offers it.</summary>
    public bool ShowsConnect
    {
        get => GetValue(ShowsConnectProperty);
        set => SetValue(ShowsConnectProperty, value);
    }

    private void OnPressed(object? sender, RoutedEventArgs e) => LinkFocus.Follow((Button)sender!);
}
