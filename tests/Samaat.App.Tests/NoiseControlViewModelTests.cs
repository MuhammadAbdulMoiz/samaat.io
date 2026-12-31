using Samaat.App.Features.Connections;
using Samaat.App.Features.Overview;
using Samaat.App.Features.Sound;
using Samaat.App.Shell;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.NoiseControl;
using Samaat.Simulator;

namespace Samaat.App.Tests;

public class NoiseControlViewModelTests
{
    private static readonly NoiseControlOptions Full = new(
        [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency, NoiseMode.Adaptive],
        AncLevel: new LevelRange(0, 10),
        AmbientLevel: new LevelRange(0, 10),
        WindReduction: true,
        ConversationAwareness: true);

    private static (NoiseControlViewModel Vm, SimulatedNoiseControl Feature, SimulatedEarbudDevice Device) Create(NoiseControlOptions? options = null)
    {
        var feature = new SimulatedNoiseControl(options ?? Full, TimeSpan.Zero);
        var device = new SimulatedEarbudDevice(new DeviceIdentity("d", "Buds"), SimulatedBatteryLayout.BudsAndCase, extraFeatures: [feature]);
        return (new NoiseControlViewModel(device, post: a => a()), feature, device);
    }

    [Fact]
    public void Selector_ListsModesInCanonicalOrder()
    {
        var (vm, _, _) = Create();

        Assert.True(vm.IsSelector);
        Assert.Equal([NoiseMode.NoiseCancelling, NoiseMode.Adaptive, NoiseMode.Transparency, NoiseMode.Off], vm.Modes.Select(m => m.Mode));
        Assert.True(vm.Modes.Single(m => m.Mode == NoiseMode.Off).IsSelected);
    }

    [Fact]
    public async Task SelectingAMode_SendsCommandAndUpdatesSelection()
    {
        var (vm, feature, _) = Create();

        await vm.Modes.Single(m => m.Mode == NoiseMode.Transparency).SelectCommand.ExecuteAsync(null);

        Assert.Equal(NoiseMode.Transparency, feature.Current.Mode);
        Assert.Equal(NoiseMode.Transparency, vm.SelectedMode);
        Assert.True(vm.ShowAmbientLevel);
        Assert.False(vm.ShowAncLevel);
        Assert.Null(vm.ErrorText);
    }

    [Fact]
    public async Task FailedCommand_RollsBackAndExplains()
    {
        var (vm, feature, _) = Create();
        feature.FailNextCommand = true;

        await vm.Modes.Single(m => m.Mode == NoiseMode.NoiseCancelling).SelectCommand.ExecuteAsync(null);

        Assert.Equal(NoiseMode.Off, vm.SelectedMode);
        Assert.True(vm.Modes.Single(m => m.Mode == NoiseMode.Off).IsSelected);
        Assert.NotNull(vm.ErrorText);
    }

    [Fact]
    public void ChangeMadeOnTheBuds_IsReflected()
    {
        var (vm, feature, _) = Create();

        feature.ApplyFromDevice(feature.Current with { Mode = NoiseMode.NoiseCancelling, AncLevel = 4 });

        Assert.Equal(NoiseMode.NoiseCancelling, vm.SelectedMode);
        Assert.True(vm.ShowAncLevel);
        Assert.Equal(4, vm.AncLevel);
    }

    [Fact]
    public async Task AncLevel_IsSentToTheDevice()
    {
        var (vm, feature, _) = Create();
        await vm.Modes.Single(m => m.Mode == NoiseMode.NoiseCancelling).SelectCommand.ExecuteAsync(null);

        vm.AncLevel = 6;
        await vm.PendingCommand;

        Assert.Equal(6, feature.Current.AncLevel);
    }

    [Fact]
    public async Task AncOnlyDevice_IsAToggle()
    {
        var (vm, feature, _) = Create(new NoiseControlOptions([NoiseMode.Off, NoiseMode.NoiseCancelling]));

        Assert.True(vm.IsToggle);
        Assert.False(vm.IsSelector);
        vm.IsAncOn = true;
        await vm.PendingCommand;

        Assert.Equal(NoiseMode.NoiseCancelling, feature.Current.Mode);
    }

