using System.Runtime.InteropServices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Settings;

namespace Samaat.Core.Tests;

public class PlainReasonTests
{
    [Fact]
    public void SystemWords_StayOffTheScreen()
    {
        Assert.Equal("Couldn't save: access was refused.", PlainReason.Say("Couldn't save", new UnauthorizedAccessException("Access to the path 'C:\\Users\\x' is denied.")));
        Assert.Equal("Couldn't save.", PlainReason.Say("Couldn't save", new COMException("Element not found. (0x80070490)")));
        Assert.Equal("Couldn't save.", PlainReason.Say("Couldn't save", new InvalidOperationException("Exception of type 'Foo' was thrown.")));
        Assert.Equal("the disk is full", PlainReason.Of(new IOException("There is not enough space", unchecked((int)0x80070070))));
    }

    [Fact]
    public void SamaatsOwnWords_AreKept() =>
        Assert.Equal("Couldn't switch: no output is set.", PlainReason.Say("Couldn't switch", new InvalidOperationException("no output is set.")));

    /// <summary>Settings are a few kilobytes. A file that isn't is not read into memory: it counts as broken, and the app starts.</summary>
    [Fact]
    public void AHugeSettingsFile_IsNotRead()
    {
        var folder = Directory.CreateTempSubdirectory("samaat-tests-");
        var path = Path.Combine(folder.FullName, "settings.json");
        using (var file = File.Create(path))
        {
            file.SetLength(64L * 1024 * 1024);
        }

        var store = new SettingsStore(path);
        Assert.NotNull(store.Load());
        folder.Delete(recursive: true);
    }
}
