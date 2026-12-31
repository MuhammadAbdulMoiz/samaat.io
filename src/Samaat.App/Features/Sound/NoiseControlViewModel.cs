using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.UI.Controls;

namespace Samaat.App.Features.Sound;

/// <summary>
/// Noise control for one device. Changes are shown optimistically, sent to the device, and rolled
/// back to the device's reported state if it doesn't confirm them.
/// </summary>
public sealed partial class NoiseControlViewModel : ObservableObject, IDisposable
{
    private readonly IEarbudDevice _device;
    private readonly INoiseControlFeature? _feature;
    private readonly Action<Action> _post;
    private readonly TimeProvider _time;
    private readonly LatestValueSender<int>? _ancSender;
    private readonly LatestValueSender<int>? _ambientSender;
    private int _busy;
    private int _switches; // numbers each mode choice, so an older one's answer can be told from the newest one's
    private NoiseMode? _wanted; // chosen but not confirmed yet
    private NoiseMode? _failed; // what "Try again" sends
    private NoiseMode _failedOn; // what the earbuds were on when it failed
    private bool _applying;

    public NoiseControlViewModel(IEarbudDevice device, Action<Action>? post = null, TimeProvider? time = null)
    {
        _device = device;
        _feature = device.GetFeature<INoiseControlFeature>();
        _post = post ?? (a => Dispatcher.UIThread.Post(a));
        _time = time ?? TimeProvider.System;

        Layout = NoiseControlPresentation.LayoutFor(_feature?.Options);
        if (_feature is not null)
        {
            var options = _feature.Options;
            foreach (var mode in NoiseControlPresentation.OrderedModes(options))
            {
                Modes.Add(new NoiseModeOptionViewModel(mode, SelectAsync, $"Alt+{Modes.Count + 1}"));
            }

            AncMin = options.AncLevel?.Min ?? 0;
            AncMax = options.AncLevel?.Max ?? 0;
            AmbientMin = options.AmbientLevel?.Min ?? 0;
            AmbientMax = options.AmbientLevel?.Max ?? 0;
            ShowWind = options.WindReduction;
            ShowConversation = options.ConversationAwareness;
            _ancSender = new LatestValueSender<int>((v, ct) => _feature.SetAncLevelAsync(v, ct));
            _ambientSender = new LatestValueSender<int>((v, ct) => _feature.SetAmbientLevelAsync(v, ct));
            _feature.Changed += OnFeatureChanged;
        }

        _device.ConnectionChanged += OnConnectionChanged;
        ApplyState();
    }

    public NoiseControlLayout Layout { get; }

    public bool IsSelector => Layout == NoiseControlLayout.Selector;

    public bool IsToggle => Layout == NoiseControlLayout.Toggle;

    public bool IsUnavailable => Layout == NoiseControlLayout.None;

    public bool HasExtras => ShowWind || ShowConversation;

    public string UnavailableTitle => DriverRetry.WaitsForConnection(_device)
        ? "Connect to use noise control"
        : DriverRetry.IsRetrying(_device) ? "Noise control isn't ready yet"
        : DriverRetry.GaveUp(_device) ? "Couldn't read noise control"
        : "Not available for this model yet";

    public string UnavailableText => DriverRetry.WaitsForConnection(_device)
        ? "Connect your earbuds and Samaat will read noise control from them."
        : DriverRetry.IsRetrying(_device) ? "Your earbuds haven't answered Samaat yet. It tries again by itself."
        : DriverRetry.GaveUp(_device) ? "Your earbuds didn't answer Samaat. Press F5 or reconnect them to try again."
        : _feature is null
        ? "Samaat can't control noise cancelling on this device yet. That needs support for this model's own protocol."
        : "This model doesn't have noise control.";

    public ObservableCollection<NoiseModeOptionViewModel> Modes { get; } = [];

    public int AncMin { get; }

    public int AncMax { get; }

    public int AmbientMin { get; }

    public int AmbientMax { get; }

    public bool ShowWind { get; }

    public bool ShowConversation { get; }