    [Fact]
    public async Task Toggles_AreSentToTheDevice()
    {
        var (vm, feature, _) = Create();

        vm.WindReduction = true;
        await vm.PendingCommand;
        vm.ConversationAwareness = true;
        await vm.PendingCommand;

        Assert.True(feature.Current.WindReduction);
        Assert.True(feature.Current.ConversationAwareness);
    }

    [Fact]
    public void NoFeature_ExplainsWhy()
    {
        var device = new SimulatedEarbudDevice(new DeviceIdentity("h", "Headset"), SimulatedBatteryLayout.CombinedOnly);

        var vm = new NoiseControlViewModel(device, post: a => a());

        Assert.True(vm.IsUnavailable);
        Assert.Contains("Samaat", vm.UnavailableText);
    }

    [Fact]
    public void Disconnected_DisablesControls()
    {
        var (vm, _, device) = Create();

        device.SetConnected(false);

        Assert.False(vm.CanControl);
        Assert.Equal("Connect your earbuds to change noise control.", vm.StatusText);
    }

    [Fact]
    public void ReadOnlyFeature_CannotBeControlled_AndSaysWhere()
    {
        var feature = new ReadOnlyNoiseControl();
        var device = new SimulatedEarbudDevice(new DeviceIdentity("d", "Headphones"), SimulatedBatteryLayout.CombinedOnly, extraFeatures: [feature]);

        var vm = new NoiseControlViewModel(device, post: a => a());

        Assert.False(vm.CanControl);
        Assert.Equal("Noise cancelling is on. Change it on your headphones.", vm.StatusText);
    }

    [Fact]
    public void AModelNobodyTried_SaysSo_WhereTheModeIsChanged()
    {
        var feature = new ReadOnlyNoiseControl { Access = CapabilityAccess.ReadWrite };
        var device = new SimulatedEarbudDevice(new DeviceIdentity("d", "Headphones"), SimulatedBatteryLayout.CombinedOnly, extraFeatures: [feature]);

        var vm = new NoiseControlViewModel(device, post: a => a());

        Assert.True(vm.CanControl);
        Assert.Equal("Noise cancelling is on. Not tried on a real pair yet.", vm.StatusText);
        Assert.Equal("Noise control is off", Create().Vm.StatusText);
    }

    // A change under way, and one that failed

    private static NoiseModeOptionViewModel Option(NoiseControlViewModel vm, NoiseMode mode) => vm.Modes.Single(m => m.Mode == mode);

    private static (NoiseControlViewModel Vm, SlowNoiseControl Feature, SimulatedEarbudDevice Device) CreateSlow()
    {
        var feature = new SlowNoiseControl();
        var device = new SimulatedEarbudDevice(new DeviceIdentity("d", "Buds"), SimulatedBatteryLayout.BudsAndCase, extraFeatures: [feature]);
        return (new NoiseControlViewModel(device, post: a => a()), feature, device);
    }

    [Fact]
    public async Task AModeOnItsWay_IsChosenButNotOnYet()
    {
        var (vm, feature, _) = CreateSlow();

        var run = Option(vm, NoiseMode.Transparency).SelectCommand.ExecuteAsync(null);

        Assert.True(Option(vm, NoiseMode.Transparency).IsSelected);
        Assert.True(vm.IsSwitching);
        Assert.Equal("Switching to transparency…", vm.StatusText);

        feature.Answer(CommandResult.Confirmed);
        await run;

        Assert.False(vm.IsSwitching);
        Assert.Equal("Transparency is on", vm.StatusText);
    }

    [Fact]
    public async Task ALevelOnItsWay_DoesNotPutTheModeInDoubt()
    {
        var (vm, feature, _) = CreateSlow();

        vm.AncLevel = 3;

        Assert.True(vm.IsBusy);
        Assert.False(vm.IsSwitching);
        feature.Answer(CommandResult.Confirmed);
        await vm.PendingCommand;
    }

    [Fact]
    public async Task TwoQuickChoices_KeepTheLastOne_WhileTheFirstIsAnswered()
    {
        var (vm, feature, _) = CreateSlow();
        var first = Option(vm, NoiseMode.NoiseCancelling).SelectCommand.ExecuteAsync(null);
        var second = Option(vm, NoiseMode.Transparency).SelectCommand.ExecuteAsync(null);

        feature.Answer(CommandResult.Confirmed); // the earbuds report the first mode
        await first;

        Assert.Equal(NoiseMode.Transparency, vm.SelectedMode);
        Assert.True(vm.IsSwitching);

        feature.Answer(CommandResult.Confirmed);
        await second;

        Assert.Equal(NoiseMode.Transparency, vm.SelectedMode);
        Assert.False(vm.IsSwitching);
    }

