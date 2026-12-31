using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Samaat.App.Features.Phone;
using Samaat.UI.Help;

namespace Samaat.App.Shell;

// Help, the way back, what the keyboard shortcuts do, and what shows before the first devices are found.
public sealed partial class MainWindowViewModel
{
    /// <summary>How long nothing shows while Samaat looks for earbuds; usually they are there before this.</summary>
    public static readonly TimeSpan QuietStart = TimeSpan.FromMilliseconds(300);

    private AppSection _cameFrom;
    private ITimer? _quietStart;

    public HelpViewModel Help { get; } = new(HelpFor.Computer);

    public bool IsHelp => Section == AppSection.Help;

    /// <summary>Settings and Help belong to the app, not to a device.</summary>
    public bool IsAppPage => IsSettings || IsHelp;

    /// <summary>The outline of a page while Samaat looks for earbuds the first time.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoDevicesText))]
    public partial bool IsLooking { get; private set; }

    public string NoDevicesText => _quietStart is null ? "None right now" : "Looking…";

    /// <summary>A phone's code is waiting for an answer in Settings: the rest of the window steps back.</summary>
    public bool IsAnswerDue => IsSettings && Settings.IsPhone && PhoneLink?.HasRequest == true;

    private void WatchTheStart() =>
        _quietStart = _time.CreateTimer(_ => Avalonia.Threading.Dispatcher.UIThread.Post(() => IsLooking = _quietStart is not null), null, QuietStart, Timeout.InfiniteTimeSpan);

    private void EndTheStart()
    {
        _quietStart?.Dispose();
        _quietStart = null;
        IsLooking = false;
        OnPropertyChanged(nameof(NoDevicesText));
    }

    private void WatchForAnswers()
    {
        void Look(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(IsAnswerDue));
        Settings.PropertyChanged += Look;
        if (PhoneLink is INotifyPropertyChanged link)
        {
            link.PropertyChanged += Look;
        }
    }

    /// <summary>Esc, Alt+Left and the mouse's back button: out of Settings or Help to where you were, or to Overview.</summary>
    [RelayCommand]
    private void GoBack() => Section = IsAppPage ? _cameFrom : AppSection.Overview;

    // Keys act on the one device on screen; on Settings and Help there is none, and on Glance it could be any of them.
    private Features.Overview.DeviceViewModel? OnScreen => IsAppPage || IsGlance ? null : SelectedDevice;

    [RelayCommand]
    private void ShowPage(AppSection section)
    {
        if (SelectedDevice is not null && !IsGlance)
        {
            Section = section;
        }
    }

    /// <summary>1 is the first mode in the row.</summary>
    [RelayCommand]
    private async Task ChooseNoiseAsync(string number)
    {
        if (OnScreen?.NoiseControl is { CanControl: true } noise && noise.Modes.ElementAtOrDefault(int.Parse(number, System.Globalization.CultureInfo.InvariantCulture) - 1) is { IsSelected: false } mode)
        {
            await mode.SelectCommand.ExecuteAsync(null);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task NextNoiseAsync()
    {
        if (OnScreen?.NoiseControl is { CanControl: true, Modes.Count: > 1 } noise)
        {
            var now = noise.Modes.ToList().FindIndex(m => m.IsSelected);
            await noise.Modes[(now + 1) % noise.Modes.Count].SelectCommand.ExecuteAsync(null);
        }
    }

    [RelayCommand]
    private async Task ToggleLinkAsync()
    {
        if (OnScreen is { HasPcLink: true } device)
        {
            await (device.IsConnected ? device.DisconnectCommand : device.ConnectCommand).ExecuteAsync(null);
        }
    }

    [RelayCommand]
    private void StepDevice(string step)
    {
        if (VisibleDevices.Count > 1 && SelectedDevice is { } device && !IsGlance)
        {
            var next = VisibleDevices.IndexOf(device) + int.Parse(step, System.Globalization.CultureInfo.InvariantCulture);
            SelectDevice(VisibleDevices[(next + VisibleDevices.Count) % VisibleDevices.Count]);
        }
    }
}
