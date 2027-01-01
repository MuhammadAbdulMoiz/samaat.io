using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Styling;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Samaat.App.Features.Connections;
using Samaat.App.Features.Overview;
using Samaat.App.Features.Sound;
using Samaat.App.Shell;
using Samaat.Core.Battery;
using Samaat.Core.Profiles;
using Samaat.Core.Settings;

namespace Samaat.App.Tests;

public class MainWindowTests
{
    private static async Task<(MainWindow Window, MainWindowViewModel ViewModel)> ShowAsync(
        DeviceProfileDb? profiles = null, Func<Samaat.Core.Audio.IAudioShare>? audioShareFactory = null, Samaat.Core.Platform.IDefaultOutputSwitcher? outputSwitcher = null,
        TimeProvider? time = null, IReadOnlyList<Samaat.Core.Devices.IDeviceSource>? sources = null)
    {
        // A temp-directory store, so tests never read or write the real %APPDATA% settings.
        var folder = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"));
        var settings = new SettingsStore(Path.Combine(folder, "settings.json"));
        if (time is not null)
        {
            ScreenshotClock.SaveHistory(folder);
        }

        var viewModel = new MainWindowViewModel(new AppOptions(Simulate: true, IncludeNonAudio: false), time: time, settings: settings, profiles: profiles,
            audioShareFactory: audioShareFactory, outputSwitcher: outputSwitcher, sources: sources);
        var window = new MainWindow { DataContext = viewModel };
        window.Show();
        await viewModel.RefreshDevicesAsync();
        Dispatcher.UIThread.RunJobs();
        return (window, viewModel);
    }

