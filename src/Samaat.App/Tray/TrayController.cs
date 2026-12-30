using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Platform;
using Avalonia.Threading;
using Samaat.App.Features.Overview;
using Samaat.App.Features.Settings;
using Samaat.App.Shell;
using Samaat.Core.Diagnostics;
using Samaat.Core.Platform;

namespace Samaat.App.Tray;

/// <summary>The notification-area icon: the battery level itself, a tooltip with each piece, a menu per device, open/refresh/quit. UI thread only.</summary>
public sealed class TrayController : IDisposable
{
    private readonly IClassicDesktopStyleApplicationLifetime _desktop;
    private readonly MainWindow _window;
    private readonly MainWindowViewModel _viewModel;
    private readonly WindowIcon _logo;
    private readonly ITaskbarTheme _taskbar;
    private readonly TrayIcon _tray;
    private bool _drawnForLight;
    private IReadOnlyList<string> _menuLines = [];
    private bool _refreshPending;
    private bool _disposed;

    public TrayController(
        Application application,
        IClassicDesktopStyleApplicationLifetime desktop,
        MainWindow window,
        MainWindowViewModel viewModel,
        WindowIcon icon,
        ITaskbarTheme taskbar)
    {
        _desktop = desktop;
        _window = window;
        _viewModel = viewModel;
        _logo = icon;
        _taskbar = taskbar;
        _tray = new TrayIcon { Icon = icon, IsVisible = true };
        _tray.Clicked += (_, _) => Open();
        TrayIcon.SetIcons(application, [_tray]);
        taskbar.Changed += OnTaskbarChanged;

        viewModel.Devices.CollectionChanged += OnDevicesChanged;
        viewModel.Settings.PropertyChanged += OnSettingsChanged;
        foreach (var device in viewModel.Devices)
        {
            device.PropertyChanged += OnDeviceChanged;
        }

        Refresh();
    }

    /// <summary>What the icon shows right now; null is the plain logo.</summary>
    public TrayBadge? Badge { get; private set; }

    /// <summary>Set before a deliberate quit so the window's Closing handler lets it through.</summary>
    public bool Quitting { get; private set; }

    public void Open()
    {
        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
    }

    private void OpenPhoneSettings()
    {
        _viewModel.Section = AppSection.Settings;
        Open();
    }

    public void Quit()
    {
        Quitting = true;
        _desktop.Shutdown();
    }

    private void OnDevicesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (DeviceViewModel device in e.OldItems ?? Array.Empty<DeviceViewModel>())
        {
            device.PropertyChanged -= OnDeviceChanged;
        }

        foreach (DeviceViewModel device in e.NewItems ?? Array.Empty<DeviceViewModel>())
        {
            device.PropertyChanged += OnDeviceChanged;
        }

        RefreshSoon();
    }

    private void OnDeviceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DeviceViewModel.Levels) or nameof(DeviceViewModel.SummaryText) or nameof(DeviceViewModel.IsConnected) or nameof(DeviceViewModel.Name))
        {
            RefreshSoon();
        }
    }

    private void OnTaskbarChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(RefreshSoon);

    // The thresholds colour the charge and TrayBattery turns it off.
    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.TrayBattery) or nameof(SettingsViewModel.LowThreshold) or nameof(SettingsViewModel.CriticalThreshold))
        {
            RefreshSoon();
        }
    }

    // One reading changes several properties; the icon waits for the last of them, or it would flash through half-updated states.
    private void RefreshSoon()
    {
        if (_refreshPending)
        {
            return;
        }

        _refreshPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _refreshPending = false;
            if (!_disposed)
            {
                Refresh();
            }
        });
    }

    // Windows is only told about what really changed: most readings repeat the last one.
    private void Refresh()
    {
        var devices = _viewModel.Devices.Select(d => new TrayDevice(d.Name, d.SummaryText, d.IsConnected, d.HasPcLink) { Levels = d.Levels }).ToList();
        var badge = _viewModel.Settings.TrayBattery ? TraySummary.Badge(devices, (int)_viewModel.Settings.LowThreshold, (int)_viewModel.Settings.CriticalThreshold) : null;
        var light = _taskbar.IsLight;
        if (badge != Badge || (badge is not null && light != _drawnForLight))
        {
            Badge = badge;
            _drawnForLight = light;
            _tray.Icon = Draw(badge, light);
        }

        _tray.ToolTipText = TraySummary.Text(devices);

        var lines = devices.Zip(_viewModel.Devices, (d, vm) => $"{vm.Device.Identity.Id}\n{TraySummary.MenuLine(d)}\n{TraySummary.LinkItem(d)}").ToList();
        if (_tray.Menu is null || !lines.SequenceEqual(_menuLines))
        {
            _menuLines = lines;
            _tray.Menu = Menu(devices);
        }
    }

    private WindowIcon Draw(TrayBadge? badge, bool light)
    {
        try
        {
            return badge is { } shown ? TrayBadgeArt.Icon(shown, light) : _logo;
        }
        catch (Exception e)
        {
            SamaatLog.Warn("App", "Drawing the tray icon failed; showing the logo", e);
            return _logo;
        }
    }

    private NativeMenu Menu(IReadOnlyList<TrayDevice> devices)
    {
        var menu = new NativeMenu();
        foreach (var (device, vm) in devices.Zip(_viewModel.Devices))
        {
            menu.Add(new NativeMenuItem(TraySummary.MenuLine(device)) { IsEnabled = false });
            if (TraySummary.LinkItem(device) is { } link)
            {
                // The command ignores the click while a link operation is already running.
                menu.Add(Item(link, () => (device.Connected ? vm.DisconnectCommand : vm.ConnectCommand).Execute(null)));
            }
        }

        if (devices.Count > 0)
        {
            menu.Add(new NativeMenuItemSeparator());
        }

        foreach (var header in TraySummary.AppItems(_viewModel.PhoneHandoff))
        {
            menu.Add(Item(header, header switch
            {
                "Open Samaat" => Open,
                TraySummary.PairPhoneItem => OpenPhoneSettings,
                "Refresh devices" => () => _ = SamaatLog.Guard("App", "Refreshing devices", () => _viewModel.RefreshDevicesAsync()),
                _ => Quit,
            }));
        }

        return menu;
    }

    private static NativeMenuItem Item(string header, Action action)
    {
        var item = new NativeMenuItem(header);
        item.Click += (_, _) => action();
        return item;
    }

    public void Dispose()
    {
        _disposed = true;
        _viewModel.Devices.CollectionChanged -= OnDevicesChanged;
        _viewModel.Settings.PropertyChanged -= OnSettingsChanged;
        _taskbar.Changed -= OnTaskbarChanged;
        _taskbar.Dispose();
        foreach (var device in _viewModel.Devices)
        {
            device.PropertyChanged -= OnDeviceChanged;
        }

        _tray.IsVisible = false;
        _tray.Dispose();
    }
}
