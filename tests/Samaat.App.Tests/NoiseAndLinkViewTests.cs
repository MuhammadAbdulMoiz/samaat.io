using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Features.Overview;
using Samaat.App.Features.Sound;
using Samaat.App.Shared.Controls;
using Samaat.App.Shared.Parts;
using Samaat.App.Shell;
using Samaat.Core.Connections;
using Samaat.Core.Devices;
using Samaat.Core.NoiseControl;
using Samaat.Core.Settings;
using Samaat.Simulator;
using Samaat.UI.Controls;

namespace Samaat.App.Tests;

/// <summary>Noise control as a picture over one row of keys, and Disconnect where the owner looked for it.</summary>
public class NoiseAndLinkViewTests
{
    private static async Task<(MainWindow Window, MainWindowViewModel Vm, DeviceViewModel Buds)> ShowAsync(double width = 1180)
    {
        var store = new SettingsStore(Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"), "settings.json"));
        var vm = new MainWindowViewModel(new AppOptions(Simulate: true, IncludeNonAudio: false), settings: store, motion: new FakeMotion(true));
        var window = new MainWindow { DataContext = vm, Width = width, Height = 780 };
        window.Show();
        await vm.RefreshDevicesAsync();
        Pump();
        var buds = vm.Devices.Single(d => d.Name == "Simulated Buds Pro");
        vm.SelectDeviceCommand.Execute(buds);
        Pump();
        return (window, vm, buds);
    }

    private static void Pump()
    {
        for (var i = 0; i < 5; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static async Task CloseAsync(Window window, MainWindowViewModel vm)
    {
        window.Close();
        await vm.DisposeAsync();
    }

    private static IEnumerable<T> Shown<T>(Visual root) where T : Visual => root.GetVisualDescendants().OfType<T>().Where(v => v.IsEffectivelyVisible);

    private static List<Button> LinkButtons(Visual root, string starts) =>
        Shown<Button>(root).Where(b => b.Classes.Contains("linkAction") && !b.Classes.Contains("linkChip") && AutomationProperties.GetName(b)!.StartsWith(starts, StringComparison.Ordinal)).ToList();

    // Disconnect

    private static Button Chip(Visual root) => Shown<Button>(root).Single(b => b.Classes.Contains("linkChip"));

    private static void Click(Window window, Control target)
    {
        var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Pump();
    }

    private static async Task UntilAsync(Func<bool> done)
    {
        var wait = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && wait.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(20);
            Pump();
        }

        Assert.True(done());
    }

    [AvaloniaTheory]
    [InlineData(1180, DashboardView.Studio)]
    [InlineData(640, DashboardView.Studio)]
    [InlineData(1180, DashboardView.Focus)]
    public async Task FromConnected_ToDisconnected_AndBack(double width, DashboardView layout)
    {
        var (window, vm, buds) = await ShowAsync(width);
        vm.SetDashboardCommand.Execute(layout);
        Pump();
        Assert.Empty(LinkButtons(window, "Disconnect")); // the state is in view, the step that ends it is one look away
        var chip = Chip(window);
        Assert.Equal(["Connected"], Shown<TextBlock>(chip).Select(t => t.Text));
        Assert.True(chip.TranslatePoint(new Point(chip.Bounds.Width, chip.Bounds.Height), window)!.Value.Y < 200);

        Click(window, chip);
        var disconnect = Assert.Single(LinkButtons(window, "Disconnect"));
        Assert.Contains(buds.LinkMenuText, Shown<TextBlock>(window).Select(t => t.Text));

        Click(window, disconnect);
        Assert.Contains("Disconnecting…", Shown<TextBlock>(chip).Select(t => t.Text));
        await UntilAsync(() => !buds.IsLinkBusy && !buds.IsConnected);

        Assert.Empty(LinkButtons(window, "Disconnect")); // the panel has closed
        Assert.Equal("They stay paired. Connect brings them back.", buds.LinkNoteText);
        Assert.Contains(buds.LinkNoteText, Shown<TextBlock>(window).Select(t => t.Text));

        Click(window, Assert.Single(LinkButtons(window, "Connect")));
        await UntilAsync(() => buds.IsConnected && !buds.IsLinkBusy);
        Assert.Equal("Connected", Shown<TextBlock>(Chip(window)).Single().Text);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task EveryTab_OffersOneWayBack()
    {
        var (window, vm, buds) = await ShowAsync();
        await buds.DisconnectCommand.ExecuteAsync(null);
        foreach (var section in new[] { AppSection.Overview, AppSection.Sound, AppSection.Connections, AppSection.Details, AppSection.Info })
        {
            vm.NavigateCommand.Execute(section);
            Pump();
            Assert.True(LinkButtons(window, "Connect").Count == 1, $"on {section}");
        }

        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task ByKeyboard_TheFocusGoesFromStepToStep()
    {
        var (window, vm, buds) = await ShowAsync();
        Chip(window).Focus(NavigationMethod.Tab);
        Press(PhysicalKey.Enter);
        Assert.True(Assert.Single(LinkButtons(window, "Disconnect")).IsFocused);
        Press(PhysicalKey.Enter);
        await UntilAsync(() => LinkButtons(window, "Connect") is [{ IsFocused: true }]);

        Press(PhysicalKey.Enter);
        await UntilAsync(() => buds.IsConnected && Chip(window).IsFocused);
        await CloseAsync(window, vm);

        void Press(PhysicalKey key)
        {
            window.KeyPressQwerty(key, RawInputModifiers.None);
            window.KeyReleaseQwerty(key, RawInputModifiers.None);
            Pump();
        }
    }

    [AvaloniaFact]
    public async Task AfterTheMouse_NoFocusWaitsOnDisconnect()
    {
        var (window, vm, buds) = await ShowAsync();
        await buds.DisconnectCommand.ExecuteAsync(null);
        Pump();

        Click(window, Assert.Single(LinkButtons(window, "Connect")));
        await UntilAsync(() => buds.IsConnected && !buds.IsLinkBusy);

        Assert.DoesNotContain(Shown<Button>(window), b => b.IsFocused && b.Classes.Contains("linkAction"));
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task ThePanel_LeadsToTheOtherDevices()
    {
        var (window, vm, _) = await ShowAsync();
        Click(window, Chip(window));

        Click(window, Shown<Button>(window).Single(b => Shown<TextBlock>(b).Any(t => t.Text == "Phones and other devices")));

        Assert.True(vm.IsConnections);
        Assert.Single(LinkButtons(window, "Disconnect")); // the page's own row
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task AFailedDisconnect_IsOnThePage_WithWindowsOwnSettingsAsTheWayOut()
    {
        var (window, vm, buds) = await ShowAsync();
        ((SimulatedPcLinkFeature)buds.Device.GetFeature<IPcLinkFeature>()!).FailNextCommand = true;

        await buds.DisconnectCommand.ExecuteAsync(null);
        Pump();

        var note = Assert.Single(Shown<LinkNote>(window));
        Assert.Contains(buds.LinkError, Shown<TextBlock>(note).Select(t => t.Text));
        Assert.Contains(Shown<Button>(note), b => AutomationProperties.GetName(b) == "Open Bluetooth settings");
        Assert.DoesNotContain(buds.LinkError, vm.Alerts); // once is enough

        vm.NavigateCommand.Execute(AppSection.Connections);
        Pump();
        Assert.Single(Shown<TextBlock>(window), t => t.Text == buds.LinkError);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public void ADeviceWithoutASwitch_GetsTheWayToWindowsSettings()
    {
        var vm = new DeviceViewModel(new NoLinkDevice(), new(), TimeProvider.System, (_, _) => { });
        var window = new Window { Content = new LinkMenu { DataContext = vm }, Width = 600, Height = 500 };
        window.Show();
        Pump();

        Click(window, Chip(window));

        Assert.Contains(Shown<Button>(window), b => AutomationProperties.GetName(b) == "Open Bluetooth settings");
        Assert.Contains(Shown<TextBlock>(window), t => t.Text!.StartsWith("Windows doesn't let Samaat", StringComparison.Ordinal));
        Assert.Empty(LinkButtons(window, "Disconnect"));
        window.Close();
        vm.Dispose();
    }

    private sealed class NoLinkDevice : IEarbudDevice
    {
        public DeviceIdentity Identity { get; } = new("id", "Quantum");

        public ConnectionState Connection => ConnectionState.Connected;

        public IReadOnlyCollection<IFeature> Features => [];

        public event EventHandler? ConnectionChanged { add { } remove { } }
    }

    // Noise control

    public static TheoryData<int, double> RowsAndWidths()
    {
        var data = new TheoryData<int, double>();
        foreach (var modes in new[] { 2, 3, 4 })
        {
            foreach (var width in new double[] { 400, 440, 470, 500, 850 }) // 400 is what the narrowest split leaves
            {
                data.Add(modes, width);
            }
        }

        return data;
    }

    [AvaloniaTheory]
    [MemberData(nameof(RowsAndWidths))]
    public void ModeRow_StaysOneRow_WithEveryWordWhole(int modes, double width)
    {
        NoiseMode[] some = [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency, NoiseMode.Adaptive];
        var feature = new SimulatedNoiseControl(new NoiseControlOptions(some[..modes]), TimeSpan.Zero);
        var device = new SimulatedEarbudDevice(new DeviceIdentity("d", "Buds"), SimulatedBatteryLayout.BudsAndCase, extraFeatures: [feature]);
        var part = new NoiseModes { DataContext = new NoiseControlViewModel(device), Width = width };
        var window = new Window { Content = part, Width = 1000, Height = 400 };
        window.Show();
        Pump();

        var keys = Shown<ChoiceKey>(window).ToList();
        Assert.Equal(modes, keys.Count);
        Assert.Single(keys.Select(k => k.Bounds.Y).Distinct());
        foreach (var key in keys)
        {
            var word = Shown<TextBlock>(key).Single();
            var natural = new TextBlock { Text = word.Text, FontFamily = word.FontFamily, FontSize = word.FontSize, FontWeight = word.FontWeight, LetterSpacing = word.LetterSpacing };
            natural.Measure(Size.Infinity);
            Assert.True(word.Bounds.Width >= natural.DesiredSize.Width - 0.5, $"{word.Text} is cut");
            var left = word.TranslatePoint(default, key)!.Value.X;
            Assert.True(left >= 3 && left + word.Bounds.Width <= key.Bounds.Width - 3, $"{word.Text} touches the edge");
        }

        window.Close();
    }

    [AvaloniaFact]
    public async Task AModeOnItsWay_IsOutlined_UntilTheEarbudsConfirmIt()
    {
        var (window, vm, buds) = await ShowAsync();
        var light = Shown<SlidingKeys>(window).Single();
        Assert.Equal(1, light.Lit);

        buds.NoiseControl.Modes[0].SelectCommand.Execute(null); // the simulator answers after a moment
        Pump();
        Assert.Equal(0, light.Lit);

        await buds.NoiseControl.PendingCommand;
        Pump();
        Assert.Equal(1, light.Lit);

        await buds.DisconnectCommand.ExecuteAsync(null);
        Pump();
        Assert.Equal(0, light.Lit); // the last one they were on
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task PressedAgainBeforeTheAnswer_AKeyStillWorks_AndKeepsTheFocus()
    {
        var (window, vm, buds) = await ShowAsync();
        var keys = Shown<ChoiceKey>(window).ToList();
        keys[2].Focus(NavigationMethod.Tab);

        foreach (var key in new[] { keys[2], keys[3], keys[2] })
        {
            Assert.True(key.IsEffectivelyEnabled);
            key.Command!.Execute(null);
            Pump();
        }

        Assert.True(keys[2].IsFocused);
        await buds.NoiseControl.PendingCommand;
        await UntilAsync(() => !buds.NoiseControl.IsBusy);
        Assert.Equal(NoiseMode.Transparency, buds.Device.GetFeature<INoiseControlFeature>()!.Current.Mode);
        Assert.Equal(NoiseMode.Transparency, buds.NoiseControl.SelectedMode);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task AScreenReader_HearsWhichModeIsOn()
    {
        var (window, vm, buds) = await ShowAsync();
        buds.NoiseControl.Modes[0].SelectCommand.Execute(null);
        await buds.NoiseControl.PendingCommand;
        Pump();

        var peers = Shown<ChoiceKey>(window).Select(ControlAutomationPeer.CreatePeerForElement).ToList();

        Assert.All(peers, p => Assert.Equal(AutomationControlType.RadioButton, p.GetAutomationControlType()));
        Assert.Equal([true, false, false, false], peers.Select(p => p.GetProvider<ISelectionItemProvider>()!.IsSelected));
        await CloseAsync(window, vm);
    }

    [Fact]
    public void ThePicture_LetsLessThrough_TheMoreAModeHoldsBack()
    {
        double Loudness(NoiseMode mode) => Enumerable.Range(0, 101)
            .Average(i => SoundField.Heights(NoiseControlPresentation.OutsideSound(mode), mode == NoiseMode.Adaptive ? 1 : 0, i / 100.0));

        var (cancelling, adaptive, off, open) = (Loudness(NoiseMode.NoiseCancelling), Loudness(NoiseMode.Adaptive), Loudness(NoiseMode.Off), Loudness(NoiseMode.Transparency));

        Assert.True(cancelling < 0.12);
        Assert.InRange(adaptive, cancelling * 2, off);
        Assert.True(off < 0.6);
        Assert.Equal(1, open, 3);
    }
}