    [AvaloniaFact]
    public async Task ChangeLook_OpensMakersAndModels_AndAClickPicksOneAndCloses()
    {
        var (window, viewModel) = await ShowAsync(DeviceProfileDb.Load(Path.Combine(AppContext.BaseDirectory, "devices")));
        var device = viewModel.Devices[0];
        viewModel.SelectDeviceCommand.Execute(device);
        Pump();
        var key = window.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetName(b) == "Change look" && b.IsEffectivelyVisible);
        MenuItem Item(string label) => window.GetVisualDescendants().OfType<MenuItem>().Single(m => m.DataContext is LookOptionViewModel o && o.Label == label);
        static void Pump()
        {
            for (var i = 0; i < 5; i++)
            {
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
        }

        void Open()
        {
            key.Flyout!.ShowAt(key);
            Pump();
        }

        void Click(string label)
        {
            var item = Item(label);
            var at = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), window)!.Value;
            window.MouseMove(at);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Pump();
        }

        Open();
        Click("Another model");
        Click("HUAWEI");
        Click("HUAWEI FreeBuds 7");
        Assert.False(key.Flyout!.IsOpen);
        Assert.True(device.ShowArtworkParts);

        Open();
        Click("Purple");
        Assert.False(key.Flyout.IsOpen);
        Open();
        Assert.True(((LookOptionViewModel)Item("Purple").DataContext!).ShowsRing);
        window.Close();
        await viewModel.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task ShowsSimulatedDevicesWithBatteryTiles()
    {
        var (window, viewModel) = await ShowAsync();

        Assert.Equal(3, viewModel.Devices.Count);
        var buds = viewModel.SelectedDevice!;
        Assert.Equal("Simulated Buds Pro", buds.Name);
        Assert.All(buds.Tiles.Where(t => t.Component != BatteryComponent.Combined), t => Assert.True(t.IsAvailable));
        Assert.False(buds.Tiles.Single(t => t.Component == BatteryComponent.Combined).IsVisible);

        var headset = viewModel.Devices.Single(d => d.Name == "Simulated Headset");
        Assert.True(headset.Tiles.Single(t => t.Component == BatteryComponent.Combined).IsVisible);
        Assert.False(headset.Tiles.Single(t => t.Component == BatteryComponent.Case).IsAvailable);

        window.Close();
        await viewModel.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task Sidebar_ShowsTheFixedLogo_NotAnAccentBox()
    {
        var (window, viewModel) = await ShowAsync();
        viewModel.Settings.SetAccentCommand.Execute(AccentChoice.Ice);

        // The sidebar carries the mark twice: full and compact layouts.
        var logos = window.GetVisualDescendants().OfType<Image>().Where(i => AutomationProperties.GetName(i) == "Samaat").ToList();
        Assert.NotEmpty(logos);
        Assert.All(logos, logo => Assert.Same(Samaat.UI.Logo.Image, logo.Source));

        viewModel.Settings.SetAccentCommand.Execute(AccentChoice.Lime);
        window.Close();
        await viewModel.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task LowBudRaisesAlert()
    {
        var (window, viewModel) = await ShowAsync();

        // "Simulated Buds Lite" starts with its right bud at 17%.
        Assert.Contains(viewModel.Alerts, a => a.Contains("Simulated Buds Lite: right bud low"));

        window.Close();
        await viewModel.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task NavigationSwitchesSections()
    {
        var (window, viewModel) = await ShowAsync();

        Assert.True(viewModel.IsOverview);
        viewModel.NavigateCommand.Execute(AppSection.Sound);
        Assert.True(viewModel.IsSound);
        Assert.False(viewModel.IsOverview);
        viewModel.NavigateCommand.Execute(AppSection.Connections);
        Assert.True(viewModel.IsConnections);
        viewModel.NavigateCommand.Execute(AppSection.Info);
        Assert.True(viewModel.IsInfo);
        viewModel.NavigateCommand.Execute(AppSection.Details);
        Assert.IsType<DetailsPageModel>(viewModel.CurrentPage);
        viewModel.NavigateCommand.Execute(AppSection.Settings);
        Assert.True(viewModel.IsSettings);
        Assert.False(viewModel.ShowEmptyState);

        window.Close();
        await viewModel.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task DevicesExposeModuleViewModels()
    {
        var (window, viewModel) = await ShowAsync();
        var pro = viewModel.Devices.Single(d => d.Name == "Simulated Buds Pro");
        var headset = viewModel.Devices.Single(d => d.Name == "Simulated Headset");

        Assert.True(pro.NoiseControl.IsSelector);
        Assert.True(pro.Connections.HasMultipoint);
        Assert.True(headset.NoiseControl.IsUnavailable);
        Assert.False(headset.Connections.HasMultipoint);
        Assert.Empty(pro.Info.UnavailableGroups); // every battery level, including the derived overall one, is available
        Assert.Equal(["Battery", "Noise control", "Equalizer", "Connections"], headset.Info.UnavailableGroups.Select(g => g.Module));

        window.Close();
        await viewModel.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task HeroShowsEachPartWithItsLevel_WhenTheProfileHasPartImages()
    {
        // A profile for the simulated buds whose three part images are copies of a shipped picture.
        var dir = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var photo = Path.Combine(AppContext.BaseDirectory, "devices", "audionic", "paradox-e.webp");
        foreach (var part in new[] { "left", "right", "case" })
        {
            File.Copy(photo, Path.Combine(dir, $"{part}.webp"));
        }

        File.WriteAllText(Path.Combine(dir, "pro.json"), """
            { "id": "sim.pro", "displayName": "Pro", "match": { "namePattern": "^Simulated Buds Pro$" }, "image": "left.webp",
              "images": { "left": "left.webp", "right": "right.webp", "case": "case.webp" } }
            """);
        // A fake clock, so the simulator's 2 s battery tick can't change the levels before they're read.
        var (window, viewModel) = await ShowAsync(DeviceProfileDb.Load(dir), time: new Microsoft.Extensions.Time.Testing.FakeTimeProvider());

        List<string> VisibleNames() => window.GetVisualDescendants().OfType<Control>()
            .Where(c => c.IsEffectivelyVisible && AutomationProperties.GetName(c) is { } n && (n.StartsWith("Left bud,") || n.StartsWith("Right bud,") || n.StartsWith("Case,")))
            .Select(c => AutomationProperties.GetName(c)!).ToList();

        // The simulator starts its buds at 93% and 81% and its case at 64%, none charging.
        Assert.Equal(["Left bud, 93 percent", "Case, 64 percent", "Right bud, 81 percent"], VisibleNames());

        viewModel.SelectDeviceCommand.Execute(viewModel.Devices.Single(d => d.Name == "Simulated Buds Lite")); // no profile
        Dispatcher.UIThread.RunJobs();
        Assert.False(viewModel.SelectedDevice!.ShowArtworkParts); // no profile photos: the unknown pieces look instead
        Assert.True(viewModel.SelectedDevice.ShowUnknownPieces);

        window.Close();
        await viewModel.DisposeAsync();
        Directory.Delete(dir, recursive: true);
    }

    /// <summary>Lets page cross-fades and value transitions finish (headless time only moves when ticked).</summary>
    /// <summary>Longer than the slowest transition in the styles (0.26 s), with margin.</summary>
    private static readonly TimeSpan TransitionBudget = TimeSpan.FromMilliseconds(500);

    private static void SettleAnimations()
    {
        // Transitions (e.g. the 260 ms ProgressBar value glide) run on real time, so a fixed tick count finishes them
        // only on machines slow enough to take 260 ms over it. Tick until a real-time budget has passed instead.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(2);
        }
        while (clock.Elapsed < TransitionBudget);
    }

    /// <summary>The docs screenshots run on <see cref="ScreenshotClock"/>, so the same frame renders the same every time.</summary>
    private static Task<(MainWindow Window, MainWindowViewModel ViewModel)> ShowForScreenshotsAsync(
        Func<Samaat.Core.Audio.IAudioShare>? audioShareFactory = null, Samaat.Core.Platform.IDefaultOutputSwitcher? outputSwitcher = null)
    {
        var clock = ScreenshotClock.Create();
        return ShowAsync(audioShareFactory: audioShareFactory, outputSwitcher: outputSwitcher, time: clock, sources: ScreenshotClock.Sources(clock));
    }

    /// <summary>Screenshot churn (audit issue 10): a simulator tick or the wall clock moving must not change a frame.</summary>
    [AvaloniaFact]
    public async Task ScreenshotFrames_DontChange_AsRealTimePasses()
    {
        var (window, viewModel) = await ShowForScreenshotsAsync();
        try
        {
            viewModel.NavigateCommand.Execute(AppSection.Info);
            SettleAnimations();
            SettleAnimations(); // the stage's own movements at the start take up to 0.9 s
            var before = Png(window);
            for (var (tries, still) = (0, false); tries < 20 && !still; tries++) // until the 3D models are built and in place
            {
                await Task.Delay(TimeSpan.FromSeconds(0.5));
                SettleAnimations();
                var now = Png(window);
                (still, before) = (now.AsSpan().SequenceEqual(before), now);
            }

            await Task.Delay(TimeSpan.FromSeconds(2.5)); // longer than the simulator's 2 s battery tick
            Dispatcher.UIThread.RunJobs();
            SettleAnimations();

            Assert.Equal(before, Png(window));
        }
        finally
        {
            window.Close();
            await viewModel.DisposeAsync();
        }

        static byte[] Png(Window window)
        {
            using var stream = new MemoryStream();
            window.CaptureRenderedFrame()!.Save(stream);
            return stream.ToArray();
        }
    }

    /// <summary>Set SAMAAT_SCREENSHOTS to a directory to save rendered screenshots for review.</summary>
    [AvaloniaFact]
    public async Task RendersScreenshots()
    {
        var (window, viewModel) = await ShowForScreenshotsAsync();
        var directory = Environment.GetEnvironmentVariable("SAMAAT_SCREENSHOTS");
        // Still pictures: the connect ring runs for longer than a frame waits. Settings itself is shown with its default.
        viewModel.Settings.ReduceMotion = true;
        // The docs know the simulated devices without their "sim-" prefix.
        static string FileName(DeviceViewModel d) => d.Device.Identity.Id.Replace("sim-", "");

        foreach (var (variant, suffix) in new[] { (ThemeVariant.Dark, ""), (ThemeVariant.Light, "-light") })
        {
            Application.Current!.RequestedThemeVariant = variant;
            // Through Settings too: any settings change (a layout switch, say) re-applies the saved theme.
            viewModel.Settings.Theme = variant == ThemeVariant.Dark ? ThemeChoice.Dark : ThemeChoice.Light;

            void Capture(string name)
            {
                SettleAnimations();
                var frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                if (directory is not null)
                {
                    Directory.CreateDirectory(directory);
                    frame!.Save(Path.Combine(directory, $"{name}{suffix}.png"));
                }
            }

            foreach (var device in viewModel.Devices.ToList())
            {
                viewModel.SelectDeviceCommand.Execute(device);
                foreach (var section in Enum.GetValues<AppSection>().Where(s => s is not (AppSection.Settings or AppSection.Help or AppSection.WhatsNew)))
                {
                    viewModel.NavigateCommand.Execute(section);
                    var page = section == AppSection.Overview ? "" : $"-{section.ToString().ToLowerInvariant()}";
                    Capture($"{FileName(device)}{page}");
                }
            }

            // A disconnected device shows the hero Connect button.
            var lite = viewModel.Devices.Single(d => d.Name == "Simulated Buds Lite");
            viewModel.SelectDeviceCommand.Execute(lite);
            viewModel.NavigateCommand.Execute(AppSection.Overview);
            ((Samaat.Simulator.SimulatedEarbudDevice)lite.Device).SetConnected(false);
            Dispatcher.UIThread.RunJobs();
            Capture("buds-lite-disconnected");
            ((Samaat.Simulator.SimulatedEarbudDevice)lite.Device).SetConnected(true);
            Dispatcher.UIThread.RunJobs();

            viewModel.NavigateCommand.Execute(AppSection.Settings);
            viewModel.Settings.ReduceMotion = false;
            Capture("settings");
            viewModel.Settings.ReduceMotion = true;

            // The other layouts: Focus for each device (and one "More" page), then Glance.
            viewModel.SetDashboardCommand.Execute(DashboardView.Focus);
            foreach (var device in viewModel.Devices.ToList())
            {
                viewModel.SelectDeviceCommand.Execute(device);
                viewModel.NavigateCommand.Execute(AppSection.Overview);
                Capture($"focus-{FileName(device)}");
            }

            viewModel.SelectDeviceCommand.Execute(viewModel.Devices[0]);
            viewModel.NavigateCommand.Execute(AppSection.Sound);
            Capture("focus-buds-pro-sound");
            viewModel.NavigateCommand.Execute(AppSection.Overview);

            viewModel.SetDashboardCommand.Execute(DashboardView.Glance);
            Capture("glance");
            viewModel.SetDashboardCommand.Execute(DashboardView.Studio);
        }

        // Glance in a small window, and the filter's empty state when nothing is connected.
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        viewModel.SetDashboardCommand.Execute(DashboardView.Glance);
        window.Width = 420;
        SettleAnimations();
        var small = window.CaptureRenderedFrame();
        Assert.NotNull(small);
        if (directory is not null)
        {
            small!.Save(Path.Combine(directory, "glance-narrow.png"));
        }

        window.Width = 1180;
        viewModel.SetDashboardCommand.Execute(DashboardView.Studio);
        foreach (var simulated in viewModel.Devices.Select(d => d.Device).OfType<Samaat.Simulator.SimulatedEarbudDevice>())
        {
            simulated.SetConnected(false);
        }

        SettleAnimations();
        viewModel.SetDeviceFilterCommand.Execute(DeviceFilter.Paired);
        viewModel.SetDeviceFilterCommand.Execute(DeviceFilter.Connected);
        SettleAnimations();
        Assert.True(viewModel.ShowFilterEmpty);
        var none = window.CaptureRenderedFrame();
        Assert.NotNull(none);
        if (directory is not null)
        {
            none!.Save(Path.Combine(directory, "no-connected-devices.png"));
        }

        viewModel.SetDeviceFilterCommand.Execute(DeviceFilter.Paired);
        foreach (var simulated in viewModel.Devices.Select(d => d.Device).OfType<Samaat.Simulator.SimulatedEarbudDevice>())
        {
            simulated.SetConnected(true);
        }

        SettleAnimations();
        viewModel.SetDeviceFilterCommand.Execute(DeviceFilter.Connected);

        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        viewModel.SelectDeviceCommand.Execute(viewModel.Devices[0]);
        viewModel.NavigateCommand.Execute(AppSection.Overview);

        // Narrow window: the sidebar collapses to a rail and the device rail stacks above the workspace.
        window.Width = 720;
        SettleAnimations();
        var narrow = window.CaptureRenderedFrame();
        Assert.NotNull(narrow);
        if (directory is not null)
        {
            narrow!.Save(Path.Combine(directory, "buds-pro-narrow.png"));
        }

        // Wide window with the sidebar collapsed by hand.
        window.Width = 1180;
        SettleAnimations();
        Assert.False(viewModel.IsSidebarCompact);
        viewModel.ToggleSidebarCommand.Execute(null);
        SettleAnimations();
        var collapsed = window.CaptureRenderedFrame();
        Assert.NotNull(collapsed);
        if (directory is not null)
        {
            collapsed!.Save(Path.Combine(directory, "buds-pro-sidebar-collapsed.png"));
        }

        viewModel.ToggleSidebarCommand.Execute(null);


        // The Share audio card needs fake outputs, so it gets its own window.
        var fakes = new List<FakeAudioShare>();
        var (shareWindow, shareViewModel) = await ShowForScreenshotsAsync(audioShareFactory: () =>
        {
            var fake = new FakeAudioShare();
            if (fakes.Count == 0)
            {
                fake.Outputs =
                [
                    new("hp", "Headphones (Quantum)", true),
                    new("spk", "Speakers (Realtek)", false),
                    new("tv", "LG TV", false),
                    new("xm5", "WH-1000XM5 Headset", false),
                ];
            }

            fakes.Add(fake);
            return fake;
        }, outputSwitcher: new FakeSwitcher());
        shareViewModel.SelectDeviceCommand.Execute(shareViewModel.Devices[0]);
        shareViewModel.NavigateCommand.Execute(AppSection.Sound);
        var speakers = shareViewModel.AudioShare.Rows[0];
        speakers.IsSharing = true;
        await Task.Delay(100);
        Dispatcher.UIThread.RunJobs();
        speakers.DelayMs = 120;
        foreach (var (variant, suffix) in new[] { (ThemeVariant.Dark, ""), (ThemeVariant.Light, "-light") })
        {
            Application.Current!.RequestedThemeVariant = variant;
            SettleAnimations();
            var scroller = shareWindow.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Extent.Height > s.Viewport.Height);
            shareViewModel.Alerts.Clear();
            scroller.ScrollToEnd();
            SettleAnimations();
            SettleAnimations();
            Assert.Empty(shareViewModel.Alerts);
            var shareFrame = shareWindow.CaptureRenderedFrame();
            Assert.NotNull(shareFrame);
            if (directory is not null)
            {
                shareFrame!.Save(Path.Combine(directory, $"buds-pro-sound-share{suffix}.png"));
            }
        }

        shareWindow.Close();
        await shareViewModel.DisposeAsync();
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        window.Close();
        await viewModel.DisposeAsync();
    }
}
