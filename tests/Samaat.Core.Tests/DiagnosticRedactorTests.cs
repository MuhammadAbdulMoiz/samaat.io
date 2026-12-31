using Samaat.Core.Diagnostics;

namespace Samaat.Core.Tests;

public sealed class DiagnosticRedactorTests
{
    private static string Redact(string text) => DiagnosticRedactor.Redact(text, computerName: "DESKTOP-AB12CD", userProfile: @"C:\Users\jane", userName: "jane");

    [Theory]
    [InlineData("Address: AA:BB:CC:DD:EE:01", "Address: AA:BB:CC:xx:xx:xx")]
    [InlineData("address aa-bb-cc-dd-ee-01 seen", "address aa-bb-cc-xx-xx-xx seen")]
    // Shaped like a Windows device id: the computer's own adapter, then the earbuds.
    [InlineData("Device ID: Bluetooth#Bluetooth58:11:22:33:44:55-aa:bb:cc:dd:ee:01", "Device ID: Bluetooth#Bluetooth58:11:22:xx:xx:xx-aa:bb:cc:xx:xx:xx")]
    [InlineData("BluetoothLE#BluetoothLE58:11:22:33:44:55-aa:bb:cc:dd:ee:01", "BluetoothLE#BluetoothLE58:11:22:xx:xx:xx-aa:bb:cc:xx:xx:xx")]
    [InlineData(@"BTHENUM\Dev_AABBCCDDEE01\8&2a1b3c4d&0&BluetoothDevice_AABBCCDDEE01", @"BTHENUM\Dev_AABBCCxxxxxx\8&2a1b3c4d&0&BluetoothDevice_AABBCCxxxxxx")]
    [InlineData(@"BTHENUM\DEV_aabbccddee01", @"BTHENUM\DEV_aabbccxxxxxx")]
    [InlineData(@"BTHENUM\{0000111e-0000-1000-8000-00805f9b34fb}_VID&0001005d_PID&223b\8&1b2c3d4e&0&AABBCCDDEE01_C00000000",
        @"BTHENUM\{0000111e-0000-1000-8000-00805f9b34fb}_VID&0001005d_PID&223b\8&1b2c3d4e&0&AABBCCxxxxxx_C00000000")]
    public void BluetoothAddresses_KeepTheVendorHalfOnly(string text, string expected) => Assert.Equal(expected, Redact(text));

    [Theory]
    [InlineData("Services: df21fe2c-2515-4fdb-8886-f12c4d67927c, 0000110b-0000-1000-8000-00805f9b34fb")]
    [InlineData("aeac4a03-dff5-498f-843a-34487cf133eb")]
    [InlineData("Firmware: 1.0.5.050")]
    [InlineData("Samaat 1.1.0 · Microsoft Windows NT 10.0.26300.0 · 2026-11-10 09:00:00Z")]
    [InlineData("Vendor / product ID: 0x02B0 / 0x0001")]
    [InlineData("Name: CMF Buds")]
    [InlineData("09:15:42 Connected")]
    public void WhatMakesAReportUseful_IsLeftAlone(string text) => Assert.Equal(text, Redact(text));

    [Theory]
    [InlineData("phone at 192.168.1.23:47821 dropped", "phone at <ip> dropped")]
    [InlineData("from 10.0.0.7", "from <ip>")]
    [InlineData("172.16.4.9 and 172.31.255.1", "<ip> and <ip>")]
    [InlineData("169.254.10.20", "<ip>")]
    [InlineData("fe80::1c2d:3e4f:5a6b:7c8d%12 answered", "<ip> answered")]
    // Not private ranges: left alone, like any other dotted number.
    [InlineData("172.32.0.1 and 8.8.8.8", "172.32.0.1 and 8.8.8.8")]
    public void LocalNetworkAddresses_AreRemoved(string text, string expected) => Assert.Equal(expected, Redact(text));

    [Theory]
    [InlineData(@"Could not find C:\Users\jane\AppData\Roaming\Samaat\settings.json", @"Could not find %USERPROFILE%\AppData\Roaming\Samaat\settings.json")]
    [InlineData(@"c:\users\JANE\file.txt", @"%USERPROFILE%\file.txt")]
    [InlineData(@"D:\Users\someone.else\Desktop\x", @"D:\Users\<user>\Desktop\x")]
    [InlineData("/home/jane/.config/Samaat", "/home/<user>/.config/Samaat")]
    [InlineData("/Users/jane/Library", "/Users/<user>/Library")]
    public void UserFolders_LoseTheUserName(string text, string expected) => Assert.Equal(expected, Redact(text));

    [Theory]
    [InlineData("Paired with DESKTOP-AB12CD today", "Paired with <computer> today")]
    [InlineData("host desktop-ab12cd.", "host <computer>.")]
    [InlineData(@"Access denied for DESKTOP-AB12CD\jane.", @"Access denied for <computer>\<user>.")]
    // Part of a longer word is not the computer's name.
    [InlineData("MYDESKTOP-AB12CD9", "MYDESKTOP-AB12CD9")]
    public void TheComputerName_IsRemoved(string text, string expected) => Assert.Equal(expected, Redact(text));

    [Fact]
    public void AShortComputerName_IsNotSearchedFor_SoItCannotEatOrdinaryWords()
    {
        Assert.Equal("PC link: connected", DiagnosticRedactor.Redact("PC link: connected", computerName: "PC", userProfile: @"C:\Users\jane"));
    }

    [Fact]
    public void Defaults_ComeFromThisComputer()
    {
        var text = $"{Environment.MachineName} {Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}";

        var redacted = DiagnosticRedactor.Redact(text);

        Assert.DoesNotContain(Environment.UserName, redacted, StringComparison.OrdinalIgnoreCase);
    }
}