    /// <summary>The last command, so callers (and tests) can await it.</summary>
    public Task PendingCommand { get; private set; } = Task.CompletedTask;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedModeLabel), nameof(CaptionText), nameof(OutsideSound), nameof(ModeReach), nameof(FollowsNoise))]
    public partial NoiseMode SelectedMode { get; set; }

    /// <summary>How much of the outside world the earbuds let in (0 to 1), for the rings behind them.</summary>
    public double OutsideSound => NoiseControlPresentation.OutsideSound(
        _feature is not null && _device.Connection == ConnectionState.Connected ? SelectedMode : null);

    /// <summary>The same for the mode in the row, also while the earbuds are away: the picture over the keys always fits the chosen one.</summary>
    public double ModeReach => NoiseControlPresentation.OutsideSound(SelectedMode);

    /// <summary>What gets in comes and goes with the noise.</summary>
    public bool FollowsNoise => SelectedMode == NoiseMode.Adaptive;

    /// <summary>The earbuds are connected, so the mode on show is the one they're on.</summary>
    public bool IsReachable => _device.Connection == ConnectionState.Connected;

    /// <summary>Beside the title: what the chosen mode does, why it can't be changed right now, or that nobody tried it on a real pair.</summary>
    public string CaptionText => !CanControl || IsBusy ? StatusText.TrimEnd('.')
        : _feature?.Verification == Verification.Unverified ? "Not tried on a real pair yet"
        : NoiseControlPresentation.Description(SelectedMode);

    public string SelectedModeLabel => NoiseControlPresentation.Label(SelectedMode);

    [ObservableProperty]
    public partial bool IsAncOn { get; set; }

    [ObservableProperty]
    public partial double AncLevel { get; set; }

    [ObservableProperty]
    public partial double AmbientLevel { get; set; }

    [ObservableProperty]
    public partial bool WindReduction { get; set; }

    [ObservableProperty]
    public partial bool ConversationAwareness { get; set; }

    [ObservableProperty]
    public partial bool ShowAncLevel { get; set; }

    [ObservableProperty]
    public partial bool ShowAmbientLevel { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CaptionText))]
    public partial bool CanControl { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CaptionText))]
    public partial bool IsBusy { get; set; }

    /// <summary>A mode was chosen and the earbuds haven't confirmed it: its key is only outlined until they do.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSure))]
    public partial bool IsSwitching { get; private set; }

    /// <summary>The chosen mode is what the earbuds are on: not still being switched, and not the last one before they left.</summary>
    public bool IsSure => IsReachable && !IsSwitching;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorText { get; set; }

    /// <summary>A mode didn't come on, and sending it again makes sense.</summary>
    [ObservableProperty]
    public partial bool CanTryAgain { get; private set; }

    [RelayCommand]
    private Task TryAgainAsync() => _failed is { } mode ? SelectAsync(mode) : Task.CompletedTask;

    public bool HasError => ErrorText is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CaptionText))]
    public partial string StatusText { get; set; } = "";

    partial void OnIsAncOnChanged(bool value)
    {
        if (!_applying)
        {
            _ = SelectAsync(value ? NoiseMode.NoiseCancelling : NoiseMode.Off);
        }
    }

    partial void OnAncLevelChanged(double value)
    {
        if (!_applying && _ancSender is not null)
        {
            PendingCommand = RunAsync(_ => _ancSender.SubmitAsync((int)Math.Round(value)));
        }
    }

    partial void OnAmbientLevelChanged(double value)
    {
        if (!_applying && _ambientSender is not null)
        {
            PendingCommand = RunAsync(_ => _ambientSender.SubmitAsync((int)Math.Round(value)));
        }
    }

    partial void OnWindReductionChanged(bool value)
    {
        if (!_applying && _feature is not null)
        {
            PendingCommand = RunAsync(ct => _feature.SetWindReductionAsync(value, ct));
        }
    }

    partial void OnConversationAwarenessChanged(bool value)
    {
        if (!_applying && _feature is not null)
        {
            PendingCommand = RunAsync(ct => _feature.SetConversationAwarenessAsync(value, ct));
        }
    }

    private Task SelectAsync(NoiseMode mode)
    {
        if (_feature is null || (mode == SelectedMode && IsSure && !HasError))
        {
            return Task.CompletedTask; // nothing to change
        }

        // Optimistic: show the new mode now, roll back if the device doesn't confirm.
        _wanted = mode;
        IsSwitching = true;
        Applying(() => ShowMode(mode));
        PendingCommand = SwitchAsync(mode, ++_switches);
        return PendingCommand;
    }

    private async Task SwitchAsync(NoiseMode mode, int number)
    {
        var result = await SendAsync(ct => _feature!.SetModeAsync(mode, ct));
        if (number != _switches)
        {
            return; // a newer choice is on its way, and its answer is the one that counts
        }

        _wanted = null;
        IsSwitching = false;
        if (!result.Succeeded)
        {
            ErrorText = mode == NoiseMode.Off
                ? $"Couldn't turn noise control off. {result.UserMessage}"
                : $"Couldn't switch to {NoiseControlPresentation.Label(mode).ToLowerInvariant()}. {result.UserMessage}";
            _failedOn = _feature!.Current.Mode;
            _failed = mode;
            CanTryAgain = CanControl && result.Status != CommandStatus.Unsupported;
        }

        ApplyState();
    }

    private async Task RunAsync(Func<CancellationToken, Task<CommandResult>> command)
    {
        var result = await SendAsync(command);
        if (!result.Succeeded)
        {
            ErrorText = result.UserMessage;
            ApplyState();
        }
    }

    private void ForgetFailure()
    {
        ErrorText = null;
        CanTryAgain = false;
        _failed = null;
    }

    private async Task<CommandResult> SendAsync(Func<CancellationToken, Task<CommandResult>> command)
    {
        _busy++;
        IsBusy = true;
        ForgetFailure();
        UpdateStatus();

        var result = await CommandRunner.RunAsync(_device.Identity.Id, "Noise control change", command, _feature?.CommandTimeout ?? CommandRunner.DefaultTimeout, _time);

        _busy--;
        IsBusy = _busy > 0;
        UpdateStatus();
        return result;
    }

    private void OnFeatureChanged(object? sender, NoiseControlState state) => _post(() =>
    {
        if (_failed is not null && _feature!.Current.Mode != _failedOn)
        {
            ForgetFailure(); // the answer came late after all, or the mode was changed on the earbuds
        }

        ApplyState();
    });

    private void OnConnectionChanged(object? sender, EventArgs e) => _post(() =>
    {
        if (_device.Connection != ConnectionState.Connected)
        {
            // All of it was about a link that is gone. A late answer to the last choice counts for nothing now.
            _switches++;
            _wanted = null;
            IsSwitching = false;
            ForgetFailure();
        }

        ApplyState();
    });

    /// <summary>Shows what the device last reported.</summary>
    private void ApplyState()
    {
        Applying(() =>
        {
            if (_feature is not null)
            {
                var state = _feature.Current;
                var options = _feature.Options;
                ShowMode(_wanted ?? state.Mode);
                AncLevel = state.AncLevel ?? options.AncLevel?.Max ?? 0;
                AmbientLevel = state.AmbientLevel ?? options.AmbientLevel?.Min ?? 0;
                WindReduction = state.WindReduction ?? false;
                ConversationAwareness = state.ConversationAwareness ?? false;
            }

            CanControl = _device.Connection == ConnectionState.Connected && Layout != NoiseControlLayout.None
                && _feature?.Access != CapabilityAccess.ReadOnly;
        });
        OnPropertyChanged(nameof(OutsideSound));
        OnPropertyChanged(nameof(IsReachable));
        OnPropertyChanged(nameof(IsSure));
        OnPropertyChanged(nameof(UnavailableTitle));
        OnPropertyChanged(nameof(UnavailableText));
        UpdateStatus();
    }

    private void ShowMode(NoiseMode mode)
    {
        SelectedMode = mode;
        IsAncOn = mode == NoiseMode.NoiseCancelling;
        foreach (var option in Modes)
        {
            option.IsSelected = option.Mode == mode;
        }

        if (_feature is not null)
        {
            ShowAncLevel = NoiseControlPresentation.ShowsAncLevel(_feature.Options, mode);
            ShowAmbientLevel = NoiseControlPresentation.ShowsAmbientLevel(_feature.Options, mode);
        }
    }

    private void UpdateStatus()
    {
        StatusText = Layout == NoiseControlLayout.None ? ""
            : _device.Connection != ConnectionState.Connected ? "Connect your earbuds to change noise control."
            : IsSwitching ? SelectedMode == NoiseMode.Off ? "Turning noise control off…" : $"Switching to {SelectedModeLabel.ToLowerInvariant()}…"
            : IsBusy ? "Applying…"
            : _feature?.Access == CapabilityAccess.ReadOnly ? $"{ModeText}. Change it on your headphones."
            : _feature?.Verification == Verification.Unverified ? $"{ModeText}. Not tried on a real pair yet."
            : ModeText;
    }

    private string ModeText => SelectedMode == NoiseMode.Off ? "Noise control is off" : $"{SelectedModeLabel} is on";

    private void Applying(Action action)
    {
        _applying = true;
        try
        {
            action();
        }
        finally
        {
            _applying = false;
        }
    }

    public void Dispose()
    {
        _device.ConnectionChanged -= OnConnectionChanged;
        if (_feature is not null)
        {
            _feature.Changed -= OnFeatureChanged;
        }
    }
}

