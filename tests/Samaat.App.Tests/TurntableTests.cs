using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Samaat.App.Features.Overview;
using Samaat.App.Shell;
using Samaat.Core.Settings;
using Samaat.UI.Controls;

namespace Samaat.App.Tests;

/// <summary>The model on Overview can be turned: with the mouse, the keyboard and the button, and calmly.</summary>
public sealed class TurntableTests : IAsyncLifetime
{
    private const string Paradox = "audionic.paradox-e";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"));
    private MainWindow _window = null!;
    private MainWindowViewModel _vm = null!;

    private Turntable Table => _window.GetVisualDescendants().OfType<Turntable>().Single(t => t.IsEffectivelyVisible);

    private IEnumerable<StandingImage> Pieces => Table.GetVisualDescendants().OfType<StandingImage>().Where(p => p.IsEffectivelyVisible);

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

    private async Task ShowAsync(string look, bool reduceMotion = false, string device = "Simulated Buds Pro")
    {
        _vm = new MainWindowViewModel(new AppOptions(Simulate: true, IncludeNonAudio: false),
            settings: new SettingsStore(Path.Combine(_dir, "settings.json")), motion: new FakeMotion(reduceMotion));
        _window = new MainWindow { DataContext = _vm, Width = 1180, Height = 780 };
        _window.Show();
        await _vm.RefreshDevicesAsync();
        await UntilAsync(() => _vm.Devices.Any(d => d.Name == device));
        _vm.SelectDeviceCommand.Execute(_vm.Devices.Single(d => d.Name == device));
        await PickAsync(look);
    }

    private async Task PickAsync(string look)
    {
        _vm.SelectedDevice!.ChangeLookCommand.Execute(look);
        await UntilAsync(() => Pieces.Any() && Pieces.All(p => p.IsSolid), 20_000);
        await RestAsync();
    }

