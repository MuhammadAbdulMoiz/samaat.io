using System.Buffers.Binary;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Samaat.App.Shell;
using Samaat.App.Tray;
using Samaat.Core.Battery;
using Samaat.Core.Devices;
using Samaat.Core.Settings;
using Samaat.Simulator;

namespace Samaat.App.Tests;

/// <summary>The live tray icon: the picture itself, and when it changes. The real Windows taskbar is checked by hand.</summary>
public class TrayIconTests
{
    private static readonly TrayBadge Normal = new(64, false, false), Low = new(64, false, true), Charging = new(64, true, false);

    /// <summary>The icon's brightness, pixel by pixel, on a plain taskbar: colour plays no part.</summary>
    private static double[] Grey(TrayBadge badge, int size, double taskbar)
    {
        using var stream = new MemoryStream(TrayBadgeArt.Png(badge, size));
        using var bitmap = WriteableBitmap.Decode(stream);
        using var pixels = bitmap.Lock();
        var grey = new double[size * size];
        var row = new byte[size * 4];
        for (var y = 0; y < size; y++)
        {
            System.Runtime.InteropServices.Marshal.Copy(pixels.Address + (y * pixels.RowBytes), row, 0, row.Length);
            for (var x = 0; x < size; x++)
            {
                var p = row.AsSpan(x * 4, 4);
                var (r, b) = pixels.Format == PixelFormat.Bgra8888 ? (p[2], p[0]) : (p[0], p[2]);
                grey[(y * size) + x] = (((0.2126 * r) + (0.7152 * p[1]) + (0.0722 * b)) / 255) + (taskbar * (1 - (p[3] / 255.0)));
            }
        }

        return grey;
    }

    private static int Different(double[] a, double[] b) => a.Zip(b).Count(p => Math.Abs(p.First - p.Second) > 0.3);

    public static TheoryData<int> AllSizes() => new(TrayBadgeArt.Sizes);

    [AvaloniaTheory]
    [MemberData(nameof(AllSizes))]
    public void EveryState_LooksDifferent_WithoutColour(int size)
    {
        foreach (var taskbar in new[] { 0.1, 0.95 })
        {
            var (normal, low, charging) = (Grey(Normal, size, taskbar), Grey(Low, size, taskbar), Grey(Charging, size, taskbar));

            // At least the stem of the "!" and most of the tile.
            Assert.True(Different(normal, low) >= size / 2, $"low, {size} px");
            Assert.True(Different(normal, charging) > size * size / 3, $"charging, {size} px");
            Assert.True(Different(low, charging) > size * size / 3, $"low and charging, {size} px");
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(AllSizes))]
    public void EveryLevel_HasItsOwnPicture_InsideTheTile(int size)
    {
        foreach (var (charging, low) in new[] { (false, false), (false, true), (true, false) })
        {
            var seen = new HashSet<string>();
            for (var percent = 0; percent <= 100; percent++)
            {
                var badge = new TrayBadge(percent, charging, low);
                Assert.True(seen.Add(Convert.ToBase64String(TrayBadgeArt.Png(badge, size))), $"{badge} at {size} px looks like another level");

                // The numbers never touch the sides: the outer columns are tile only.
                var grey = Grey(badge, size, 0);
                foreach (var x in new[] { 0, size - 1 })
                {
                    var middle = Enumerable.Range(size / 4, size / 2).Select(y => grey[(y * size) + x]).ToList();
                    Assert.True(middle.Max() - middle.Min() < 0.02, $"{badge} at {size} px reaches the edge");
                }
            }
        }
    }

