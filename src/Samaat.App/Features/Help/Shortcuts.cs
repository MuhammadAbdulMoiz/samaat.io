namespace Samaat.App.Features.Help;

public sealed record Shortcut(string Keys, string Does);

/// <summary>Every keyboard shortcut, for the help page. MainWindow.axaml binds them; a test keeps the two in step.</summary>
public static class Shortcuts
{
    public static IReadOnlyList<Shortcut> All { get; } =
    [
        new("Alt+1 to Alt+4", "Choose a noise mode"),
        new("Ctrl+N", "Next noise mode"),
        new("Ctrl+K", "Connect or disconnect the earbuds"),
        new("Ctrl+Tab", "Next device; with Shift, the one before"),
        new("F5", "Look for devices and read the battery again"),
        new("Ctrl+1 to Ctrl+5", "Overview, Sound, Links, Details, Diagnostics"),
        new("Ctrl+Shift+1 to 3", "Studio, Focus or Glance layout"),
        new("Ctrl+,", "Settings"),
        new("F1", "Help"),
        new("Esc", "Back to where you were"),
    ];
}
