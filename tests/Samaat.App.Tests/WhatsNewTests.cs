using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Features.Help;
using Samaat.App.Features.Settings;
using Samaat.App.Shell;
using Samaat.Core.Settings;
using Samaat.UI.Help;

namespace Samaat.App.Tests;

/// <summary>What's new opens once after an update, never on a new install, and can be opened again.</summary>
public sealed class WhatsNewTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    /// <summary>The Store text is copied from the top entry, so it has to be there and fit the Store's field.</summary>
    [Fact]
    public void TheNewestNotes_AreForThisVersion_AndFitTheStore()
    {
        Assert.Equal(SettingsViewModel.AppVersion, ReleaseNotes.All[0].Version);
        Assert.InRange(string.Join("\r\n", ReleaseNotes.All[0].Notes.Select(n => "- " + n)).Length, 1, 1500);
        Assert.Equal(ReleaseNotes.All.OrderByDescending(r => Version.Parse(r.Version)), ReleaseNotes.All);
    }

    [AvaloniaFact]
    public async Task NewInstall_ShowsNothing_NotEvenOnTheNextStart()
    {
        Assert.False(await OpensByItselfAsync());
        Assert.Equal(SettingsViewModel.AppVersion, new SettingsStore(SettingsPath).Load().SeenVersion);
        Assert.False(await OpensByItselfAsync());
    }

    [AvaloniaTheory]
    [InlineData("""{ "version": 2, "theme": "light" }""", true)] // 1.1.0 wrote no seenVersion
    [InlineData("""{ "version": 2, "theme": "light", "seenVersion": "1.1.9" }""", true)]
    [InlineData("""{ "version": 2, "theme": "light", "seenVersion": "nonsense" }""", true)]
    [InlineData("""{ "version": 2, "theme": "light", "seenVersion": "99.0.0" }""", false)] // an older Samaat was put back
    public async Task Update_ShowsItOnce_AndKeepsTheSettings(string saved, bool shows)
    {
        Write(saved);
        Assert.Equal(shows, await OpensByItselfAsync());
        Assert.False(await OpensByItselfAsync());
        var settings = new SettingsStore(SettingsPath).Load();
        Assert.Equal(ThemeChoice.Light, settings.Theme);
        Assert.Equal(shows ? SettingsViewModel.AppVersion : "99.0.0", settings.SeenVersion);
    }

    [AvaloniaFact]
    public async Task UnreadableSettings_AreNotReplaced_AndTheMessageStays()
    {
        Write("""{ "version": 2, "theme": "light" }""");
        using (new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await using var vm = Create();
            vm.NoteVersion();
            vm.OnWindowOpened();
            Assert.False(vm.IsWhatsNew);
            Assert.True(vm.Settings.HasError);
        }

        Assert.Equal(ThemeChoice.Light, new SettingsStore(SettingsPath).Load().Theme);
    }

    [AvaloniaFact]
    public async Task APageJustAskedFor_Stays_AndTheNewsWaits()
    {
        Write("{}");
        await using var vm = Create();
        vm.NoteVersion();
        vm.Section = AppSection.Settings; // the tray's "Pair a phone"
        vm.OnWindowOpened();
        Assert.True(vm.IsSettings);

        vm.GoBackCommand.Execute(null);
        vm.OnWindowOpened();
        Assert.True(vm.IsWhatsNew);

        vm.GoBackCommand.Execute(null);
        vm.OnWindowOpened();
        Assert.True(vm.IsOverview);
    }

    [AvaloniaFact]
    public async Task ReadByHandFirst_ItDoesNotOpenAgain()
    {
        Write("{}");
        await using var vm = Create();
        vm.NoteVersion();
        vm.NavigateCommand.Execute(AppSection.WhatsNew);
        vm.GoBackCommand.Execute(null);
        vm.OnWindowOpened();
        Assert.True(vm.IsOverview);
    }

    [AvaloniaFact]
    public async Task ShowsAlone_InEveryLayoutAndTheme_AndTheKeyboardClosesIt()
    {
        Write("{}");
        var vm = Create();
        var window = new MainWindow { DataContext = vm };
        vm.NoteVersion();
        window.Opened += (_, _) => vm.OnWindowOpened();
        window.Show();
        Settle();
        Assert.True(vm.IsWhatsNew);
        await vm.RefreshDevicesAsync();
        Settle();
        Assert.NotNull(vm.SelectedDevice);
        Assert.True(vm.IsWhatsNew); // finding the earbuds doesn't take the page away
        Assert.True(Done(window).IsFocused);

        foreach (var layout in Enum.GetValues<DashboardView>())
        {
            foreach (var theme in new[] { ThemeChoice.Dark, ThemeChoice.Light })
            {
                vm.Settings.Theme = theme;
                vm.SetDashboardCommand.Execute(layout);
                Settle();
                vm.NavigateCommand.Execute(AppSection.WhatsNew);
                window.Width = layout == DashboardView.Glance ? MainWindow.GlanceMinWidth : MainWindow.StandardMinWidth;
                window.Height = 520;
                Settle();
                Assert.False(vm.ShowStudio || vm.ShowFocus || vm.ShowGlance || vm.ShowFilterEmpty || vm.ShowEmptyState || vm.ShowLooking);
                Assert.True(Done(window).IsFocused);
                var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "Workspace");
                Assert.Equal(0, scroll.Offset.Y);
                Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5);
                foreach (var note in ReleaseNotes.All[0].Notes)
                {
                    Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == note && t.IsEffectivelyVisible);
                }

                Save(window, $"whatsnew-{layout}-{theme}".ToLowerInvariant());
                window.KeyPressQwerty(theme == ThemeChoice.Dark ? PhysicalKey.Enter : PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(theme == ThemeChoice.Dark ? PhysicalKey.Enter : PhysicalKey.Escape, RawInputModifiers.None);
                Settle();
                Assert.False(vm.IsWhatsNew);
            }
        }

        window.Close();
        await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task HelpAndAbout_BothOpenItAgain()
    {
        var vm = Create();
        var window = new MainWindow { DataContext = vm, Width = 1180, Height = 780 };
        window.Show();
        await vm.RefreshDevicesAsync();
        foreach (var from in new[] { AppSection.Help, AppSection.Settings })
        {
            vm.Settings.Group = SettingsGroup.About;
            vm.NavigateCommand.Execute(from);
            Settle();
            Save(window, $"whatsnew-from-{from}".ToLowerInvariant());
            var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "What's new" && b.IsEffectivelyVisible);
            button.Command!.Execute(button.CommandParameter);
            Settle();
            Assert.True(vm.IsWhatsNew);
        }

        window.Close();
        await vm.DisposeAsync();
    }

    /// <summary>The Store build has no phone link yet: its help must not explain how to pair one.</summary>
    [Fact]
    public void WithoutThePhoneLink_HelpSaysItIsComing()
    {
        var with = HelpTopics.For(HelpFor.Computer);
        var without = HelpTopics.For(HelpFor.Computer, phoneLink: false);
        Assert.Equal(with.Select(t => t.Question), without.Select(t => t.Question));
        Assert.Contains(with, t => t.Answer.Contains("Pair a phone", StringComparison.Ordinal));
        Assert.DoesNotContain(without, t => t.Answer.Contains("Pair a phone", StringComparison.Ordinal) || t.Answer.Contains("Computer tab", StringComparison.Ordinal));
        Assert.Contains(HelpTopics.Search(without, "phone"), t => t.Answer.StartsWith("That's coming soon", StringComparison.Ordinal));
        Assert.Contains(new HelpViewModel(HelpFor.Computer, phoneLink: false).Topics, t => t.Answer.StartsWith("That's coming soon", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public async Task LookingForEarbuds_NeverCoversHelpOrSettings()
    {
        await using var vm = Create();
        await Task.Delay(MainWindowViewModel.QuietStart + TimeSpan.FromMilliseconds(300));
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.ShowLooking);
        vm.NavigateCommand.Execute(AppSection.Help);
        Assert.False(vm.ShowLooking);
    }

    private void Write(string json)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(SettingsPath, json);
    }

    private MainWindowViewModel Create() =>
        new(new AppOptions(Simulate: true, IncludeNonAudio: false, PhoneHandoff: false), settings: new SettingsStore(SettingsPath));

    private async Task<bool> OpensByItselfAsync()
    {
        await using var vm = Create();
        vm.NoteVersion();
        vm.OnWindowOpened();
        return vm.IsWhatsNew;
    }

    private static Button Done(Window window) => window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DoneButton");

    private static void Settle()
    {
        for (var i = 0; i < 60; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        if (Environment.GetEnvironmentVariable("SAMAAT_SCREENSHOTS") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            frame!.Save(Path.Combine(directory, name + ".png"));
        }
    }
}
