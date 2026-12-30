using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Samaat.Core.Diagnostics;
using Samaat.Core.Platform;

namespace Samaat.Platform.Windows;

/// <summary>
/// "Choose your default Windows mode" (Settings › Personalization › Colors). Windows signals the change, so nothing polls. If it
/// can't be watched, the taskbar keeps the colour it had when Samaat started.
/// </summary>
public sealed class WindowsTaskbarTheme : ITaskbarTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const uint NotifyLastSet = 0x4, NotifyThreadAgnostic = 0x10000000;

    private readonly Lock _gate = new();
    private readonly AutoResetEvent _signal = new(false);
    private readonly RegistryKey? _key;
    private readonly RegisteredWaitHandle? _wait;
    private bool _disposed;

    public WindowsTaskbarTheme()
    {
        try
        {
            _key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            if (_key is not null)
            {
                Watch(_key);
                _wait = ThreadPool.RegisterWaitForSingleObject(_signal, (_, _) => OnSignal(), null, Timeout.Infinite, executeOnlyOnce: false);
            }
        }
        catch (Exception ex)
        {
            SamaatLog.Warn("Windows", "Couldn't watch the taskbar colour", ex);
        }
    }

    public event EventHandler? Changed;

    // Windows before 1903 has no such value, and its taskbar is dark.
    public bool IsLight
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
                return key?.GetValue("SystemUsesLightTheme") is int and not 0;
            }
            catch (Exception ex)
            {
                SamaatLog.Warn("Windows", "Couldn't read the taskbar colour", ex);
                return false;
            }
        }
    }

    private void OnSignal()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                Watch(_key!); // one request reports one change
            }
            catch (Exception ex)
            {
                SamaatLog.Warn("Windows", "Stopped watching the taskbar colour", ex);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Watch(RegistryKey key)
    {
        var error = RegNotifyChangeKeyValue(key.Handle, false, NotifyLastSet | NotifyThreadAgnostic, _signal.SafeWaitHandle, true);
        if (error != 0)
        {
            throw new Win32Exception(error);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        _wait?.Unregister(null);
        _key?.Dispose();
        _signal.Dispose();
    }

    [DllImport("advapi32.dll")]
    private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, [MarshalAs(UnmanagedType.Bool)] bool watchSubtree,
        uint filter, SafeWaitHandle signal, [MarshalAs(UnmanagedType.Bool)] bool asynchronous);
}
