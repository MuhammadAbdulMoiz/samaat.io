using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Features.Help;
using Samaat.App.Features.Settings;
using Samaat.App.Shared.Controls;
using Samaat.App.Shell;
using Samaat.Core.Settings;
using Samaat.UI.Controls;
using Samaat.UI.Help;

namespace Samaat.App.Tests;

/// <summary>What the app rule book asked for (docs/design/app-rules.md): shortcuts, help, the way back, one pile of messages, digits that roll.</summary>
public class AppRulesTests
{
    private static async Task<(MainWindow Window, MainWindowViewModel Vm)> ShowAsync(bool reduceMotion = true, bool refresh = true)
    {
        var store = new SettingsStore(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"), "settings.json"));
        var vm = new MainWindowViewModel(new AppOptions(Simulate: true, IncludeNonAudio: false), settings: store, motion: new FakeMotion(reduceMotion));
        var window = new MainWindow { DataContext = vm, Width = 1180, Height = 780 };
        window.Show();
        if (refresh)
        {
            await vm.RefreshDevicesAsync();
        }

        Pump();
        return (window, vm);
    }

    private static void Pump(int ticks = 4)
    {
        for (var i = 0; i < ticks; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitAsync(Func<bool> done, int milliseconds = 4000)
    {
        for (var passed = 0; passed < milliseconds && !done(); passed += 20)
        {
            await Task.Delay(20);
            Pump(1);
        }

        Assert.True(done());
    }

    private static void Press(MainWindow window, PhysicalKey key, RawInputModifiers with = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, with);
        window.KeyReleaseQwerty(key, with);
        Pump();
    }

    private static async Task CloseAsync(MainWindow window, MainWindowViewModel vm)
    {
        window.Close();
        await vm.DisposeAsync();
    }

    private static T Named<T>(Visual root, string name) where T : Control => root.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    private static string Shots(string name) => System.IO.Path.Combine(Environment.GetEnvironmentVariable("SAMAAT_SCREENSHOTS")!, name + ".png");

    private static void Save(Window window, string name)
    {
        Pump();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("SAMAAT_SCREENSHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            frame!.Save(Shots(name));
        }
    }

    [AvaloniaFact]
    public async Task Keys_MoveBetweenPagesDevicesAndNoiseModes()
    {
        var (window, vm) = await ShowAsync();
        var first = vm.SelectedDevice!;

        Press(window, PhysicalKey.Digit2, RawInputModifiers.Control);
        Assert.Equal(AppSection.Sound, vm.Section);
        Press(window, PhysicalKey.Digit5, RawInputModifiers.Control);
        Assert.Equal(AppSection.Info, vm.Section);
        Press(window, PhysicalKey.Escape);
        Assert.Equal(AppSection.Overview, vm.Section);

        Press(window, PhysicalKey.Tab, RawInputModifiers.Control);
        Assert.NotSame(first, vm.SelectedDevice);
        Press(window, PhysicalKey.Tab, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.Same(first, vm.SelectedDevice);

        var modes = first.NoiseControl.Modes;
        var other = modes.ToList().FindIndex(m => !m.IsSelected);
        Press(window, PhysicalKey.Digit1 + other, RawInputModifiers.Alt);
        await WaitAsync(() => modes[other].IsSelected);
        Press(window, PhysicalKey.N, RawInputModifiers.Control);
        await WaitAsync(() => modes[(other + 1) % modes.Count].IsSelected);

        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task ConnectKey_DisconnectsAndConnects_ButNotFromSettings()
    {
        var (window, vm) = await ShowAsync();
        var device = vm.SelectedDevice!;
        Assert.True(device.IsConnected);

        Press(window, PhysicalKey.Comma, RawInputModifiers.Control);
        Assert.Equal(AppSection.Settings, vm.Section);
        Press(window, PhysicalKey.K, RawInputModifiers.Control);
        await Task.Delay(100);
        Pump();
        Assert.True(device.IsConnected); // no device is on this page
        Press(window, PhysicalKey.Escape);

        if (device.HasPcLink)
        {
            Press(window, PhysicalKey.K, RawInputModifiers.Control);
            await WaitAsync(() => !device.IsConnected);
        }

        // With every device in view, "the" device would be a guess.
        vm.SetDashboardCommand.Execute(DashboardView.Glance);
        var modes = device.NoiseControl.Modes;
        var before = modes.ToList().FindIndex(m => m.IsSelected);
        Press(window, PhysicalKey.N, RawInputModifiers.Control);
        await Task.Delay(100);
        Pump();
        Assert.Equal(before, modes.ToList().FindIndex(m => m.IsSelected));
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task Esc_AndTheMousesBackButton_ReturnToWhereYouWere()
    {
        var (window, vm) = await ShowAsync();
        vm.NavigateCommand.Execute(AppSection.Connections);
        Press(window, PhysicalKey.F1);
        Assert.True(vm.IsHelp);
        Press(window, PhysicalKey.Comma, RawInputModifiers.Control); // Help, then Settings: back still means the device's page
        Assert.True(vm.IsSettings);
        window.MouseDown(new Point(600, 400), MouseButton.XButton1);
        window.MouseUp(new Point(600, 400), MouseButton.XButton1);
        Pump();
        Assert.Equal(AppSection.Connections, vm.Section);
        await CloseAsync(window, vm);
    }

    /// <summary>A shortcut nobody can find doesn't help: the help page lists every one the window has, and no other.</summary>
    [AvaloniaFact]
    public async Task EveryShortcut_IsOnTheHelpPage()
    {
        var (window, vm) = await ShowAsync();
        var listed = string.Join(" | ", Shortcuts.All.Select(s => s.Keys + " " + s.Does));
        foreach (var gesture in window.KeyBindings.Select(b => b.Gesture))
        {
            var key = gesture.Key switch
            {
                >= Key.D1 and <= Key.D9 => gesture.KeyModifiers switch
                {
                    KeyModifiers.Alt => "Alt+1 to Alt+4",
                    KeyModifiers.Control => "Ctrl+1 to Ctrl+5",
                    _ => "Ctrl+Shift+1 to 3",
                },
                Key.OemComma => "Ctrl+,",
                Key.Tab => "Ctrl+Tab",
                Key.Left => "Esc", // the same as Alt+Left
                _ => gesture.ToString(),
            };
            Assert.Contains(key, listed);
        }

        Assert.Equal(Shortcuts.All.Count, Shortcuts.All.Select(s => s.Keys).Distinct().Count());
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task HoldingCtrl_ShowsTheKeys_AndLettingGoHidesThem()
    {
        var (window, vm) = await ShowAsync();
        var hints = Named<KeyHints>(window, "Hints");

        window.KeyPressQwerty(PhysicalKey.ControlLeft, RawInputModifiers.Control);
        Pump();
        Assert.False(hints.IsVisible); // someone who knows the shortcut never sees them
        await WaitAsync(() => hints.IsVisible);
        Save(window, "keys");
        window.KeyReleaseQwerty(PhysicalKey.ControlLeft, RawInputModifiers.None);
        Assert.False(hints.IsVisible);

        window.KeyPressQwerty(PhysicalKey.ControlLeft, RawInputModifiers.Control);
        Press(window, PhysicalKey.Digit2, RawInputModifiers.Control);
        await Task.Delay(KeyHints.Wait + TimeSpan.FromMilliseconds(150));
        Pump();
        Assert.False(hints.IsVisible);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task Help_FindsAnswers_SaysWhenThereIsNone_AndOpensOne()
    {
        var (window, vm) = await ShowAsync();
        Press(window, PhysicalKey.F1);
        var box = Named<TextBox>(window, "SearchBox");
        Assert.True(box.IsFocused);
        Save(window, "help");

        window.KeyTextInput("battery");
        Pump();
        Assert.NotEmpty(vm.Help.Topics);
        Assert.True(vm.Help.Topics.Count < HelpTopics.For(HelpFor.Computer).Count);
        var question = window.GetVisualDescendants().OfType<ToggleButton>().First(b => b.Classes.Contains("question"));
        question.IsChecked = true;
        Pump();
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == vm.Help.Topics[0].Answer && t.IsEffectivelyVisible);
        Save(window, "help-search");

        vm.Help.Search = "zzzz qqqq \u202E 100%' OR";
        Pump();
        Assert.True(vm.Help.HasNone);
        Save(window, "help-none");

        // The digits typed in the box stay text.
        vm.Help.Search = "";
        Press(window, PhysicalKey.Escape);
        Assert.False(vm.IsHelp);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task ManyMessages_ArePiled_AndOpenIntoAList()
    {
        var (window, vm) = await ShowAsync();
        vm.Alerts.Clear(); // the simulator may have one of its own
        vm.Alerts.Insert(0, "Simulated Buds Pro: left bud at 15%");
        Pump();
        Assert.Null(vm.MoreAlertsText);
        vm.Alerts.Insert(0, "Simulated Headset disconnected");
        vm.Alerts.Insert(0, "Simulated Buds Lite: a very long name for a pair of earbuds that needs two lines to say its battery is at 5%");
        Pump();
        Assert.Equal("+2 more", vm.MoreAlertsText);
        Assert.True(vm.HasDeepPile);
        Save(window, "messages");

        vm.TogglePileCommand.Execute(null);
        Pump();
        Assert.Equal(2, vm.OlderAlerts.Count);
        Assert.Equal("Show less", vm.MoreAlertsText);
        Save(window, "messages-open");

        vm.DismissAlertCommand.Execute(vm.Alerts[^1]);
        vm.DismissAlertCommand.Execute(vm.Alerts[^1]);
        Pump();
        Assert.Single(vm.Alerts);
        Assert.False(vm.IsPileOpen);
        Assert.Null(vm.MoreAlertsText);
        await CloseAsync(window, vm);
    }

    /// <summary>Found by pressing F5 over and over: three cards with the same words.</summary>
    [AvaloniaFact]
    public async Task TheSameMessageAgain_IsStillOneMessage()
    {
        var (window, vm) = await ShowAsync();
        vm.Alerts.Clear();
        var push = typeof(MainWindowViewModel).GetMethod("PushToast", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var text in new[] { "One", "Two", "One", "One" })
        {
            push.Invoke(vm, [text]);
        }

        Assert.Equal(["One", "Two"], vm.Alerts);
        window.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        vm.TogglePileCommand.Execute(null);
        Save(window, "messages-light");
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task WhileLooking_TheShapeOfThePageShows_NotAnEmptyWindow()
    {
        var (window, vm) = await ShowAsync(refresh: false);
        await WaitAsync(() => vm.IsLooking || vm.Devices.Count > 0);
        if (vm.IsLooking)
        {
            Assert.True(Named<StackPanel>(window, "LookingState").IsEffectivelyVisible);
            Save(window, "looking");
        }

        await vm.RefreshDevicesAsync();
        Pump();
        Assert.False(vm.IsLooking);
        Assert.False(Named<StackPanel>(window, "LookingState").IsVisible);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task ChangedDigits_Roll_AndReduceMotionJustShowsThem()
    {
        foreach (var reduced in new[] { false, true })
        {
            var digits = new RollingDigits { Text = "82%", FontSize = 40 };
            var window = new Window { Content = digits, Width = 200, Height = 100 };
            window.Classes.Add(reduced ? "reduce-motion" : "motion");
            window.Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude((Uri?)null) { Source = new Uri("avares://Samaat.UI/Styles/Motion.axaml") });
            window.Show();
            Pump();
            digits.Text = "81%";
            Pump(1);
            Assert.Equal(!reduced, digits.IsRolling);
            await WaitAsync(() => !digits.IsRolling);
            Assert.Equal("81%", digits.Text); // a screen reader never meets half a number
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task AnotherTheme_SpreadsFromItsButton_AndLeavesNothingBehind()
    {
        var (window, vm) = await ShowAsync(reduceMotion: false);
        vm.NavigateCommand.Execute(AppSection.Settings);
        await Task.Delay(400);
        Pump();
        var light = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Light"));
        var at = light.TranslatePoint(new Point(light.Bounds.Width / 2, light.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(ThemeChoice.Light, vm.Settings.Theme);
        var layer = OverlayLayer.GetOverlayLayer(window)!;
        if (layer.Children.OfType<Reveal>().Any())
        {
            await Task.Delay(140);
            Save(window, "theme-spreading");
        }

        await WaitAsync(() => !layer.Children.OfType<Reveal>().Any());
        vm.Settings.Theme = ThemeChoice.Dark;
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task About_NamesWhoseWorkIsInside_AndTheLicencesTravelWithTheApp()
    {
        var (window, vm) = await ShowAsync();
        vm.NavigateCommand.Execute(AppSection.Settings);
        vm.Settings.ShowGroupCommand.Execute(SettingsGroup.About);
        Pump();
        Named<ToggleButton>(window, "CreditsToggle").IsChecked = true;
        Pump();
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Avalonia" && t.IsEffectivelyVisible);
        Named<ToggleButton>(window, "CreditsToggle").BringIntoView();
        Save(window, "credits");

        foreach (var (file, says) in new[] { ("LICENSE.txt", "GNU GENERAL PUBLIC LICENSE"), ("THIRD_PARTY_NOTICES.md", "HarfBuzz") })
        {
            using var reader = new StreamReader(AssetLoader.Open(new Uri($"avares://Samaat.UI/Legal/{file}")));
            Assert.Contains(says, await reader.ReadToEndAsync());
        }

        Assert.True(File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "licences", "THIRD_PARTY_NOTICES.md")));
        await CloseAsync(window, vm);
    }

    /// <summary>What went wrong is said in plain words; codes and type names belong in the log (rule S29).</summary>
    [Fact]
    public void ErrorsOnScreen_NeverCarryWhatTheSystemCallsThem()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(System.IO.Path.Combine(root, "Samaat.slnx")))
        {
            root = System.IO.Path.GetDirectoryName(root)!;
        }

        var shown = new Regex("""(StatusText|Status|ErrorText|LastError|ListenError|Note|Message|Problem)\s*=[^;\n]*\b(e|ex|error|exception|Error)\.(Message|ToString)""");
        var found = new[] { "Samaat.App", "Samaat.Handoff" }
            .SelectMany(p => Directory.EnumerateFiles(System.IO.Path.Combine(root, "src", p), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains("/obj/") && !f.Contains("\\obj\\"))
            .SelectMany(f => File.ReadLines(f).Where(l => shown.IsMatch(l)).Select(l => $"{System.IO.Path.GetFileName(f)}: {l.Trim()}"))
            .ToList();
        Assert.Empty(found);
    }
}