    [AvaloniaFact]
    public void Ico_IsADirectoryOfPngs_OneForEverySize()
    {
        var ico = TrayBadgeArt.Ico(Normal);
        Assert.Equal([0, 0, 1, 0], ico[..4]);
        Assert.Equal(TrayBadgeArt.Sizes.Count, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4)));
        for (var i = 0; i < TrayBadgeArt.Sizes.Count; i++)
        {
            var entry = ico.AsSpan(6 + (16 * i), 16);
            Assert.Equal(TrayBadgeArt.Sizes[i], entry[0]);
            Assert.Equal(TrayBadgeArt.Sizes[i], entry[1]);
            var (length, offset) = (BinaryPrimitives.ReadInt32LittleEndian(entry[8..]), BinaryPrimitives.ReadInt32LittleEndian(entry[12..]));
            using var picture = new Bitmap(new MemoryStream(ico, offset, length));
            Assert.Equal(new PixelSize(entry[0], entry[1]), picture.PixelSize);
        }
    }

    // The icon follows the earbuds

    private sealed class FixedSource(params IEarbudDevice[] devices) : IDeviceSource
    {
        public string Name => "Fixed";

        public event EventHandler? DevicesChanged { add { } remove { } }

        public Task<IReadOnlyList<IEarbudDevice>> DiscoverAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IEarbudDevice>>(devices);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static SimulatedEarbudDevice Buds(int left, int right) => new(new DeviceIdentity("buds", "Buds", null, null, null, SupportTier.Full),
        SimulatedBatteryLayout.BudsAndCase, levels: new Dictionary<BatteryComponent, int> { [BatteryComponent.Left] = left, [BatteryComponent.Right] = right });

    private static async Task RunAsync(IEarbudDevice[] devices, Action<TrayController, TrayIcon, MainWindowViewModel, MainWindow> check)
    {
        var store = new SettingsStore(Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"), "settings.json"));
        var vm = new MainWindowViewModel(new AppOptions(Simulate: true, IncludeNonAudio: false), settings: store, sources: [new FixedSource(devices)]);
        var window = new MainWindow { DataContext = vm };
        using var lifetime = new ClassicDesktopStyleApplicationLifetime();
        var logo = AppIcon.Window();
        var tray = new TrayController(Application.Current!, lifetime, window, vm, logo);
        var icon = Assert.Single(TrayIcon.GetIcons(Application.Current!)!);
        try
        {
            Assert.Null(tray.Badge);
            Assert.Same(logo, icon.Icon);
            await vm.RefreshDevicesAsync();
            Dispatcher.UIThread.RunJobs();
            check(tray, icon, vm, window);
        }
        finally
        {
            tray.Dispose();
            window.Close();
            await vm.DisposeAsync();
        }
    }

    [AvaloniaFact]
    public Task Icon_FollowsLevelChargingAndConnection()
    {
        var buds = Buds(60, 9);
        return RunAsync([buds], (tray, icon, _, _) =>
        {
            Assert.Equal(new TrayBadge(9, false, true), tray.Badge);
            Assert.Equal("Buds\nLeft 60% · Right 9% · Case 64%", icon.ToolTipText);

            buds.Tick(); // 8 %: the simulated bud goes into its case
            buds.Tick(); // and charges
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new TrayBadge(12, true, false), tray.Badge);
            Assert.Equal("Buds\nLeft 58% · Right 12% charging · Case 63%", icon.ToolTipText);
            Assert.Contains("12% charging", ((NativeMenuItem)icon.Menu!.Items[0]).Header);

            buds.SetConnected(false);
            Dispatcher.UIThread.RunJobs();
            Assert.Null(tray.Badge);
            Assert.Equal("Samaat\nNo earbuds connected", icon.ToolTipText);
        });
    }

    [AvaloniaFact]
    public Task Icon_IsLeftAlone_WhenNothingChanged()
    {
        var buds = Buds(60, 50);
        return RunAsync([buds], (_, icon, _, _) =>
        {
            var changes = new List<string>();
            icon.PropertyChanged += (_, e) => changes.Add(e.Property.Name);

            buds.SetConnected(true); // news that isn't
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(changes);

            buds.Tick(); // several properties change; the icon is drawn once
            Dispatcher.UIThread.RunJobs();
            Assert.Single(changes, nameof(TrayIcon.Icon));
        });
    }

    [AvaloniaFact]
    public Task Settings_TurnTheNumberOff_AndSetWhatIsLow() => RunAsync([Buds(60, 30)], (tray, icon, vm, _) =>
    {
        Assert.Equal(new TrayBadge(30, false, false), tray.Badge);

        vm.Settings.LowThreshold = 35;
        Dispatcher.UIThread.RunJobs();
        Assert.True(tray.Badge!.Value.Low);

        vm.Settings.TrayBattery = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Null(tray.Badge);
        Assert.Equal("Buds\nLeft 60% · Right 30% · Case 64%", icon.ToolTipText); // pointing at it still tells

        vm.Settings.TrayBattery = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new TrayBadge(30, false, true), tray.Badge);
    });

    // Windows raises the click; Open is what it runs.
    [AvaloniaFact]
    public Task Open_ShowsTheHiddenWindow() => RunAsync([Buds(60, 50)], (tray, _, _, window) =>
    {
        Assert.False(window.IsVisible);
        tray.Open();
        Assert.True(window.IsVisible);
    });

    [AvaloniaFact]
    public async Task AfterDispose_ReadingsAreIgnored()
    {
        var buds = Buds(60, 50);
        TrayController? kept = null;
        await RunAsync([buds], (tray, _, _, _) =>
        {
            kept = tray;
            buds.Tick(); // queued, and the tray is gone before it runs
        });
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new TrayBadge(50, false, false), kept!.Badge);
    }
}
