using System.Windows.Input;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Samaat.Core.Profiles;

namespace Samaat.App.Features.Overview;

/// <summary>One entry of the "Change look" menu (<see cref="ArtworkLook.Menu"/>), with what a click does and the entries it opens.</summary>
public sealed class LookOptionViewModel(LookEntry entry, Action<string> pick)
{
    public string? Key => entry.Key;

    public string Label => entry.Label;

    public bool IsSelected => entry.IsSelected;

    public ICommand? Select { get; } = entry.Key is { } key ? new RelayCommand(() => pick(key)) : null;

    public IReadOnlyList<LookOptionViewModel>? Entries { get; } = entry.Entries?.Select(e => new LookOptionViewModel(e, pick)).ToList();

    /// <summary>The dot before a colour's name; null for everything else.</summary>
    public IBrush? Swatch { get; } = Color.TryParse(entry.Swatch, out var colour) ? new Avalonia.Media.Immutable.ImmutableSolidColorBrush(colour) : null;

    public bool HasSwatch => Swatch is not null;

    /// <summary>The tick of an entry without a dot; a colour's dot gets a ring instead.</summary>
    public bool ShowsTick => IsSelected && !HasSwatch;

    public bool ShowsRing => IsSelected && HasSwatch;

    public string AccessibleName => !IsSelected ? Label : Entries is null ? $"{Label}, current look" : $"{Label}, holds the current look";
}
