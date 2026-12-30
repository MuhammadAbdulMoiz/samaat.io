using Avalonia;
using Avalonia.Headless;

// One test at a time: Avalonia's dispatcher is one per process and is set up anew for each UI test. A plain test running
// beside one could touch it in between, and a UI test that had nothing to do with it failed, now and then.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
[assembly: Avalonia.Headless.AvaloniaTestApplication(typeof(Samaat.App.Tests.TestAppBuilder))]

namespace Samaat.App.Tests;

public static class TestAppBuilder
{
    // Real Skia rendering (not headless drawing) so tests can capture screenshots.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
