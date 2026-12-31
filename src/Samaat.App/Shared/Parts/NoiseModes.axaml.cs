using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Features.Sound;
using Samaat.App.Shared.Controls;

namespace Samaat.App.Shared.Parts;

public partial class NoiseModes : UserControl
{
    /// <summary>The room a key needs for its picture beside its word.</summary>
    private const double KeyWidth = 116;

    public NoiseModes()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Fit();
        DataContextChanged += (_, _) => Fit();
    }

    // "Try again" goes away as it is pressed: the keyboard's place goes to the key it is about
    private void OnTryAgain(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { IsFocused: true })
        {
            Dispatcher.UIThread.Post(() => this.GetVisualDescendants().OfType<ChoiceKey>().FirstOrDefault(k => k.IsChosen)?.Focus(NavigationMethod.Tab), DispatcherPriority.Background);
        }
    }

    // Too narrow for every key to have its picture beside its word: all of them put it on top, so the row stays one row.
    private void Fit() =>
        Classes.Set("narrow", Bounds.Width > 0 && DataContext is NoiseControlViewModel noise && Bounds.Width < KeyWidth * noise.Modes.Count);
}
