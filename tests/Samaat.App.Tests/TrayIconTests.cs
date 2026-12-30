using System.Buffers.Binary;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Samaat.App.Shell;
using Samaat.App.Tray;
using Samaat.Core.Battery;
using Samaat.Core.Devices;
using Samaat.Core.Platform;
using Samaat.Core.Settings;
using Samaat.Simulator;

namespace Samaat.App.Tests;

/// <summary>The live tray icon: the picture itself, and when it changes. The real Windows taskbar is checked by hand.</summary>
public class TrayIconTests
{
    /// <summary>The picture's pixels, colour and see-through part apart.</summary>
    private static Color[] Pixels(byte[] png)
    {
        using var stream = new MemoryStream(png);
        using var bitmap = WriteableBitmap.Decode(stream);
        using var frame = bitmap.Lock();
        var (width, height) = (frame.Size.Width, frame.Size.Height);
        var pixels = new Color[width * height];
        var row = new byte[width * 4];
        for (var y = 0; y < height; y++)
        {
            System.Runtime.InteropServices.Marshal.Copy(frame.Address + (y * frame.RowBytes), row, 0, row.Length);
            for (var x = 0; x < width; x++)
            {
                var p = row.AsSpan(x * 4, 4);
                var (r, b) = frame.Format == PixelFormat.Bgra8888 ? (p[2], p[0]) : (p[0], p[2]);
                pixels[(y * width) + x] = Color.FromArgb(p[3], r, p[1], b);
            }
        }

        return pixels;
    }

    private static bool Solid(Color c) => c.A > 250;

