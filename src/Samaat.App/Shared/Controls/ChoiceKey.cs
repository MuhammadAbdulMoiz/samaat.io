using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace Samaat.App.Shared.Controls;

/// <summary>
/// A key in a row where one is chosen. It looks like any other button; a screen reader hears one of several choices and
/// which of them is on, which a plain button can't say.
/// </summary>
public sealed class ChoiceKey : Button
{
    public static readonly StyledProperty<bool> IsChosenProperty = AvaloniaProperty.Register<ChoiceKey, bool>(nameof(IsChosen));

    public bool IsChosen
    {
        get => GetValue(IsChosenProperty);
        set => SetValue(IsChosenProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsChosenProperty)
        {
            Classes.Set("selected", IsChosen);
            if (ControlAutomationPeer.FromElement(this) is Peer peer)
            {
                peer.SayChosen(IsChosen);
            }
        }
    }

    private sealed class Peer(ChoiceKey owner) : ButtonAutomationPeer(owner), ISelectionItemProvider
    {
        public bool IsSelected => owner.IsChosen;

        public ISelectionProvider? SelectionContainer => null;

        public void Select() => Invoke();

        public void AddToSelection() => Invoke();

        public void RemoveFromSelection()
        {
            // One of them is always on: the way out of a mode is another mode.
        }

        public void SayChosen(bool now) => RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !now, now);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.RadioButton;
    }
}
