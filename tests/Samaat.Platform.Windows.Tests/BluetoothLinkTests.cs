using Samaat.Handoff.Bluetooth;

namespace Samaat.Platform.Windows.Tests;

/// <summary>What Windows is told when the phone link dials over Bluetooth. No radio needed.</summary>
public sealed class BluetoothLinkTests
{
    [Fact]
    public void DiallingAService_FillsTheWholeSocketAddress()
    {
        var bytes = new WinsockRfcommChannel.BluetoothEndPoint(0x112233445566, 0, SamaatBluetooth.PhoneService).Serialize();

        Assert.Equal(30, bytes.Size);
        Assert.Equal([0x66, 0x55, 0x44, 0x33, 0x22, 0x11, 0, 0], Slice(bytes, 2, 8));
        Assert.Equal(SamaatBluetooth.PhoneService, new Guid(Slice(bytes, 10, 16)));
        Assert.Equal([0, 0, 0, 0], Slice(bytes, 26, 4));
    }

    [Fact]
    public void DiallingAChannel_LeavesTheServiceEmpty()
    {
        var bytes = new WinsockRfcommChannel.BluetoothEndPoint(1, 9).Serialize();

        Assert.Equal(Guid.Empty, new Guid(Slice(bytes, 10, 16)));
        Assert.Equal(9, bytes[26]);
    }

    [Fact]
    public void Addresses_GoBothWays()
    {
        Assert.Equal("00:1A:2B:3C:4D:5E", WindowsBluetoothLink.FormatAddress(0x001A2B3C4D5E));
        Assert.Equal(0x001A2B3C4D5EUL, WindowsBluetoothLink.ParseAddress("00:1A:2B:3C:4D:5E"));
        Assert.Throws<IOException>(() => WindowsBluetoothLink.ParseAddress("nonsense"));
    }

    private static byte[] Slice(System.Net.SocketAddress address, int start, int length) =>
        [.. Enumerable.Range(start, length).Select(i => address[i])];
}
