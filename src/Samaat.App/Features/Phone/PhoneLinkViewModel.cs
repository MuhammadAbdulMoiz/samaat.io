using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Samaat.Core.Devices;
using Samaat.Handoff;
using Samaat.Handoff.Bluetooth;

namespace Samaat.App.Features.Phone;

/// <summary>
/// Settings → Phone: pairing with phones running Samaat, and the paired list. Owns the <see cref="PhoneLinkHost"/>
/// and hands each device a <see cref="PhoneMoveViewModel"/> for the Links page.
/// </summary>
public sealed partial class PhoneLinkViewModel : ObservableObject, IAsyncDisposable
{
    private readonly PhoneLinkHost _host;
    private readonly Action<Action> _post;
    private readonly Action<string>? _onMessage;
    private readonly List<IEarbudDevice> _tracked = [];
    private IReadOnlyList<IEarbudDevice> _devices = [];

    // Kept here, not on the row: the rows are rebuilt whenever a phone comes or goes, and the question must survive that.
    private string? _confirmingForget;

    /// <param name="createHost">Builds the host around a function that returns this computer's current devices.</param>
    public PhoneLinkViewModel(Func<Func<IReadOnlyList<IEarbudDevice>>, PhoneLinkHost> createHost, Action<Action>? post = null, Action<string>? onMessage = null)
    {
        _post = post ?? (a => Dispatcher.UIThread.Post(a));
        _onMessage = onMessage;
        _host = createHost(() => _devices);
        _host.Changed += (_, _) => _post(Refresh);
        _host.PairingRequested += (_, request) => _post(() => ShowRequest(request));
        _host.Activity += (_, activity) => _post(() => Activity?.Invoke(this, activity));
        _host.Start();
        Refresh();
    }

    public PhoneLinkHost Host => _host;

    public string ComputerName => _host.ComputerName;

    public ObservableCollection<PairedPhoneViewModel> Phones { get; } = [];

    public bool HasPhones => Phones.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPairButton), nameof(ShowWaiting))]
    public partial bool IsPairingOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowWaiting), nameof(HasRequest))]
    public partial PairingPromptViewModel? Request { get; set; }

    public bool HasRequest => Request is not null;

    public bool ShowPairButton => !IsPairingOpen;

    public bool ShowWaiting => IsPairingOpen && Request is null;

    public string WaitingText => $"On your phone, open Samaat, tap Pair with a computer, and choose {ComputerName}. They need the same Wi-Fi, or to be paired in Bluetooth settings.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorText { get; set; }

    public bool HasError => ErrorText is not null;

    /// <summary>Moves in progress anywhere, including ones started on the phone. UI thread.</summary>
    public event EventHandler<HandoffActivity>? Activity;

    /// <summary>The phones changed (paired, online, their earbuds). UI thread.</summary>
    public event EventHandler? PhonesChanged;

    [RelayCommand]
    private void Pair()
    {
        ErrorText = null;
        _host.OpenPairing();
        Refresh();
        if (_host.ListenError is { } error)
        {
            ErrorText = error;
        }
    }

    [RelayCommand]
    private async Task CancelPairingAsync()
    {
        if (Request is { } request)
        {
            await request.DeclineCommand.ExecuteAsync(null);
        }

        _host.ClosePairing();
        Refresh();
    }

    /// <summary>Tracks this computer's devices: phones are told when one connects, disconnects, appears or goes.</summary>
    public void SetDevices(IReadOnlyList<IEarbudDevice> devices)
    {
        foreach (var device in _tracked)
        {
            device.ConnectionChanged -= OnDeviceChanged;
        }

        _tracked.Clear();
        _tracked.AddRange(devices);
        foreach (var device in _tracked)
        {
            device.ConnectionChanged += OnDeviceChanged;
        }

        _devices = [.. devices];
        _ = _host.PublishDevicesAsync();
    }

    public PhoneMoveViewModel CreateMove(IEarbudDevice device, Action? openSettings = null) => new(device, this, _post, _onMessage, openSettings);

    private void OnDeviceChanged(object? sender, EventArgs e) => _ = _host.PublishDevicesAsync();

    private void ShowRequest(PairingRequest request)
    {
        ErrorText = null;
        var prompt = new PairingPromptViewModel(request, async (accepted, paired) =>
        {
            if (ReferenceEquals(Request?.Source, request))
            {
                Request = null;
            }

            if (paired)
            {
                _onMessage?.Invoke($"{request.PhoneName} is paired. You can now move earbuds between it and this computer.");
            }
            else if (accepted)
            {
                ErrorText = $"Pairing with {request.PhoneName} didn't finish. It was cancelled there, or the phone didn't answer.";
            }

            Refresh();
            await Task.CompletedTask;
        });
        Request = prompt;
        _ = request.PhoneDecision.ContinueWith(t =>
        {
            if (!t.Result)
            {
                _post(() =>
                {
                    if (ReferenceEquals(Request, prompt) && !prompt.IsAnswering)
                    {
                        Request = null;
                        ErrorText = request.HasExpired
                            ? $"Nobody answered {request.PhoneName} in time. Choose Pair a phone to try again."
                            : $"{request.PhoneName} cancelled pairing.";
                    }
                });
            }
        }, TaskScheduler.Default);
    }

    private void Refresh()
    {
        IsPairingOpen = _host.IsPairingOpen;
        var phones = _host.Phones;
        Phones.Clear();
        foreach (var phone in phones)
        {
            Phones.Add(new PairedPhoneViewModel(phone, phone.Id == _confirmingForget, ConfirmForget, id =>
            {
                _confirmingForget = null;
                _host.Forget(id);
                Refresh();
            }));
        }

        OnPropertyChanged(nameof(HasPhones));
        PhonesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>One question at a time: asking about another phone withdraws the first.</summary>
    private void ConfirmForget(string? id)
    {
        _confirmingForget = id;
        foreach (var phone in Phones)
        {
            phone.IsConfirming = phone.Id == id;
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var device in _tracked)
        {
            device.ConnectionChanged -= OnDeviceChanged;
        }

        await _host.DisposeAsync();
    }
}

