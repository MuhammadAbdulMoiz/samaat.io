using System.ComponentModel;
using Avalonia;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Controls;
using Samaat.App.Features.Settings;
using Samaat.Core.Settings;

namespace Samaat.App.Shell;

public partial class MainWindow : Window
{
    /// <summary>Below this window width the sidebar collapses to an icon rail.</summary>
    public const double CompactWidth = 900;

    /// <summary>The window's minimum width; Glance is built to work in a smaller window.</summary>
    public const double StandardMinWidth = 640;

    public const double GlanceMinWidth = 400;

    private MainWindowViewModel? _viewModel;
    private SettingsViewModel? _settings;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateCompact();
        Opened += (_, _) => UpdateCompact();
        DataContextChanged += (_, _) => Attach();
    }

    // Esc waits its turn: an open menu or drop-down closes first. The mouse's back button does the same as Alt+Left.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e is { Key: Key.Escape, KeyModifiers: KeyModifiers.None } && ViewModel is { } viewModel)
        {
            viewModel.GoBackCommand.Execute(null);
            e.Handled = true;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.Handled && e.GetCurrentPoint(this).Properties.IsXButton1Pressed && ViewModel is { } viewModel)
        {
            viewModel.GoBackCommand.Execute(null);
            e.Handled = true;
        }
    }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    private void UpdateCompact()
    {
        if (ViewModel is { } viewModel)
        {
            viewModel.SetWindowNarrow(Bounds.Width < CompactWidth);
        }
    }

    // Every page starts at its top: the scroll position belongs to the page that was left, not the one that opens.
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.Section) or nameof(MainWindowViewModel.SelectedDevice))
        {
            Workspace.Offset = default;
        }

        if (e.PropertyName is nameof(MainWindowViewModel.Section))
        {
            // The page's panels arrive once they exist (Samaat.UI, Motion.axaml).
            Classes.Set("arriving", true);
            Dispatcher.UIThread.Post(() => Classes.Set("arriving", false), DispatcherPriority.Background);
        }
    }

    private void Attach()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelChanged;
        }

        _viewModel = ViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelChanged;
            _viewModel.PickPicture = PickPictureAsync;
        }

        if (_settings is not null)
        {
            _settings.PropertyChanged -= OnSettingsChanged;
        }

        _settings = ViewModel?.Settings;
        if (_settings is not null)
        {
            _settings.PropertyChanged += OnSettingsChanged;
        }

        UpdateCompact();
        ApplyMotion();
        ApplyLayout();
    }

    private async Task<Stream?> PickPictureAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose a picture of your earbuds",
            FileTypeFilter = [new FilePickerFileType("Pictures") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp"], MimeTypes = ["image/png", "image/jpeg", "image/webp"] }, FilePickerFileTypes.All],
        });
        return files.Count == 0 ? null : await files[0].OpenReadAsync();
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.ReduceMotion))
        {
            ApplyMotion();
        }
        else if (e.PropertyName == nameof(SettingsViewModel.Dashboard))
        {
            ApplyLayout();
            Workspace.Offset = default;
            // Let the bindings show the new layout first, then rescue keyboard focus if it was left on a hidden control.
            Dispatcher.UIThread.Post(KeepFocus, DispatcherPriority.Loaded);
        }
    }

    // "motion" turns on every shared animation (Samaat.UI, Motion.axaml); "reduce-motion" turns off the few that older
    // styles always have: value glides, press feedback and the busy-bar sweep (Gauges.axaml).
    private void ApplyMotion()
    {
        var reduce = _settings?.ReduceMotion == true;
        Classes.Set("reduce-motion", reduce);
        Classes.Set("motion", !reduce);
    }

    private void ApplyLayout() =>
        MinWidth = _settings?.Dashboard == DashboardView.Glance ? GlanceMinWidth : StandardMinWidth;

    /// <summary>After a layout switch, focus moves to the new layout when the focused control was hidden by it.</summary>
    private void KeepFocus()
    {
        if (FocusManager?.GetFocusedElement() is Visual { IsEffectivelyVisible: true })
        {
            return;
        }

        Control? root = _settings?.Dashboard switch
        {
            DashboardView.Focus => FocusLayout,
            DashboardView.Glance => GlanceLayout,
            _ => DeviceLayout,
        };
        var target = root?.GetVisualDescendants().OfType<InputElement>()
            .FirstOrDefault(e => e.Focusable && e.IsEffectivelyVisible && e.IsEffectivelyEnabled && e is not ScrollViewer);
        // Unspecified: no focus ring after a mouse switch; Tab still continues from here.
        (target ?? (InputElement)LayoutButton).Focus(NavigationMethod.Unspecified);
    }
}
