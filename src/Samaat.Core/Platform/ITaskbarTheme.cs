namespace Samaat.Core.Platform;

/// <summary>Whether the taskbar is light, so a tray icon can take its text colour. Separate from the theme apps use.</summary>
public interface ITaskbarTheme : IDisposable
{
    bool IsLight { get; }

    /// <summary>Raised on any thread when the taskbar may have changed colour.</summary>
    event EventHandler? Changed;
}

public sealed class DarkTaskbar : ITaskbarTheme
{
    public bool IsLight => false;

    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public void Dispose()
    {
    }
}