/// <summary>A paired phone in Settings. Forgetting it means pairing again, so it asks first.</summary>
public sealed partial class PairedPhoneViewModel : ObservableObject
{
    /// <param name="confirm">Called with this phone's id to ask the question, and with null to withdraw it.</param>
    public PairedPhoneViewModel(PhoneStatus phone, bool confirming, Action<string?> confirm, Action<string> forget)
    {
        Id = phone.Id;
        Name = phone.Name;
        IsOnline = phone.Online;
        StatusText = phone switch
        {
            { Link: LinkKind.WiFi } => "Connected over Wi-Fi",
            { Link: LinkKind.Bluetooth } => "Connected over Bluetooth",
            { BluetoothReady: true } => "Ready over Bluetooth · connects when you move earbuds",
            _ => "Not connected · open Samaat on the phone",
        };
        IsConfirming = confirming;
        AskForgetCommand = new RelayCommand(() => confirm(Id));
        KeepCommand = new RelayCommand(() => confirm(null));
        ForgetCommand = new RelayCommand(() => forget(Id));
    }

    public string Id { get; }

    public string Name { get; }

    public bool IsOnline { get; }

    public string StatusText { get; }

    [ObservableProperty]
    public partial bool IsConfirming { get; set; }

    public string ForgetAccessibleName => $"Forget {Name}";

    public string ConfirmText => $"Forget {Name}? To move earbuds again, you'd pair the two from scratch.";

    public string KeepAccessibleName => $"Keep {Name}";

    public string ConfirmAccessibleName => $"Forget {Name} and end the pairing";

    public IRelayCommand AskForgetCommand { get; }

    public IRelayCommand KeepCommand { get; }

    public IRelayCommand ForgetCommand { get; }
}

/// <summary>A phone asking to pair: both screens show <see cref="Code"/>.</summary>
public sealed partial class PairingPromptViewModel : ObservableObject
{
    private readonly Func<bool, bool, Task> _done;

    /// <param name="done">Called with this side's answer and whether the two ended up paired.</param>
    public PairingPromptViewModel(PairingRequest request, Func<bool, bool, Task> done)
    {
        Source = request;
        _done = done;
    }

    public PairingRequest Source { get; }

    public string Title => $"{Source.PhoneName} wants to pair";

    public string Code => Source.Code;

    public string Hint => "Pair only if your phone shows the same code.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial bool IsAnswering { get; set; }

    public string StatusText => IsAnswering ? "Waiting for the phone…" : "";

    [RelayCommand]
    private async Task AcceptAsync()
    {
        IsAnswering = true;
        var paired = await Source.AcceptAsync();
        await _done(true, paired);
    }

    [RelayCommand]
    private async Task DeclineAsync()
    {
        IsAnswering = true;
        await Source.DeclineAsync();
        await _done(false, false);
    }
}