public sealed partial class NoiseModeOptionViewModel : ObservableObject
{
    public NoiseModeOptionViewModel(NoiseMode mode, Func<NoiseMode, Task> select, string keys = "")
    {
        Keys = keys;
        Mode = mode;
        // A key that turned itself off until the earbuds answer would refuse A, B, A and drop the keyboard's place.
        SelectCommand = new AsyncRelayCommand(() => select(mode), AsyncRelayCommandOptions.AllowConcurrentExecutions);
    }

    public NoiseMode Mode { get; }

    /// <summary>The keys that choose it, such as "Alt+1".</summary>
    public string Keys { get; }

    /// <summary>What it does and its keys, for the tooltip.</summary>
    public string Tip => $"{Label}: {char.ToLowerInvariant(Description[0])}{Description[1..]} ({Keys})";

    public string Label => NoiseControlPresentation.Label(Mode);

    public string Description => NoiseControlPresentation.Description(Mode);

    public string ShortLabel => NoiseControlPresentation.ShortLabel(Mode);

    /// <summary>The mode's picture.</summary>
    public ModeGlyphKind Glyph => Mode switch
    {
        NoiseMode.NoiseCancelling => ModeGlyphKind.Cancelling,
        NoiseMode.Adaptive => ModeGlyphKind.Adaptive,
        NoiseMode.Transparency => ModeGlyphKind.Transparency,
        _ => ModeGlyphKind.Off,
    };

    public IAsyncRelayCommand SelectCommand { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
