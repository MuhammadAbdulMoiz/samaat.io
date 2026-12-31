using System.ComponentModel;

namespace Samaat.UI.Help;

/// <summary>The help page: a search box over a list of short answers.</summary>
public sealed class HelpViewModel(HelpFor app, bool phoneLink = true) : INotifyPropertyChanged
{
    private readonly IReadOnlyList<HelpTopic> _all = HelpTopics.For(app, phoneLink);
    private string? _search;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>What was typed. Any case, any order, extra spaces: all the same.</summary>
    public string? Search
    {
        get => _search;
        set
        {
            if (_search != value)
            {
                _search = value;
                Topics = HelpTopics.Search(_all, value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
            }
        }
    }

    public IReadOnlyList<HelpTopic> Topics { get; private set; } = HelpTopics.For(app, phoneLink);

    public bool HasNone => Topics.Count == 0;

    public bool IsSearching => !string.IsNullOrWhiteSpace(_search);

    public string NoneText => $"Nothing about \"{_search?.Trim()}\"";
}
