using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Samaat.App.Features.Settings;
using Samaat.Core.Audio;
using Samaat.Core.Platform;
using Samaat.Core.Diagnostics;

namespace Samaat.App.Features.Sound;

/// <summary>The Share audio card: one row per other output, up to three shared to at once, and a way to make one the default.</summary>
public sealed partial class AudioShareViewModel : ObservableObject, IAsyncDisposable
{
    public const int MaxShareTargets = 3;

    private readonly IAudioShare _lister;
    private readonly Func<IAudioShare> _createShare;
    private readonly IDefaultOutputSwitcher _switcher;
    private readonly SettingsViewModel _settings;
    private readonly HashSet<ShareTargetViewModel> _reserved = [];
    private readonly List<Task> _removals = [];
    private bool _disposed;

    public AudioShareViewModel(Func<IAudioShare> createShare, IDefaultOutputSwitcher switcher, SettingsViewModel settings)
    {
        _createShare = createShare;
        _switcher = switcher;
        _settings = settings;
        _lister = createShare();
        Rows.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasRows));
            OnPropertyChanged(nameof(ShowNoRows));
        };
        Reconcile();
        _lister.Changed += OnChanged;
    }

    public string UnavailableText => "Sharing audio needs Windows.";

    public bool IsSupported => _lister.IsSupported;

    public bool CanSwitch => _switcher.IsSupported;

    public ObservableCollection<ShareTargetViewModel> Rows { get; } = [];

    public bool HasRows => Rows.Count > 0;

    public bool ShowNoRows => IsSupported && !HasRows;

    public int SharingCount => _reserved.Count;

    public string DefaultIconKey => IconKeyFor(DefaultName);

    public string? SharingSummary => SharingCount > 0 ? $"{SharingCount} of {MaxShareTargets}" : null;

    public bool IsAtLimit => SharingCount == MaxShareTargets;

    public bool IsLive => SharingCount > 0;

    internal static string IconKeyFor(string name)
    {
        static bool Has(string n, params string[] words) => words.Any(w => n.Contains(w, StringComparison.OrdinalIgnoreCase));
        return Has(name, "speaker") ? "Icon.Sound"
            : Has(name, "headphone", "headset", "buds", "earbuds") ? "Icon.Headphones"
            : Has(name, "tv", "display", "monitor", "hdmi") ? "Icon.Desktop"
            : "Icon.Sound";
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DefaultIconKey))]
    public partial string DefaultName { get; set; } = "the default output";

    [ObservableProperty]
    public partial string? Status { get; set; }

    public string HelpText =>
        $"Plays everything from {DefaultName} on other outputs too. " +
        "If a copy is ahead, add delay. If it's behind, use Switch here to make that device the default and share from it. " +
        "Most Bluetooth adapters can't play to more than two headsets at once.";

    // Slots are reserved on the UI thread before a start is queued, so a 4th toggle can never slip in.
    internal bool TryReserveSlot(ShareTargetViewModel row)
    {
        if (!_reserved.Contains(row) && _reserved.Count >= MaxShareTargets)
        {
            return false;
        }

        if (_reserved.Add(row))
        {
            SlotsChanged();
        }

        return true;
    }

    internal void ReleaseSlot(ShareTargetViewModel row)
    {
        if (_reserved.Remove(row))
        {
            SlotsChanged();
        }
    }

    internal bool IsReserved(ShareTargetViewModel row) => _reserved.Contains(row);

    private void SlotsChanged()
    {
        OnPropertyChanged(nameof(SharingCount));
        OnPropertyChanged(nameof(SharingSummary));
        OnPropertyChanged(nameof(IsAtLimit));
        OnPropertyChanged(nameof(IsLive));
        foreach (var row in Rows)
        {
            row.RefreshCanToggle();
        }
    }

    internal void SaveDelay(string id, int ms) => _settings.SetShareDelay(id, ms);

    internal void SwitchTo(string id)
    {
        try
        {
            _switcher.SetDefault(id);
            Status = null;
        }
        catch (Exception e)
        {
            Status = PlainReason.Say("Couldn't switch", e);
            SamaatLog.Warn("Audio share", "Switching the default output failed", e);
        }
    }

    private void OnChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (!_disposed)
        {
            Reconcile();
        }
    });

    // Keeps row instances by id so toggles and delays survive refreshes.
    private void Reconcile()
    {
        var outputs = _lister.Outputs;
        var targets = outputs.Where(o => !o.IsDefault).ToList();
        DefaultName = outputs.FirstOrDefault(o => o.IsDefault)?.Name ?? "the default output";
        OnPropertyChanged(nameof(HelpText));

        foreach (var row in Rows.Where(r => targets.All(t => t.Id != r.Id)).ToList())
        {
            Rows.Remove(row);
            var becameDefault = outputs.Any(o => o.IsDefault && o.Id == row.Id);
            if ((row.IsSharing || row.StoppedByDevice) && !becameDefault)
            {
                Status = $"Stopped sharing to {row.Name}: disconnected";
            }

            _removals.RemoveAll(t => t.IsCompleted);
            _removals.Add(DisposeQuietlyAsync(row));
        }

        for (var i = 0; i < targets.Count; i++)
        {
            if (Rows.All(r => r.Id != targets[i].Id))
            {
                Rows.Insert(
                    Math.Min(i, Rows.Count),
                    new ShareTargetViewModel(this, targets[i].Id, targets[i].Name, _createShare, _settings.GetShareDelay(targets[i].Id)));
            }
        }

        foreach (var row in Rows)
        {
            row.RefreshCanToggle();
        }
    }

    private static async Task DisposeQuietlyAsync(ShareTargetViewModel row)
    {
        try
        {
            await row.DisposeAsync();
        }
        catch
        {
            // Nothing useful to show for a row that is already gone.
        }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _lister.Changed -= OnChanged;
        foreach (var row in Rows.ToList())
        {
            await row.DisposeAsync();
        }

        await Task.WhenAll(_removals);
        await _lister.DisposeAsync();
    }
}