    [Fact]
    public async Task AFirstChoiceThatFails_SaysNothing_WhenANewerOneIsOnItsWay()
    {
        var (vm, feature, _) = CreateSlow();
        var first = Option(vm, NoiseMode.NoiseCancelling).SelectCommand.ExecuteAsync(null);
        var second = Option(vm, NoiseMode.Transparency).SelectCommand.ExecuteAsync(null);

        feature.Answer(CommandResult.Rejected("Busy."));
        await first;

        Assert.Null(vm.ErrorText);
        Assert.Equal(NoiseMode.Transparency, vm.SelectedMode);

        feature.Answer(CommandResult.Confirmed);
        await second;
        Assert.Equal(NoiseMode.Transparency, vm.SelectedMode);
    }

    [Fact]
    public async Task AFailedMode_SaysWhichOne_AndCanBeTriedAgain()
    {
        var (vm, feature, _) = Create();
        feature.FailNextCommand = true;

        await Option(vm, NoiseMode.NoiseCancelling).SelectCommand.ExecuteAsync(null);

        Assert.Equal("Couldn't switch to noise cancelling. The earbuds refused the change (simulated failure).", vm.ErrorText);
        Assert.True(vm.CanTryAgain);

        await vm.TryAgainCommand.ExecuteAsync(null);

        Assert.Equal(NoiseMode.NoiseCancelling, feature.Current.Mode);
        Assert.Null(vm.ErrorText);
        Assert.False(vm.CanTryAgain);
    }

    [Fact]
    public async Task AModeTheModelDoesNotHave_IsNotOfferedAgain()
    {
        var feature = new ReadOnlyNoiseControl { Access = CapabilityAccess.ReadWrite };
        var device = new SimulatedEarbudDevice(new DeviceIdentity("d", "Headphones"), SimulatedBatteryLayout.CombinedOnly, extraFeatures: [feature]);
        var vm = new NoiseControlViewModel(device, post: a => a());

        await Option(vm, NoiseMode.Transparency).SelectCommand.ExecuteAsync(null);

        Assert.Equal("Couldn't switch to transparency. This device doesn't support that.", vm.ErrorText);
        Assert.False(vm.CanTryAgain);
    }

    [Fact]
    public async Task AFailure_IsForgotten_WhenTheEarbudsDisconnect()
    {
        var (vm, feature, device) = Create();
        feature.FailNextCommand = true;
        await Option(vm, NoiseMode.NoiseCancelling).SelectCommand.ExecuteAsync(null);

        device.SetConnected(false);

        Assert.Null(vm.ErrorText);
        Assert.False(vm.CanTryAgain);
    }

    [Fact]
    public async Task AModeThatComesOnLate_TakesItsErrorAway()
    {
        var (vm, feature, _) = CreateSlow();
        var run = Option(vm, NoiseMode.Transparency).SelectCommand.ExecuteAsync(null);
        feature.Answer(new CommandResult(CommandStatus.TimedOut));
        await run;
        Assert.True(vm.HasError);

        feature.Report(NoiseMode.Transparency);

        Assert.False(vm.HasError);
        Assert.False(vm.CanTryAgain);
        Assert.Equal("Transparency is on", vm.StatusText);
    }

    [Fact]
    public async Task TheLinkLostDuringASwitch_LeavesNoErrorBehind()
    {
        var (vm, feature, device) = CreateSlow();
        var run = Option(vm, NoiseMode.Transparency).SelectCommand.ExecuteAsync(null);

        device.SetConnected(false);
        Assert.False(vm.IsSwitching);
        Assert.Equal(NoiseMode.Off, vm.SelectedMode); // the last one they were on
        feature.Answer(new CommandResult(CommandStatus.Failed));
        await run;
        device.SetConnected(true);

        Assert.False(vm.HasError);
        Assert.True(vm.IsSure);
    }