    private static void Tick()
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task UntilAsync(Func<bool> done, int milliseconds = 8000)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(clock.ElapsedMilliseconds < milliseconds, "It never got there");
            Tick();
            await Task.Delay(5);
        }
    }

    /// <summary>Until nothing turns, and the last drawing has had time to arrive.</summary>
    private async Task RestAsync()
    {
        await UntilAsync(() => !Table.IsMoving);
        for (var i = 0; i < 40; i++)
        {
            Tick();
            await Task.Delay(10);
        }
    }

    private Point Middle => Table.TranslatePoint(new Point(Table.Bounds.Width / 2, Table.Bounds.Height * 0.4), _window)!.Value;

    private void Press(Key key, PhysicalKey physical) => _window.KeyPress(key, RawInputModifiers.None, physical, null);

    private async Task DragAsync(double pixels, int milliseconds, bool rest = false)
    {
        var from = Middle;
        _window.MouseDown(from, MouseButton.Left);
        const int steps = 8;
        for (var i = 1; i <= steps; i++)
        {
            await Task.Delay(milliseconds / steps);
            _window.MouseMove(from + new Point(pixels * i / steps, 0));
            if (i < steps)
            {
                Tick(); // not after the last one: on a slow computer a drawing takes so long that the hand seems to rest
            }
        }

        if (rest)
        {
            await Task.Delay(120);
        }

        _window.MouseUp(from + new Point(pixels, 0), MouseButton.Left);
    }

    /// <summary>How wide one unit of the stage is in the window: the stage is scaled to fit.</summary>
    private double Scale => Table.TranslatePoint(new Point(1, 0), _window)!.Value.X - Table.TranslatePoint(new Point(0, 0), _window)!.Value.X;

    [AvaloniaFact]
    public async Task ADrag_TurnsItWithTheHand_AndItStaysOrGoesBackToTheFront()
    {
        await ShowAsync(Paradox);
        Assert.Equal((3, 0), (Pieces.Count(), Table.Angle));

        await DragAsync(82 * Scale, 300, rest: true); // half a piece's width is a quarter turn, less what tells a drag from a press
        Assert.InRange(Table.Angle, 70, 95);
        await RestAsync();
        Assert.InRange(Table.Angle, 70, 95); // a hand that rested doesn't throw it

        await DragAsync(-68 * Scale, 300, rest: true);
        Assert.NotEqual(0, Table.Angle);
        await RestAsync();
        Assert.Equal(0, Table.Angle); // close enough: it settles facing the front
    }

    /// <summary>
    /// Every model someone only passed used to be built to the end, and the one they stopped at waited for all of them: many
    /// seconds with the old picture's drawing missing, and a busy computer.
    /// </summary>
    [AvaloniaFact]
    public async Task LookingThroughModels_BuildsOnlyTheOneThatStays()
    {
        await ShowAsync(Paradox);
        var passed = new List<Samaat.UI.Solids.SolidPiece>();
        foreach (var look in new[] { "sony.wf-1000xm5", "nothing.cmf-buds-pro-2" })
        {
            _vm.SelectedDevice!.ChangeLookCommand.Execute(look);
            Tick();
            passed.AddRange(Pieces.Select(p => p.Solid!).Where(p => !p.IsReady)); // another test may have built one before
        }

        Assert.NotEmpty(passed);
        await PickAsync("bose.qc-headphones");
        await Task.Delay(4000); // longer than building both of them takes
        Assert.Equal("qc-headphones", Path.GetFileNameWithoutExtension(Pieces.Single().Solid!.File));
        Assert.DoesNotContain(passed, p => p.IsReady);

        // One that was given up is built from the start when it's asked for again
        await PickAsync("sony.wf-1000xm5");
        Assert.All(Pieces, p => Assert.True(p.Solid!.IsReady));
    }

    [AvaloniaFact]
    public async Task LetGoWhileMoving_ItGlidesOn_AndComesToRest_AndCanBeCaught()
    {
        await ShowAsync(Paradox);
        await DragAsync(82 * Scale, 80);
        var let = Table.Angle;
        Assert.True(Table.IsMoving);
        await UntilAsync(() => Table.Angle > let + 10);

        _window.MouseDown(Middle, MouseButton.Left); // caught
        _window.MouseUp(Middle, MouseButton.Left);
        Assert.False(Table.IsMoving);
        var caught = Table.Angle;
        await RestAsync();
        Assert.Equal(caught, Table.Angle);
    }

    [AvaloniaFact]
    public async Task TheKeyboard_TurnsItInSteps_AndHomeBringsTheFrontBack()
    {
        await ShowAsync(Paradox);
        Assert.True(Table.Focusable);
        Assert.StartsWith("Turn ", AutomationProperties.GetName(Table), StringComparison.Ordinal);
        Table.Focus(NavigationMethod.Tab);

        Press(Key.Right, PhysicalKey.ArrowRight);
        Press(Key.Right, PhysicalKey.ArrowRight); // before the first has arrived
        Assert.True(Table.IsMoving);
        await RestAsync();
        Assert.Equal(60, Table.Angle, 1);

        Press(Key.Left, PhysicalKey.ArrowLeft);
        await RestAsync();
        Assert.Equal(30, Table.Angle, 1);

        Press(Key.Home, PhysicalKey.Home);
        await RestAsync();
        Assert.Equal(0, Table.Angle);
    }

    [AvaloniaFact]
    public async Task TurnAround_TurnsOnce_AndAnotherPressEndsItAtTheFront()
    {
        await ShowAsync(Paradox);
        var button = _window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "TurnButton" && b.IsEffectivelyVisible);
        void Click() => button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        Click();
        await UntilAsync(() => Table.Angle > 180);
        Click();
        await RestAsync();

        Assert.Equal(0, Table.Angle);
    }

    [AvaloniaFact]
    public async Task ReduceMotion_ItFollowsTheHandAndTheKeys_ButNothingMovesByItself()
    {
        await ShowAsync(Paradox, reduceMotion: true);

        await DragAsync(82 * Scale, 80); // thrown
        Assert.False(Table.IsMoving);
        Assert.InRange(Table.Angle, 70, 95);

        Press(Key.Home, PhysicalKey.Home);
        Assert.Equal((0, false), (Table.Angle, Table.IsMoving));
        Table.TurnAround(); // the button shows the next side
        Assert.Equal((45, false), (Table.Angle, Table.IsMoving));
    }

    [AvaloniaFact]
    public async Task Connecting_SwingsItRoundToTheFront()
    {
        await ShowAsync(Paradox);
        var simulated = (Samaat.Simulator.SimulatedEarbudDevice)_vm.SelectedDevice!.Device;
        simulated.SetConnected(false);
        Tick();
        simulated.SetConnected(true);
        await UntilAsync(() => Table.IsMoving);
        Assert.True(Table.Angle < 0);

        await RestAsync();
        Assert.Equal(0, Table.Angle);
    }

    /// <summary>An unknown pair, or a photo of one's own, has no model in 3D: nothing offers to turn it.</summary>
    [AvaloniaFact]
    public async Task WithoutAModel_ItIsAnOrdinaryPicture()
    {
        await ShowAsync(Paradox);
        _vm.SelectedDevice!.ChangeLookCommand.Execute("unknown.pieces");
        await UntilAsync(() => !Table.CanTurn);

        Assert.False(Table.Focusable);
        Assert.DoesNotContain(_window.GetVisualDescendants().OfType<Button>(), b => b.Name == "TurnButton" && b.IsEffectivelyVisible);
        Table.TurnAround();
        Assert.False(Table.IsMoving);
    }

    /// <summary>Turned or not, the figures stand where they stood, and the pages around it don't move.</summary>
    [AvaloniaFact]
    public async Task TheBatteryFigures_StayInPlace_AndAnotherColourStartsAtTheFront()
    {
        await ShowAsync("oneplus.buds-pro-4", reduceMotion: true);
        List<Rect> Figures() => [.. Table.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 3 })
            .Select(t => new Rect(t.TranslatePoint(default, _window)!.Value, t.Bounds.Size))];
        var before = Figures();
        Assert.True(before.Count >= 3);

        Press(Key.Right, PhysicalKey.ArrowRight);
        Table.TurnAround();
        await RestAsync();
        Assert.Equal(before, Figures());

        await PickAsync("oneplus.buds-pro-4#polar-white");
        Assert.Equal(0, Table.Angle);
    }
}