    private static bool Grey(Color c) => Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) < 12;

    public static TheoryData<int> AllSizes() => new(TrayBadgeArt.Sizes);

    private static readonly TrayBatteryState[] Coloured = [TrayBatteryState.Charging, TrayBatteryState.Low, TrayBatteryState.Critical];

    [AvaloniaTheory]
    [MemberData(nameof(AllSizes))]
    public void Charge_GrowsWithTheLevel(int size)
    {
        // In columns that hold any of the charge, since the digits cover some of it.
        int Width(int percent)
        {
            var pixels = Pixels(TrayBadgeArt.Png(new TrayBadge(percent, TrayBatteryState.Critical), size, false));
            return Enumerable.Range(0, size).Count(x => Enumerable.Range(size / 3, size - (size / 3)).Any(y => pixels[(y * size) + x] is var c && Solid(c) && !Grey(c)));
        }

        var widths = Enumerable.Range(0, 101).Select(Width).ToList();
        Assert.All(widths.Zip(widths.Skip(1)), p => Assert.True(p.Second >= p.First - 1, $"{p.First} to {p.Second} columns at {size} px"));
        Assert.Equal(0, widths[0]);
        Assert.InRange(widths[50], widths[100] * 0.4, widths[100] * 0.6);
        Assert.InRange(widths[100], size * 0.6, size);
    }

    [AvaloniaTheory]
    [MemberData(nameof(AllSizes))]
    public void EveryLevel_HasItsOwnPicture(int size)
    {
        foreach (var state in Enum.GetValues<TrayBatteryState>())
        {
            var pictures = Enumerable.Range(0, 101).Select(p => Convert.ToBase64String(TrayBadgeArt.Png(new TrayBadge(p, state), size, false)));
            Assert.Equal(101, pictures.Distinct().Count());
        }
    }

    // Like Windows' battery: lines and digits are in the taskbar's text colour, and only the charge is ever coloured.
    [AvaloniaTheory]
    [MemberData(nameof(AllSizes))]
    public void OnlyTheCharge_IsColoured(int size)
    {
        foreach (var light in new[] { false, true })
        {
            var normal = Pixels(TrayBadgeArt.Png(new TrayBadge(60), size, light));
            Assert.All(normal.Where(Solid), c => Assert.True(Grey(c)));
            foreach (var state in Coloured)
            {
                var pixels = Pixels(TrayBadgeArt.Png(new TrayBadge(60, state), size, light));
                var coloured = pixels.Where(Solid).Where(c => !Grey(c)).ToList();
                Assert.True(coloured.Count > size, $"{state} at {size} px has no colour");
                Assert.All(coloured, c => Assert.True(state == TrayBatteryState.Charging ? c.G > c.R : c.R > c.G));

                // The bottom of the outline, where nothing else reaches.
                var bottom = Enumerable.Range(size / 4, size / 2).Select(x => ((size - 1) * size) + x);
                Assert.All(bottom, i => Assert.Equal(normal[i], pixels[i]));
                Assert.All(bottom, i => Assert.Equal(light ? Color.Parse("#191919") : Colors.White, pixels[i]));
            }
        }
    }

    // The digits are read on the charge, on the empty part and across its edge.
    [AvaloniaFact]
    public void Digits_StandOutFromEveryCharge()
    {
        foreach (var light in new[] { false, true })
        {
            var (ink, taskbar) = light ? (Color.Parse("#191919"), Color.Parse("#EEF1F5")) : (Colors.White, Color.Parse("#1C222E"));
            foreach (var state in Enum.GetValues<TrayBatteryState>())
            {
                // A full 64 px icon: a corner of the charge that no digit covers.
                var charge = Pixels(TrayBadgeArt.Png(new TrayBadge(100, state), 64, light))[(56 * 64) + 32];
                var seen = Color.FromRgb(Over(charge.R, taskbar.R, charge.A), Over(charge.G, taskbar.G, charge.A), Over(charge.B, taskbar.B, charge.A));
                Assert.True(Contrast(ink, seen) >= 3.5, $"{state}, light {light}: {Contrast(ink, seen):0.0} on {seen}");
            }
        }
    }

    private static byte Over(byte top, byte below, byte alpha) => (byte)(((top * alpha) + (below * (255 - alpha))) / 255);

    private static double Contrast(Color a, Color b)
    {
        static double Part(byte v) => v / 255.0 is var c && c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        static double Light(Color c) => (0.2126 * Part(c.R)) + (0.7152 * Part(c.G)) + (0.0722 * Part(c.B));
        var (x, y) = (Light(a), Light(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    [AvaloniaTheory]
    [MemberData(nameof(AllSizes))]
    public void Charging_HasABolt_SoItDoesntDependOnColour(int size)
    {
        var normal = Pixels(TrayBadgeArt.Png(new TrayBadge(30), size, false));
        var charging = Pixels(TrayBadgeArt.Png(new TrayBadge(30, TrayBatteryState.Charging), size, false));

        // Above the battery, right of the earbuds: empty, unless there is a bolt.
        var above = Enumerable.Range(0, size * size).Where(i => i / size < size / 4 && i % size >= size * 11 / 16).ToList();
        Assert.All(above, i => Assert.Equal(0, normal[i].A));
        Assert.Contains(above, i => Solid(charging[i]));
    }

    [AvaloniaTheory]
    [MemberData(nameof(AllSizes))]
    public void Earbuds_AreTwoSeparateShapes(int size)
    {
        var pixels = Pixels(TrayBadgeArt.Png(new TrayBadge(100), size, false));
        foreach (var row in new[] { size / 8, size / 4 }) // through the heads and the stems
        {
            var ink = Enumerable.Range(0, size).Select(x => pixels[(row * size) + x].A > 128).Append(false).ToList();
            Assert.Equal(2, ink.Zip(ink.Skip(1)).Count(p => p.First && !p.Second));
        }
    }

    [AvaloniaFact]
    public void Ico_IsADirectoryOfPngs_OneForEverySize()
    {
        var ico = TrayBadgeArt.Ico(new TrayBadge(64), false);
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

    private sealed class FakeTaskbar : ITaskbarTheme
    {
        public bool Disposed { get; private set; }

        public bool IsLight { get; private set; }

        public event EventHandler? Changed;

        public void Set(bool light)
        {
            IsLight = light;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose() => Disposed = true;
    }

    private static SimulatedEarbudDevice Buds(int left, int right) => new(new DeviceIdentity("buds", "Buds", null, null, null, SupportTier.Full),
        SimulatedBatteryLayout.BudsAndCase, levels: new Dictionary<BatteryComponent, int> { [BatteryComponent.Left] = left, [BatteryComponent.Right] = right });

    private static async Task RunAsync(IEarbudDevice[] devices, Action<TrayController, TrayIcon, MainWindowViewModel, MainWindow> check, FakeTaskbar? taskbar = null)
    {
        var store = new SettingsStore(Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"), "settings.json"));
        var vm = new MainWindowViewModel(new AppOptions(Simulate: true, IncludeNonAudio: false), settings: store, sources: [new FixedSource(devices)]);
        var window = new MainWindow { DataContext = vm };
        using var lifetime = new ClassicDesktopStyleApplicationLifetime();
        var logo = AppIcon.Window();
        var tray = new TrayController(Application.Current!, lifetime, window, vm, logo, taskbar ?? new FakeTaskbar());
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
            Assert.Equal(new TrayBadge(9, TrayBatteryState.Critical), tray.Badge);
            Assert.Equal("Buds\nLeft 60% · Right 9% · Case 64%", icon.ToolTipText);

            buds.Tick(); // 8 %: the simulated bud goes into its case
            buds.Tick(); // and charges
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new TrayBadge(12, TrayBatteryState.Charging), tray.Badge);
            Assert.Equal("Buds\nLeft 58% · Right 12% charging · Case 63%", icon.ToolTipText);
            Assert.Contains("12% charging", ((NativeMenuItem)icon.Menu!.Items[0]).Header);

            buds.SetConnected(false);
            Dispatcher.UIThread.RunJobs();
            Assert.Null(tray.Badge);
            Assert.Equal("Samaat\nNo earbuds connected", icon.ToolTipText);

            buds.SetConnected(true);
            Dispatcher.UIThread.RunJobs();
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
        Assert.Equal(new TrayBadge(30), tray.Badge);

        vm.Settings.LowThreshold = 35;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(TrayBatteryState.Low, tray.Badge!.Value.State);

        vm.Settings.CriticalThreshold = 32;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(TrayBatteryState.Critical, tray.Badge!.Value.State);

        vm.Settings.TrayBattery = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Null(tray.Badge);
        Assert.Equal("Buds\nLeft 60% · Right 30% · Case 64%", icon.ToolTipText); // pointing at it still tells

        vm.Settings.TrayBattery = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new TrayBadge(30, TrayBatteryState.Critical), tray.Badge);
    });

    [AvaloniaFact]
    public async Task Icon_FollowsTheTaskbarColour()
    {
        var taskbar = new FakeTaskbar();
        await RunAsync([Buds(60, 50)], (_, icon, _, _) =>
        {
            var dark = icon.Icon;

            taskbar.Set(light: true);
            Dispatcher.UIThread.RunJobs();
            var light = icon.Icon;
            Assert.NotSame(dark, light);

            taskbar.Set(light: true); // the key changed, the colour didn't
            Dispatcher.UIThread.RunJobs();
            Assert.Same(light, icon.Icon);
        }, taskbar);

        Assert.True(taskbar.Disposed);
    }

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

        Assert.Equal(new TrayBadge(50), kept!.Badge);
    }
}
