using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Shell;
using Samaat.Core.NoiseControl;
using Samaat.Core.Settings;
using Samaat.UI.Controls;

namespace Samaat.App.Tests;

/// <summary>The movement in the desktop app: it ends where it should, it obeys "Reduce motion", and it gets out of the way.</summary>
public class MotionTests
{
    private static async Task<(MainWindow Window, MainWindowViewModel Vm)> ShowAsync(bool reduceMotion, double width = 1180, double height = 780)
    {
        var store = new SettingsStore(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"), "settings.json"));
        var vm = new MainWindowViewModel(new AppOptions(Simulate: true, IncludeNonAudio: false), settings: store, motion: new FakeMotion(reduceMotion));
        var window = new MainWindow { DataContext = vm, Width = width, Height = height };
        window.Show();
        await vm.RefreshDevicesAsync();
        Pump();
        return (window, vm);
    }

    private static void Pump(int ticks = 3)
    {
        for (var i = 0; i < ticks; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Animations run on the real clock, so let them finish.</summary>
    private static async Task FinishAsync(int milliseconds = 700)
    {
        for (var passed = 0; passed < milliseconds; passed += 50)
        {
            await Task.Delay(50);
            Pump(2);
        }
    }

    private static async Task CloseAsync(Window window, MainWindowViewModel vm)
    {
        window.Close();
        await vm.DisposeAsync();
    }

    private static IEnumerable<T> All<T>(Visual root) => root.GetVisualDescendants().OfType<T>();

    private static List<Control> Panels(Visual window) =>
        All<StackPanel>(window).First(p => p.Classes.Contains("stagger") && p.IsEffectivelyVisible).Children.Where(c => c.IsVisible).ToList();

    [AvaloniaFact]
    public async Task OpeningAPage_BringsItsPanelsIn_AndLeavesNothingBehind()
    {
        var (window, vm) = await ShowAsync(reduceMotion: false);
        await FinishAsync();

        vm.NavigateCommand.Execute(AppSection.Connections);
        Pump(1);

        Assert.Contains(Panels(window), p => p.Opacity < 1);
        await FinishAsync();
        Assert.All(Panels(window), p =>
        {
            Assert.Equal(1, p.Opacity);
            Assert.Null(p.RenderTransform);
        });
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task ReduceMotion_ShowsAPageAtOnce_WithNoTransitionAnywhere()
    {
        var (window, vm) = await ShowAsync(reduceMotion: true);

        vm.NavigateCommand.Execute(AppSection.Connections);
        Pump(1);

        Assert.DoesNotContain("motion", window.Classes);
        Assert.All(Panels(window), p => Assert.Equal(1, p.Opacity));
        Assert.All(All<LitStage>(window), w => Assert.Equal(0, w.Pulse));
        // Press feedback keeps its transition object but has nothing to move to (Gauges.axaml); everything else has none.
        Assert.All(All<Visual>(window).Where(v => v is LitStage or MoveTrack or Ellipse { Name: "Knob" } or Border { Name: "Track" }),
            v => Assert.True(v.Transitions is null or { Count: 0 }, $"{v.GetType().Name} still glides"));
        await CloseAsync(window, vm);
    }

    /// <summary>
    /// A transform keyframe makes Avalonia put a transform on every control its selector could match, which silently
    /// overrides press feedback and the switch knob. Movement goes through <see cref="Motion"/> so that can't happen.
    /// </summary>
    [AvaloniaFact]
    public async Task PressFeedback_SurvivesTheOtherAnimations()
    {
        var (window, vm) = await ShowAsync(reduceMotion: false);
        await FinishAsync(300);
        Assert.DoesNotContain(All<Button>(window), v => v.RenderTransform is TransformGroup);

        var button = All<Button>(window).First(b => b.Classes.Contains("icon") && b.IsEffectivelyVisible && b.IsEffectivelyEnabled);
        window.MouseDown(button.TranslatePoint(new Point(16, 16), window)!.Value, MouseButton.Left);
        await FinishAsync(300);

        Assert.Equal(0.97, button.RenderTransform!.Value.M11, 0.001);
        await CloseAsync(window, vm);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SwitchKnob_EndsOnTheSideThatMatches(bool reduceMotion)
    {
        var (window, vm) = await ShowAsync(reduceMotion);
        vm.NavigateCommand.Execute(AppSection.Settings);
        await FinishAsync();

        var switches = All<ToggleSwitch>(window).Where(s => s.IsEffectivelyVisible).ToList();
        Assert.NotEmpty(switches);
        foreach (var toggle in switches)
        {
            var knob = All<Ellipse>(toggle).Single(e => e.Name == "Knob");
            var track = All<Border>(toggle).Single(b => b.Name == "Track");
            var centre = knob.TranslatePoint(new Point(6, 6), track)!.Value.X;
            Assert.Equal(toggle.IsChecked == true, centre > track.Bounds.Width / 2);
        }

        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task RefreshIcon_TurnsOnlyWhileItIsAsking()
    {
        var button = new Button { Content = new PathIcon { Classes = { "turns" }, Width = 16, Height = 16 } };
        var window = new Window { Content = button, Classes = { "motion" } };
        window.Show();
        await FinishAsync(200);
        var icon = All<PathIcon>(window).Single();
        Assert.Equal(0, Motion.GetTurn(icon));

        button.Classes.Add("working");
        await FinishAsync(200);
        Assert.NotEqual(0, Motion.GetTurn(icon));

        button.Classes.Remove("working");
        await FinishAsync(100);
        Assert.Null(icon.RenderTransform);
        window.Close();
    }

    // The scroll viewer is shared by every page: opening Diagnostics used to start halfway down if Sound was scrolled.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Connecting_BringsTheBudsOutOfTheirCase_AndIntoTheirRings(bool reduceMotion)
    {
        var (window, vm) = await ShowAsync(reduceMotion);
        var buds = vm.Devices[0];
        var simulated = (Samaat.Simulator.SimulatedEarbudDevice)buds.Device;
        buds.ChangeLookCommand.Execute("audionic.paradox-e");
        simulated.SetConnected(false);
        await FinishAsync(200);
        List<StandingImage> Pieces() => All<ItemsControl>(window).First(i => i.Name == "HeroPieces" && i.IsEffectivelyVisible).GetVisualDescendants().OfType<StandingImage>().ToList();
        Assert.Equal(3, Pieces().Count);

        // Every place they pass, not where they are after a moment: animations run on the real clock, and a busy computer may be late to look
        var (faint, slides) = (1.0, new double[3]);
        foreach (var (piece, i) in Pieces().Select((p, i) => (p, i)))
        {
            piece.PropertyChanged += (_, e) =>
            {
                faint = Math.Min(faint, piece.Opacity);
                slides[i] = Math.Abs(Motion.GetSlide(piece)) > Math.Abs(slides[i]) ? Motion.GetSlide(piece) : slides[i];
            };
        }

        simulated.SetConnected(true);
        Pump();
        Assert.Equal(!reduceMotion, faint < 0.5 && slides[0] > 100 && slides[2] < -100);
        Assert.Equal(0, slides[1]); // the case stays where it is

        await FinishAsync(1100);
        Assert.All(Pieces(), p =>
        {
            Assert.Equal(1, p.Opacity);
            Assert.Null(p.RenderTransform);
        });
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task EveryPageStartsAtItsTop()
    {
        var (window, vm) = await ShowAsync(reduceMotion: true, height: 520);
        var workspace = window.FindControl<ScrollViewer>("Workspace")!;
        void ScrollDown()
        {
            workspace.Offset = new Vector(0, 200);
            Pump();
            Assert.True(workspace.Offset.Y > 50, "the page is too short to test scrolling");
        }

        vm.NavigateCommand.Execute(AppSection.Sound);
        Pump();
        ScrollDown();
        vm.NavigateCommand.Execute(AppSection.Connections);
        Pump();
        Assert.Equal(0, workspace.Offset.Y);

        ScrollDown();
        vm.SelectDeviceCommand.Execute(vm.Devices.First(d => d != vm.SelectedDevice));
        Pump();
        Assert.Equal(0, workspace.Offset.Y);
        await CloseAsync(window, vm);
    }

    [AvaloniaFact]
    public async Task Rings_FollowTheNoiseMode()
    {
        var (window, vm) = await ShowAsync(reduceMotion: true);
        var noise = vm.SelectedDevice!.NoiseControl;
        var waves = All<LitStage>(window).First(w => w is { IsEffectivelyVisible: true, Anchor: not null });

        foreach (var mode in new[] { NoiseMode.NoiseCancelling, NoiseMode.Transparency })
        {
            noise.Modes.Single(m => m.Mode == mode).SelectCommand.Execute(null);
            await noise.PendingCommand;
            Pump();
            Assert.Equal(NoiseControlPresentation.OutsideSound(mode), waves.Reach);
        }

        await CloseAsync(window, vm);
    }

    [Fact]
    public void Rings_HoldSoundBackBeyondTheReach()
    {
        for (var ring = 1; ring <= 8; ring++)
        {
            Assert.True(LitStage.RingStrength(ring, 8, 0.25) <= LitStage.RingStrength(ring, 8, 1));
            Assert.True(LitStage.RingStrength(ring, 8, 0) > 0, "a hushed ring still shows");
        }

        // The innermost rings are the wearer's own sound: noise cancelling leaves them alone.
        Assert.Equal(LitStage.RingStrength(1, 8, 1), LitStage.RingStrength(1, 8, 0.25), 6);
        Assert.True(LitStage.RingStrength(5, 8, 0.25) < LitStage.RingStrength(5, 8, 1));
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(0.5)]
    [InlineData(1)]
    public void MoveTrack_PutsTheEarbudsWhereTheyAre(double position)
    {
        var buds = new Border { Width = 40, Height = 20 };
        var window = new Window { Content = new MoveTrack { Child = buds, Position = position, Width = 240, Height = 40 }, Width = 300, Height = 100 };
        window.Show();
        Pump();

        Assert.Equal(200 * position, buds.Bounds.X, 0.5);
        window.Close();
    }

    /// <summary>Each piece draws with real tokens in both themes, and mirrored buds really mirror.</summary>
    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void BudArt_DrawsEachPiece(string theme)
    {
        var pieces = Enum.GetValues<BudPiece>().Select(p => new BudArt { Piece = p, Height = 72 }).ToList();
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        row.Children.AddRange(pieces);
        var window = new Window { Content = row, Width = 300, Height = 100, RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light };
        window.Show();
        Pump();

        Assert.Equal(pieces[0].Bounds.Width, pieces[1].Bounds.Width);
        Assert.True(pieces[2].Bounds.Width > pieces[2].Bounds.Height, "a case is wider than it is tall");
        foreach (var piece in pieces)
        {
            Assert.All(new[] { piece.Fill, piece.Face, piece.Tip, piece.Detail, piece.Edge }, Assert.NotNull);
            var (left, right) = Ink(piece);
            Assert.True(left + right > 500, $"{piece.Piece} drew almost nothing");
            switch (piece.Piece)
            {
                case BudPiece.LeftBud:
                    Assert.True(right > left);
                    break;
                case BudPiece.RightBud:
                    Assert.True(left > right);
                    break;
            }
        }

        window.Close();
    }

    /// <summary>Drawn pixels in the left and right halves.</summary>
    private static (int Left, int Right) Ink(Control control)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(control.Bounds.Width), (int)Math.Ceiling(control.Bounds.Height)));
        using (var context = bitmap.CreateDrawingContext())
        {
            control.Render(context);
        }

        var (width, height) = (bitmap.PixelSize.Width, bitmap.PixelSize.Height);
        var pixels = new byte[width * height * 4];
        var pinned = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(bitmap.PixelSize), pinned.AddrOfPinnedObject(), pixels.Length, width * 4);
        }
        finally
        {
            pinned.Free();
        }

        var (left, right) = (0, 0);
        for (var i = 0; i < width * height; i++)
        {
            if (pixels[(i * 4) + 3] > 40)
            {
                _ = i % width < width / 2 ? left++ : right++;
            }
        }

        return (left, right);
    }
}