    [Fact]
    public async Task TheModeThatIsOn_IsNotSentAgain()
    {
        var (vm, feature, _) = CreateSlow();

        await Option(vm, NoiseMode.Off).SelectCommand.ExecuteAsync(null);

        Assert.Equal(0, feature.Waiting);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Off_IsWordedAsTurningOff()
    {
        var (vm, feature, _) = CreateSlow();
        feature.Report(NoiseMode.Transparency);

        var run = Option(vm, NoiseMode.Off).SelectCommand.ExecuteAsync(null);
        Assert.Equal("Turning noise control off…", vm.StatusText);
        feature.Answer(CommandResult.Rejected("Busy."));
        await run;

        Assert.Equal("Couldn't turn noise control off. Busy.", vm.ErrorText);
    }

    /// <summary>Answers one command at a time, when the test says so, and reports each mode it switched to.</summary>
    private sealed class SlowNoiseControl : INoiseControlFeature
    {
        private readonly Queue<(NoiseMode? Mode, TaskCompletionSource<CommandResult> Reply)> _waiting = [];

        public NoiseControlOptions Options => Full;

        public bool OptionsAreExhaustive => true;

        public CapabilitySource Source => CapabilitySource.Simulator;

        public Verification Verification => Verification.Verified;

        public NoiseControlState Current { get; private set; } = new(NoiseMode.Off, 5, 5, false, false);

        public event EventHandler<NoiseControlState>? Changed;

        public int Waiting => _waiting.Count;

        /// <summary>A change nobody is waiting for, such as a press on the earbuds.</summary>
        public void Report(NoiseMode mode)
        {
            Current = Current with { Mode = mode };
            Changed?.Invoke(this, Current);
        }

        public void Answer(CommandResult result)
        {
            var (mode, reply) = _waiting.Dequeue();
            if (result.Succeeded && mode is { } m)
            {
                Current = Current with { Mode = m };
                Changed?.Invoke(this, Current);
            }

            reply.SetResult(result);
        }

        private Task<CommandResult> Wait(NoiseMode? mode = null)
        {
            var reply = new TaskCompletionSource<CommandResult>();
            _waiting.Enqueue((mode, reply));
            return reply.Task;
        }

        public Task<CommandResult> SetModeAsync(NoiseMode mode, CancellationToken cancellationToken = default) => Wait(mode);

        public Task<CommandResult> SetAncLevelAsync(int level, CancellationToken cancellationToken = default) => Wait();

        public Task<CommandResult> SetAmbientLevelAsync(int level, CancellationToken cancellationToken = default) => Wait();

        public Task<CommandResult> SetWindReductionAsync(bool enabled, CancellationToken cancellationToken = default) => Wait();

        public Task<CommandResult> SetConversationAwarenessAsync(bool enabled, CancellationToken cancellationToken = default) => Wait();
    }

    private sealed class ReadOnlyNoiseControl : INoiseControlFeature
    {
        public NoiseControlOptions Options { get; } = new([NoiseMode.NoiseCancelling, NoiseMode.Transparency]);

        public bool OptionsAreExhaustive => false;

        public CapabilitySource Source => CapabilitySource.RuntimeQuery;

        public Verification Verification => Verification.Unverified;

        public CapabilityAccess Access { get; init; } = CapabilityAccess.ReadOnly;

        public NoiseControlState Current { get; } = new(NoiseMode.NoiseCancelling);

        public event EventHandler<NoiseControlState>? Changed { add { } remove { } }

        public Task<CommandResult> SetModeAsync(NoiseMode mode, CancellationToken cancellationToken = default) => Task.FromResult(CommandResult.Unsupported());

        public Task<CommandResult> SetAncLevelAsync(int level, CancellationToken cancellationToken = default) => Task.FromResult(CommandResult.Unsupported());

        public Task<CommandResult> SetAmbientLevelAsync(int level, CancellationToken cancellationToken = default) => Task.FromResult(CommandResult.Unsupported());

        public Task<CommandResult> SetWindReductionAsync(bool enabled, CancellationToken cancellationToken = default) => Task.FromResult(CommandResult.Unsupported());

        public Task<CommandResult> SetConversationAwarenessAsync(bool enabled, CancellationToken cancellationToken = default) => Task.FromResult(CommandResult.Unsupported());
    }
}
