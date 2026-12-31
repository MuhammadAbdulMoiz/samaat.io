using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Features.Overview;
using Samaat.App.Features.Settings;
using Samaat.App.Shell;
using Samaat.Core.Battery;
using Samaat.Core.Devices;
using Samaat.Core.NoiseControl;
using Samaat.Core.Settings;
using Samaat.Simulator;
using Samaat.UI.Controls;

namespace Samaat.App.Tests;

/// <summary>The second look: ringed earbuds, noise control as pictures, battery over time, grouped settings, helpful empty pages.</summary>
public class RoundTwoTests
{
    private static async Task<(MainWindow Window, MainWindowViewModel Vm)> ShowAsync(double width = 1180, SimulatorScenario scenario = SimulatorScenario.Demo, string? folder = null)
    {
        var store = new SettingsStore(Path.Combine(folder ?? Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N")), "settings.json"));
        var vm = new MainWindowViewModel(new AppOptions(Simulate: true, IncludeNonAudio: false, Scenario: scenario), settings: store, motion: new FakeMotion(true));
        var window = new MainWindow { DataContext = vm, Width = width, Height = 780 };
        window.Show();
        await vm.RefreshDevicesAsync();
        Pump();
        return (window, vm);
    }

    private static void Pump()
    {
        for (var i = 0; i < 3; i++)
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

    private static void Select(MainWindowViewModel vm, string name)
    {
        vm.SelectDeviceCommand.Execute(vm.Devices.Single(d => d.Name == "Simulated " + name));
        Pump();
    }

    // The earbuds

    [AvaloniaFact]
    public async Task Hero_GivesEachPieceItsOwnRing_AndAHeadsetOne()
    {
        var (window, vm) = await ShowAsync();
        Select(vm, "Buds Pro");
        Assert.Equal(vm.SelectedDevice!.HeroPieces.Select(p => p.Percent), Shown<BatteryRing>(window).Select(r => r.Value));

        Select(vm, "Headset");
        Assert.Equal(vm.SelectedDevice!.SummaryPercent, Assert.Single(Shown<BatteryRing>(window)).Value);
        await CloseAsync(window, vm);
    }

    [AvaloniaTheory]
    [InlineData("Buds Pro", true)]
    [InlineData("Headset", false)]
    public async Task MovePicture_ShowsWhatMoves(string device, bool earbuds)
    {
        var (window, vm) = await ShowAsync();
        Select(vm, device);
        vm.SelectedDevice!.ChangeLookCommand.Execute("unknown.single"); // drawn, not the picture of a model
        vm.NavigateCommand.Execute(AppSection.Connections);
        Pump();

        var track = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "MovePicture");
        // Shown on its own, because the picture only appears once a phone is paired.
        track.SetCurrentValue(Visual.IsVisibleProperty, true);
        for (Visual? parent = track.GetVisualParent(); parent is not null and not Window; parent = parent.GetVisualParent())
        {
            parent.SetCurrentValue(Visual.IsVisibleProperty, true);
        }

        Pump();
        var moving = track.GetVisualDescendants().OfType<MoveTrack>().Single();
        Assert.Equal(earbuds, Shown<BudArt>(moving).Any());
        Assert.Equal(!earbuds, Shown<PathIcon>(moving).Any());
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task Glance_KeepsEveryRingInsideItsCard_InItsSmallestWindow()
    {
        var (window, vm) = await ShowAsync();
        vm.SetDashboardCommand.Execute(DashboardView.Glance);
        window.Width = MainWindow.GlanceMinWidth;
        Pump();

        var cards = Shown<Border>(window).Where(b => b.Classes.Contains("glanceCard")).ToList();
        Assert.NotEmpty(cards);
        Assert.All(cards, card => Assert.All(Shown<BatteryRing>(card), ring =>
        {
            var right = ring.TranslatePoint(new Point(ring.Bounds.Width, 0), card)!.Value.X;
            Assert.True(right <= card.Bounds.Width, $"a ring ends {right - card.Bounds.Width:0} px outside its card");
        }));
        await CloseAsync(window, vm);
    }

    // Noise control

    [AvaloniaFact]
    public async Task ARefusedChoice_SaysSoOnTheGlanceCard()
    {
        var (window, vm) = await ShowAsync();
        vm.SetDashboardCommand.Execute(DashboardView.Glance);
        Pump();
        var buds = vm.Devices.Single(d => d.Name == "Simulated Buds Pro");
        ((SimulatedNoiseControl)buds.Device.GetFeature<INoiseControlFeature>()!).FailNextCommand = true;

        buds.NoiseControl.Modes[0].SelectCommand.Execute(null);
        await buds.NoiseControl.PendingCommand;
        Pump();

        Assert.NotNull(buds.NoiseControl.ErrorText);
        Assert.Contains(buds.NoiseControl.ErrorText, Shown<TextBlock>(window).Select(t => t.Text));
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task NoiseTiles_SwitchTheMode_AlsoOnAModelWithOneSwitch()
    {
        var (window, vm) = await ShowAsync();
        Select(vm, "Buds Lite");
        var noise = vm.SelectedDevice!.NoiseControl;
        Assert.True(noise.IsToggle);

        var tiles = Shown<Button>(window).Where(b => b.Classes.Contains("key")).ToList();
        Assert.Equal(["Noise cancelling", "Off"], tiles.Select(AutomationProperties.GetName));
        tiles[0].Command!.Execute(null);
        await noise.PendingCommand;
        Pump();

        Assert.Equal(NoiseMode.NoiseCancelling, noise.SelectedMode);
        Assert.Equal([true, false], tiles.Select(t => t.Classes.Contains("selected")));
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task EveryNoiseMode_HasItsOwnPicture_AndTheLightSitsUnderTheChosenOne()
    {
        var (window, vm) = await ShowAsync();
        Select(vm, "Buds Pro");
        var keys = Shown<Button>(window).Where(b => b.Classes.Contains("key")).ToList();
        Assert.Equal(4, keys.Select(k => k.GetVisualDescendants().OfType<ModeGlyph>().Single().Kind).Distinct().Count());

        var noise = vm.SelectedDevice!.NoiseControl;
        var light = Shown<SlidingKeys>(window).Single();
        foreach (var key in keys)
        {
            key.Command!.Execute(null);
            await noise.PendingCommand;
            Pump();
            var place = key.TranslatePoint(default, light)!.Value.X;
            Assert.Equal((place, place + key.Bounds.Width), (light.From, light.To));
        }

        await CloseAsync(window, vm);
    }

    // Long messages wrap inside their box: a row of stacked parts never gave the text a width to wrap at.
    [AvaloniaTheory]
    [InlineData(AppSection.Overview)]
    [InlineData(AppSection.Sound)]
    public async Task ALongError_WrapsInsideItsBox(AppSection section)
    {
        var (window, vm) = await ShowAsync(700);
        Select(vm, "Buds Pro");
        vm.NavigateCommand.Execute(section);
        var text = string.Join(" ", Enumerable.Repeat("The earbuds didn't answer in time.", 8));
        vm.SelectedDevice!.NoiseControl.ErrorText = text;
        Pump();

        var block = Shown<TextBlock>(window).Single(t => t.Text == text);
        var box = block.FindAncestorOfType<Border>()!;
        Assert.True(block.Bounds.Height > 30, "one long line");
        Assert.True(block.TranslatePoint(new Point(block.Bounds.Width, 0), box)!.Value.X <= box.Bounds.Width, "past the edge of its box");
        await CloseAsync(window, vm);
    }

    // Battery over time

    [Fact]
    public void Trend_LeavesAGapWhereNobodyWatched()
    {
        var start = new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero);
        var trend = new BatteryTrendViewModel();

        trend.Update([new(start, 90, false), new(start.AddMinutes(4), 88, false), new(start.AddHours(2), 60, false)],
            start.AddHours(4), TimeZoneInfo.Utc, isConnected: true, hasLevel: true);

        // A bar an hour, the last one for the hour it is now (12:00): 8:00 and 10:00 were seen, the rest wasn't.
        Assert.Equal([null, null, null, 0.88, null, 0.6, null, null], trend.Bars.Select(b => b.Level));
        Assert.Equal("Last 8 hours", trend.Title);
        Assert.True(trend.ShowsAway);
        Assert.False(trend.ShowsCharging);
    }

    [Fact]
    public void Trend_KeepsToTheHoursOnTheClock_AlsoHalfAnHourOff()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("half", TimeSpan.FromHours(5.5), "half", "half");
        var now = new DateTimeOffset(2026, 12, 30, 12, 45, 0, TimeSpan.FromHours(5.5));
        var trend = new BatteryTrendViewModel();

        trend.Update([new(now.AddMinutes(-50), 40, true), new(now.AddMinutes(-40), 15, false), new(now, 14, false)], now, zone, isConnected: true, hasLevel: true);

        Assert.Equal(new DayBar(0.4, Charging: true), trend.Bars[^2]);
        Assert.Equal(new DayBar(0.14, Low: true), trend.Bars[^1]);
        Assert.Equal([1, 3, 5, 7], trend.Marks.Select(m => m.Bar)); // 5:00 to 12:00, a time every other hour
    }

    [Theory]
    [InlineData(3, "Almost empty")]
    [InlineData(42, "About 40 min left")]
    [InlineData(59, "About 1 h left")]
    [InlineData(118, "About 2 h left")]
    [InlineData(203, "About 3 h 20 min left")]
    public void TimeLeft_IsRounded_LikeTheGuessItIs(int minutes, string text) =>
        Assert.Equal(text, BatteryTrendViewModel.TimeLeftText(TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void Trend_SaysWhyThereIsNoGuess()
    {
        var now = new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero);
        var trend = new BatteryTrendViewModel();
        string Headline(IReadOnlyList<BatterySample> samples, bool connected = true)
        {
            trend.Update(samples, now, TimeZoneInfo.Utc, connected, hasLevel: samples.Count > 0);
            return trend.Headline;
        }

        Assert.Equal("Nothing to show yet", Headline([]));
        Assert.False(trend.HasLevels);
        Assert.Equal("Time left is coming", Headline([new(now, 50, false)]));
        Assert.Equal("Charging", Headline([new(now, 50, true)]));
        Assert.Equal("Not connected", Headline([new(now, 50, false)], connected: false));
    }

    [Fact]
    public void Trend_SaysWhatIsComing_UntilTheFirstHourIsOver()
    {
        var start = new DateTimeOffset(2026, 12, 30, 8, 50, 0, TimeSpan.Zero);
        var trend = new BatteryTrendViewModel();
        void After(int minutes, int minutesPerPercent, bool charging = false) =>
            trend.Update([.. from m in Enumerable.Range(0, minutes + 1) select new BatterySample(start.AddMinutes(m), 80 - (m / minutesPerPercent), charging)],
                start.AddMinutes(minutes), TimeZoneInfo.Utc, isConnected: true, hasLevel: true);

        // The clock has passed nine, so there are two bars to draw, but only a quarter of an hour behind them.
        After(15, minutesPerPercent: 5);
        Assert.False(trend.ShowsBars);
        Assert.Equal(("Battery", ""), (trend.Title, trend.CardText));
        Assert.Equal("Time left is coming", trend.WaitingTitle);
        Assert.Contains("at least 20 minutes", trend.WaitingNote);

        // The stage has the time left, or says that it's charging: only the bars are still to come.
        After(40, minutesPerPercent: 5);
        Assert.NotNull(trend.StageText);
        Assert.False(trend.ShowsBars);
        Assert.Equal("The chart is coming", trend.WaitingTitle);
        After(15, minutesPerPercent: 5, charging: true);
        Assert.Equal("The chart is coming", trend.WaitingTitle);

        After(60, minutesPerPercent: 5);
        Assert.True(trend.ShowsBars);
        Assert.Equal("Last 8 hours", trend.Title);

        // A battery too slow for a guess gets its bars all the same, and the card still says what is coming.
        After(60, minutesPerPercent: 40);
        Assert.True(trend.ShowsBars);
        Assert.Equal("Time left is coming", trend.CardText);
    }

    [Fact]
    public void Trend_WaitsForASecondBar_AfterAShortListen()
    {
        var start = new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero);
        var trend = new BatteryTrendViewModel();

        trend.Update([new(start, 80, false), new(start.AddMinutes(5), 79, false)], start.AddHours(3), TimeZoneInfo.Utc, isConnected: false, hasLevel: true);
        Assert.False(trend.ShowsBars);
        Assert.Equal("Not connected", trend.WaitingTitle);

        trend.Update([new(start, 80, false), new(start.AddMinutes(5), 79, false), new(start.AddHours(3), 78, false)], start.AddHours(3), TimeZoneInfo.Utc, isConnected: true, hasLevel: true);
        Assert.True(trend.ShowsBars);
    }

    [AvaloniaFact]
    public async Task BatteryCard_ShowsWordsFirst_AndNoLoneBar()
    {
        var (window, vm) = await ShowAsync();
        Select(vm, "Buds Pro");
        Pump();

        Assert.True(vm.SelectedDevice!.Trend.HasLevels);
        Assert.Empty(Shown<DayBars>(window));
        Assert.Contains(Shown<TextBlock>(window), t => t.Text == vm.SelectedDevice.Trend.WaitingTitle);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task Levels_AreRemembered_ForTheNextStart()
    {
        var folder = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"));
        var (window, vm) = await ShowAsync(folder: folder);
        Assert.True(vm.SelectedDevice!.Trend.HasLevels);
        await CloseAsync(window, vm);

        var kept = new BatteryHistory(Path.Combine(folder, "battery-history.json"));
        Assert.NotEmpty(kept.For("sim-buds-pro"));
        Directory.Delete(folder, recursive: true);
    }

    // Equalizer

    [AvaloniaFact]
    public async Task EqualizerTiles_DrawTheReportedGains()
    {
        var (window, vm) = await ShowAsync();
        Select(vm, "Buds Pro");
        vm.NavigateCommand.Execute(AppSection.Sound);
        Pump();

        Assert.Equal(vm.SelectedDevice!.Equalizer.Presets.Select(p => p.Gains), Shown<EqCurve>(window).Select(c => c.Gains));
        await CloseAsync(window, vm);
    }

    [Fact]
    public void APresetWithoutGains_GetsNoCurve() =>
        Assert.False(new Features.Sound.EqPresetOptionViewModel(new Core.Equalizer.EqPreset(1, "Bass boost"), _ => Task.CompletedTask).HasCurve);

    [Fact]
    public void Curve_KeepsAStrongGainInsideTheBox()
    {
        var points = EqCurve.PointsFor([0, 12, -12], new Size(100, 50));

        Assert.All(points, p => Assert.InRange(p.Y, 0, 50));
        Assert.True(points[1].Y < points[0].Y && points[0].Y < points[2].Y, "louder is higher");
    }

    // Settings

    [AvaloniaFact]
    public async Task Settings_ShowsOneGroupAtATime()
    {
        var (window, vm) = await ShowAsync();
        vm.NavigateCommand.Execute(AppSection.Settings);
        Pump();
        var titles = new Dictionary<SettingsGroup, string>
        {
            [SettingsGroup.Look] = "Look", [SettingsGroup.Battery] = "Battery alerts", [SettingsGroup.Background] = "Background",
            [SettingsGroup.Phone] = "Phone", [SettingsGroup.About] = "Samaat",
        };

        foreach (var group in Enum.GetValues<SettingsGroup>())
        {
            var key = Shown<Button>(window).Single(b => AutomationProperties.GetName(b) == $"{group} settings");
            key.Command!.Execute(key.CommandParameter);
            Pump();

            var panel = Assert.Single(Shown<Border>(window), b => b.Classes.Contains("panel"));
            Assert.Contains(titles[group], panel.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
            Assert.Contains("current", key.Classes);
        }

        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task PairAPhone_OpensThePhoneSettings()
    {
        var (window, vm) = await ShowAsync();
        if (vm.SelectedDevice!.PhoneMove is not { } move)
        {
            await CloseAsync(window, vm);
            return; // the phone handoff is off by default in this build
        }

        move.OpenSettingsCommand.Execute(null);

        Assert.True(vm.IsSettings);
        Assert.Equal(SettingsGroup.Phone, vm.Settings.Group);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task Links_InAbout_AreNotUnderlined()
    {
        var (window, vm) = await ShowAsync();
        vm.NavigateCommand.Execute(AppSection.Settings);
        vm.Settings.Group = SettingsGroup.About;
        Pump();

        var links = Shown<HyperlinkButton>(window).ToList();
        Assert.Equal(2, links.Count);
        Assert.All(links.SelectMany(l => l.GetVisualDescendants().OfType<TextBlock>()), t => Assert.True(t.TextDecorations is null or { Count: 0 }));
        await CloseAsync(window, vm);
    }

    // Empty pages and small windows

    [AvaloniaFact]
    public async Task WithNoEarbuds_ThePageSaysWhatToDo()
    {
        var (window, vm) = await ShowAsync(scenario: SimulatorScenario.Empty);

        var page = window.FindControl<Control>("EmptyState")!;
        Assert.True(page.IsVisible);
        Assert.Equal(["1", "2", "3"], page.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("stepNumber")).Select(b => ((TextBlock)b.Child!).Text));
        Assert.Contains("Open Bluetooth settings", Shown<Button>(page).Select(b => b.Content as string));
        await CloseAsync(window, vm);
    }

    [AvaloniaTheory]
    [InlineData(1180, true)]
    [InlineData(420, false)]
    public async Task Glance_DrawsTheBatteryOverTime_WhereThereIsRoom(double width, bool drawn)
    {
        // Levels from before, so there are bars to draw
        var folder = Directory.CreateTempSubdirectory("samaat-tests-").FullName;
        var earlier = new Dictionary<string, BatterySample[]> { ["sim-buds-pro"] = [new(DateTimeOffset.UtcNow.AddHours(-3), 95, false)] };
        File.WriteAllBytes(Path.Combine(folder, "battery-history.json"), JsonSerializer.SerializeToUtf8Bytes(earlier));
        var (window, vm) = await ShowAsync(width, folder: folder);
        vm.SetDashboardCommand.Execute(DashboardView.Glance);
        window.Width = width;
        Pump();

        Assert.Equal(drawn ? 1 : 0, Shown<DayBars>(window).Count()); // the other two have only just been seen
        Assert.Equal(7, Shown<BatteryRing>(window).Count()); // two pairs with a case, and a headset
        await CloseAsync(window, vm);
        Directory.Delete(folder, recursive: true);
    }
}
