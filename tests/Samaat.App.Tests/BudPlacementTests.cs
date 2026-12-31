using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Time.Testing;
using Samaat.App.Features.Overview;
using Samaat.App.Shell;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Devices;
using Samaat.Core.Settings;
using Samaat.UI.Controls;
using Samaat.UI.Solids;

namespace Samaat.App.Tests;

/// <summary>A bud that isn't in use stands in the case, and comes out when it connects, by what the earbuds say.</summary>
public sealed class BudPlacementTests : IAsyncLifetime
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _time = new();
    private readonly Buds _buds = new();
    private MainWindow? _window;
    private MainWindowViewModel? _vm;

    /// <summary>Earbuds that say what the test wants them to.</summary>
    internal sealed class Buds : IEarbudDevice, IBatteryFeature, IDeviceSource
    {
        public DeviceIdentity Identity { get; } = new("id", "ParadoX-E", "Audionic");
        public ConnectionState Connection { get; private set; } = ConnectionState.Connected;
        public IReadOnlyCollection<IFeature> Features => [this];
        public event EventHandler? ConnectionChanged;
        public IReadOnlySet<BatteryComponent> Components { get; } = new HashSet<BatteryComponent> { BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case };
        public bool ComponentsAreExhaustive => true;
        public CapabilitySource Source => CapabilitySource.RuntimeQuery;
        public Verification Verification => Verification.Unverified;
        public BatteryState Current { get; private set; } = BatteryState.Empty;
        public event EventHandler<BatteryState>? Changed;
        public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public DateTimeOffset Now { get; init; } = DateTimeOffset.UnixEpoch;
        public string Name => "Test";
        public Task<IReadOnlyList<IEarbudDevice>> DiscoverAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<IEarbudDevice>>([this]);
        public event EventHandler? DevicesChanged { add { } remove { } }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void Say(BudStatus left, BudStatus right, ChargingState charging = ChargingState.Unknown)
        {
            var now = Now;
            Current = BatteryState.Empty.With([
                new(BatteryComponent.Left, 90, now, charging, left), new(BatteryComponent.Right, 80, now, charging, right), new(BatteryComponent.Case, 60, now)]);
            Changed?.Invoke(this, Current);
        }

        public void Connect(bool connected)
        {
            Connection = connected ? ConnectionState.Connected : ConnectionState.Disconnected;
            ConnectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        _window?.Close();
        if (_vm is not null)
        {
            await _vm.DisposeAsync();
        }

        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private async Task<DeviceViewModel> ShowAsync(string look = "audionic.paradox-e", TimeProvider? time = null, bool reduceMotion = false)
    {
        _vm = new MainWindowViewModel(new AppOptions(Simulate: false, IncludeNonAudio: false), time: time ?? _time,
            settings: new SettingsStore(Path.Combine(_dir, "settings.json")), motion: new FakeMotion(reduceMotion), sources: [_buds]);
        _window = new MainWindow { DataContext = _vm, Width = 1180, Height = 780 };
        _window.Show();
        await _vm.RefreshDevicesAsync();
        for (var i = 0; i < 200 && _vm.Devices.Count == 0; i++) // the window's own first look may have come before it
        {
            await Task.Delay(10);
            Pump();
        }

        var device = _vm.Devices.Single();
        _vm.SelectDeviceCommand.Execute(device);
        device.ChangeLookCommand.Execute(look);
        Pump();
        return device;
    }

    private static void Pump()
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private void Pass(double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.1)
        {
            _time.Advance(TimeSpan.FromSeconds(0.1));
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static HeldBuds Held(DeviceViewModel device) => device.Figures[3].Solid!.Holds;

    [AvaloniaFact]
    public async Task OneBudConnected_StandsOutside_AndTheOtherInTheCase()
    {
        _buds.Say(BudStatus.Connected, BudStatus.InCase);
        var device = await ShowAsync();

        Assert.Equal((false, true, HeldBuds.Right), (device.Figures[1].IsAway, device.Figures[2].IsAway, Held(device)));
        Assert.False(device.Figures[2].IsEntering); // how it is at first isn't a movement
        Assert.Equal(("Left bud", "Right bud · in the case"), (device.Figures[1].Caption, device.Figures[2].Caption));
        Assert.Equal(("80", "Right bud, 80 percent, in the case"), (device.Figures[2].Value, device.Figures[2].AccessibleText)); // its level can still be read
    }

    [AvaloniaFact]
    public async Task ItComesOutAtOnce_AndGoesBackOnlyWhenTheEarbudsStillSaySo()
    {
        _buds.Say(BudStatus.Connected, BudStatus.InCase);
        var device = await ShowAsync();
        var right = device.Figures[2];

        _buds.Say(BudStatus.Connected, BudStatus.Connected);
        Pump();
        Assert.Equal((false, true, HeldBuds.None), (right.IsAway, right.IsLeaving, Held(device)));
        Pass(1.5);
        Assert.False(right.IsLeaving);

        // A reading that drops out for a moment moves nothing
        _buds.Say(BudStatus.Connected, BudStatus.Disconnected);
        Pass(2);
        _buds.Say(BudStatus.Connected, BudStatus.Connected);
        Pass(5);
        Assert.Equal((false, false, HeldBuds.None), (right.IsAway, right.IsEntering, Held(device)));

        _buds.Say(BudStatus.Connected, BudStatus.Disconnected);
        Pass(2.5);
        Assert.Equal("Right bud", right.Caption); // the words change with the picture
        Pass(0.9);
        Assert.Equal((false, true), (right.IsAway, right.IsEntering));
        Assert.Equal(HeldBuds.None, Held(device));
        Assert.Equal("Right bud · not connected", right.Caption);
        Pass(1);
        Assert.Equal((true, false, HeldBuds.Right), (right.IsAway, right.IsEntering, Held(device)));
    }

    [AvaloniaFact]
    public async Task ChargingBuds_AreInTheCase_AndNeitherBudConnected_MakesNoSense()
    {
        _buds.Say(BudStatus.Unknown, BudStatus.Unknown);
        var device = await ShowAsync();
        Assert.Equal(HeldBuds.None, Held(device)); // they don't say: as it always was

        _buds.Say(BudStatus.Disconnected, BudStatus.Disconnected);
        Pass(6);
        Assert.Equal(HeldBuds.None, Held(device));
        Assert.Equal("Left bud", device.Figures[1].Caption);

        _buds.Say(BudStatus.Unknown, BudStatus.Unknown, ChargingState.Charging);
        Pass(6);
        Assert.Equal(HeldBuds.Both, Held(device));
    }

    [AvaloniaFact]
    public async Task EarbudsThatArentConnected_AreBothInTheCase_AndComeOutWhenTheyConnect()
    {
        _buds.Say(BudStatus.Unknown, BudStatus.Unknown);
        var device = await ShowAsync();

        _buds.Connect(false);
        Pass(6);
        Assert.Equal(HeldBuds.Both, Held(device));
        Assert.Equal("Left bud", device.Figures[1].Caption);

        _buds.Connect(true);
        Pump();
        Assert.Equal((HeldBuds.None, true, true), (Held(device), device.Figures[1].IsLeaving, device.Figures[2].IsLeaving));
    }

    /// <summary>A pair Samaat has no model of keeps its drawing on the ring; the words still say where a bud is.</summary>
    [AvaloniaFact]
    public async Task WithoutAModel_TheBudStaysOnItsRing()
    {
        _buds.Say(BudStatus.Connected, BudStatus.InCase);
        var device = await ShowAsync("unknown.pieces");

        Assert.Equal((false, true, "Right bud · in the case"), (device.Figures[2].IsAway, device.Figures[2].IsPutAway, device.Figures[2].Caption));
    }

    /// <summary>The case is drawn with the bud in it, in the same place and just as large, and the bud's own place is empty.</summary>
    [AvaloniaFact]
    public async Task TheCase_IsDrawnWithTheBudInIt()
    {
        _buds.Say(BudStatus.Connected, BudStatus.InCase);
        await ShowAsync();
        var right = _window!.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Classes.Contains("away") && p.IsEffectivelyVisible);
        Assert.Equal(0, right.GetVisualDescendants().OfType<StandingImage>().Single().Opacity);

        var empty = new SolidPiece(_vm!.SelectedDevice!.Figures[3].Solid!.File, "", ShapeRecipe.Case);
        static uint[] Draw(ModelPainter painter, out (int Width, int Height, int Left, int Top) canvas)
        {
            canvas = painter.Canvas(96);
            var pixels = new uint[canvas.Width * canvas.Height];
            painter.Paint(pixels, 96, 0, 2);
            return pixels;
        }

        var (alone, full) = (Draw(empty.Build()!, out var a), Draw((empty with { Holds = HeldBuds.Right }).Build()!, out var f));
        uint At(uint[] pixels, (int Width, int Height, int Left, int Top) c, int x, int y) => pixels[((y + c.Top) * c.Width) + x + c.Left];
        var differs = Enumerable.Range(0, 96 * 96).Where(i => At(alone, a, i % 96, i / 96) != At(full, f, i % 96, i / 96)).ToList();
        Assert.True(differs.Count > 300);
        Assert.All(differs, i => Assert.True(i / 96 < 74, "The front of the case doesn't change")); // the buds are at the top of it
    }
}
