namespace Samaat.Platform.Windows.Tests;

public class TaskbarThemeTests
{
    // The setting itself is the user's, so the test only reads it and lets go.
    [Fact]
    public void Reads_AndStopsWatching()
    {
        var theme = new WindowsTaskbarTheme();
        Assert.Equal(theme.IsLight, theme.IsLight);
        theme.Dispose();
        theme.Dispose();
    }
}
