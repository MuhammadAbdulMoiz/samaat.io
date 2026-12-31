using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Commands;
using Samaat.Core.Diagnostics;

namespace Samaat.Core.Tests;

public sealed class DeviceJournalTests
{
    private static string[] Texts(DeviceJournal journal, string id, DeviceEventKind kind = DeviceEventKind.Diagnostic) =>
        [.. journal.For(id, kind).Select(e => e.Text)];

    [Fact]
    public void Record_KeepsEventsOldestFirst_WithTheirTimeAndLevel()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
        var journal = new DeviceJournal(time);

        journal.Record("a", LogLevel.Info, "first");
        time.Advance(TimeSpan.FromSeconds(5));
        journal.Record("a", LogLevel.Warning, "second");

        var events = journal.For("a");
        Assert.Equal(["first", "second"], events.Select(e => e.Text));
        Assert.Equal(LogLevel.Warning, events[1].Level);
        Assert.Equal(TimeSpan.FromSeconds(5), events[1].Time - events[0].Time);
        Assert.Empty(journal.For("someone else"));
    }

    [Fact]
    public void History_IsBoundedPerDevice_DroppingTheOldest()
    {
        var journal = new DeviceJournal();

        for (var i = 0; i < DeviceJournal.MaxDiagnostics + 20; i++)
        {
            journal.Record("a", LogLevel.Info, $"event {i}");
        }

        var texts = Texts(journal, "a");
        Assert.Equal(DeviceJournal.MaxDiagnostics, texts.Length);
        Assert.Equal("event 20", texts[0]);
        Assert.Equal($"event {DeviceJournal.MaxDiagnostics + 19}", texts[^1]);
    }

    [Fact]
    public void ManyReadings_NeverPushOutDiagnostics()
    {
        var journal = new DeviceJournal();
        journal.Record("a", LogLevel.Warning, "driver gave nothing");

        for (var i = 0; i < 500; i++)
        {
            journal.Record("a", LogLevel.Info, $"battery {i}", DeviceEventKind.Reading);
        }

        Assert.Equal(["driver gave nothing"], Texts(journal, "a"));
        Assert.Equal(DeviceJournal.MaxReadings, journal.For("a", DeviceEventKind.Reading).Count);
    }

    [Fact]
    public void Devices_AreBounded_DroppingTheOneWrittenLongestAgo()
    {
        var journal = new DeviceJournal();
        for (var i = 0; i < DeviceJournal.MaxDevices; i++)
        {
            journal.Record($"device {i}", LogLevel.Info, "seen");
        }

        journal.Record("device 0", LogLevel.Info, "still here");
        journal.Record("newcomer", LogLevel.Info, "seen");

        Assert.Equal(2, journal.For("device 0").Count);
        Assert.Empty(journal.For("device 1"));
        Assert.Single(journal.For("newcomer"));
    }

    [Fact]
    public void LongOrMultiLineText_IsFlattenedAndCut()
    {
        var journal = new DeviceJournal();

        journal.Record("a", LogLevel.Info, "line one\r\nline two " + new string('x', 1000));

        var text = Assert.Single(journal.For("a")).Text;
        Assert.DoesNotContain('\n', text);
        Assert.StartsWith("line one line two", text);
        Assert.Equal(DeviceJournal.MaxTextLength + 1, text.Length);
    }

    [Fact]
    public void AnAddressAcrossTheCut_IsRemovedFirst_NotCutInHalf()
    {
        for (var lead = DeviceJournal.MaxTextLength - 16; lead <= DeviceJournal.MaxTextLength; lead++)
        {
            var journal = new DeviceJournal();
            journal.Record("a", LogLevel.Error, new string('.', lead) + "AA:BB:CC:DD:EE:01", error: new IOException(new string('.', lead) + "_AABBCCDDEE01"));

            var recorded = Assert.Single(journal.For("a"));
            Assert.DoesNotContain("CC:D", recorded.Text);
            Assert.DoesNotContain("CCD", recorded.Detail);
        }
    }

    [Fact]
    public void EmptyIdOrText_IsIgnored_AndNothingThrows()
    {
        var journal = new DeviceJournal();

        journal.Record("", LogLevel.Info, "text");
        journal.Record("a", LogLevel.Info, "  ");
        journal.Record(null!, LogLevel.Info, null!);

        Assert.Empty(journal.For("a"));
    }

    [Fact]
    public void Version_ChangesOnlyWhenSomethingIsRecordedForThatDevice()
    {
        var journal = new DeviceJournal();
        Assert.Equal(0, journal.Version("a"));

        journal.Record("a", LogLevel.Info, "one");
        var after = journal.Version("a");
        journal.Record("b", LogLevel.Info, "other device");

        Assert.NotEqual(0, after);
        Assert.Equal(after, journal.Version("a"));
    }

    [Fact]
    public async Task Scope_SendsLogLinesToThatDevice_AcrossAnAwait_AndStopsWhenDisposed()
    {
        var journal = new DeviceJournal();

        using (journal.Scope("a"))
        {
            SamaatLog.Info("Nothing", "The device didn't report a known model");
            await Task.Yield();
            SamaatLog.Warn("Nothing", "The link didn't open", new IOException("gone"));
        }

        SamaatLog.Info("Nothing", "after the scope");

        Assert.Equal(
            ["Nothing: The device didn't report a known model", "Nothing: The link didn't open"],
            Texts(journal, "a"));
        // The exception's own words are for the report, never the screen.
        Assert.Equal("IOException: gone", journal.For("a")[1].Detail);
    }

    [Fact]
    public void NestedScopes_RestoreTheOuterDevice()
    {
        var journal = new DeviceJournal();

        using (journal.Scope("outer"))
        {
            using (journal.Scope("inner"))
            {
                SamaatLog.Info("Test", "inside");
            }

            SamaatLog.Info("Test", "outside");
        }

        Assert.Equal(["Test: inside"], Texts(journal, "inner"));
        Assert.Equal(["Test: outside"], Texts(journal, "outer"));
    }

    [Fact]
    public async Task ParallelFlows_EachLogToTheirOwnDevice()
    {
        var journal = new DeviceJournal();

        async Task Flow(string id)
        {
            using var scope = journal.Scope(id);
            for (var i = 0; i < 50; i++)
            {
                SamaatLog.Info("Test", id);
                await Task.Yield();
            }
        }

        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() => Flow($"device {i}"))));

        for (var i = 0; i < 8; i++)
        {
            var texts = Texts(journal, $"device {i}");
            Assert.Equal(50, texts.Length);
            Assert.All(texts, t => Assert.Equal($"Test: device {i}", t));
        }
    }

    [Theory]
    [InlineData(CommandStatus.TimedOut, "Noise control change: The device didn't confirm the change in time.")]
    [InlineData(CommandStatus.Failed, "Noise control change: Something went wrong talking to the device.")]
    [InlineData(CommandStatus.Rejected, "Noise control change: The device refused the change.")]
    public async Task ACommandThatIsNotConfirmed_IsRecordedForItsDevice(CommandStatus status, string expected)
    {
        var journal = new DeviceJournal();

        var result = await CommandRunner.RunAsync("a", "Noise control change",
            _ => Task.FromResult(new CommandResult(status)), TimeSpan.FromSeconds(1), journal: journal);

        Assert.Equal(status, result.Status);
        var recorded = Assert.Single(journal.For("a"));
        Assert.Equal(expected, recorded.Text);
        Assert.Equal(LogLevel.Warning, recorded.Level);
    }

    [Fact]
    public async Task AConfirmedCommand_LeavesNoTrace()
    {
        var journal = new DeviceJournal();

        await CommandRunner.RunAsync("a", "Noise control change", _ => Task.FromResult(CommandResult.Confirmed), TimeSpan.FromSeconds(1), journal: journal);

        Assert.Empty(journal.For("a"));
    }

    [Fact]
    public async Task TwoDevicesCommandingAtOnce_EachKeepTheirOwnFailuresAndDriverLines()
    {
        var journal = new DeviceJournal();

        async Task<CommandResult> Command(string id, CancellationToken ct)
        {
            await Task.Delay(10, ct);
            SamaatLog.Info("Driver", $"A command couldn't be written for {id}");
            return new CommandResult(CommandStatus.Failed);
        }

        await Task.WhenAll(
            Task.Run(() => CommandRunner.RunAsync("left", "Equalizer preset", ct => Command("left", ct), TimeSpan.FromSeconds(5), journal: journal)),
            Task.Run(() => CommandRunner.RunAsync("right", "Equalizer preset", ct => Command("right", ct), TimeSpan.FromSeconds(5), journal: journal)));

        foreach (var id in new[] { "left", "right" })
        {
            Assert.Equal(
                [$"Driver: A command couldn't be written for {id}", "Equalizer preset: Something went wrong talking to the device."],
                Texts(journal, id));
        }
    }
}

public sealed class DriverOutcomeTests
{
    [Fact]
    public void NoFeatures_SaysTheDriverGaveNothing() =>
        Assert.Equal("The Sony headphones driver gave nothing (8.0 s)", DriverOutcome.Describe("Sony headphones", [], TimeSpan.FromSeconds(8)));

    [Fact]
    public void Features_AreNamedPlainlyOnce()
    {
        Samaat.Core.Devices.IFeature[] features = [new FakeBattery([Samaat.Core.Battery.BatteryComponent.Left], true), new FakeBattery([Samaat.Core.Battery.BatteryComponent.Right], true)];

        Assert.Equal("The Nothing driver opened: battery (1.2 s)", DriverOutcome.Describe("Nothing", features, TimeSpan.FromMilliseconds(1234)));
    }
}
