using System.Text.RegularExpressions;
using Samaat.App.Features.Info;
using Samaat.Core.Bluetooth;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Core.Profiles;
using Samaat.Simulator;

namespace Samaat.App.Tests;

public class DeviceInfoViewModelTests
{
    private static async Task<(DeviceInfoViewModel Vm, SimulatedEarbudDevice Pro)> CreateAsync()
    {
        await using var source = new SimulatorDeviceSource(TimeSpan.FromHours(1), commandLatency: TimeSpan.Zero);
        var pro = source.Devices.Single(d => d.Identity.Id == "sim-buds-pro");
        return (new DeviceInfoViewModel(pro, post: a => a(), journal: new DeviceJournal()), pro);
    }

    // A Quantum Zbuds-like device: one Windows battery level and no protocol, so 14 of 15 features can't be detected.
    private static DeviceInfoViewModel Basic(DeviceDetails? details = null, DeviceProfile? profile = null, DeviceDiagnostics? diagnostics = null) =>
        new(new SimulatedEarbudDevice(new DeviceIdentity("q", "Quantum Zbuds", Details: details), SimulatedBatteryLayout.CombinedOnly,
            extraFeatures: diagnostics is null ? [] : [diagnostics]), post: a => a(), profile: profile, journal: new DeviceJournal());

    private static DeviceProfile Profile(ProfileMatch match) =>
        new("zero.quantum", "Zero Lifestyle Quantum Zbuds", match, null, null, [], null);

    private static ProfileMatch NameOnly() => new(null, null, [], new Regex("Quantum"));

    private static DeviceDiagnostics Catalogued(DriverResolutionKind kind, params Guid[] services)
    {
        var entry = new CatalogEntry("acme.pods", "Acme Pods", "Acme", "acme", new DeviceMatch(NamePattern: "x"), true, [], new HashSet<FeatureId>());
        return new DeviceDiagnostics(new DeviceSignals("Quantum Zbuds", ServiceUuids: services.ToHashSet()),
            new DriverResolution(kind, kind == DriverResolutionKind.Generic ? null : entry, null));
    }

    [Fact]
    public void BasicDevice_ShowsOneAvailableRowAndCollapsedGroupsForTheRest()
    {
        var vm = Basic();

        Assert.Equal("1 of 16 features available · Basic support", vm.SummaryText);
        Assert.Equal("1 of 16", vm.FeatureCountText);
        Assert.Equal("Basic support", vm.SupportText);
        Assert.Equal(100.0 / 16, vm.AvailablePercent, 3);
        Assert.Equal("Overall battery", Assert.Single(vm.AvailableRows).Name);
        Assert.Equal(["Battery", "Noise control", "Equalizer", "Connections"], vm.UnavailableGroups.Select(g => g.Module));
        Assert.Equal([3, 7, 1, 4], vm.UnavailableGroups.Select(g => g.Count));
        Assert.Equal("Noise control · 7 features", vm.UnavailableGroups[1].Title);
        Assert.Equal("Left, right and case battery", Assert.Single(vm.UnavailableGroups[0].Items).Name);
        Assert.Equal(7, vm.UnavailableGroups[1].Items.Count);
        Assert.Equal(4, vm.UnavailableGroups[3].Items.Count);
        Assert.All(vm.UnavailableGroups, g => Assert.False(string.IsNullOrWhiteSpace(g.Reason)));
    }

    [Fact]
    public async Task PartlySupportedModule_GroupSaysOther_SoItDoesNotReadAsUnsupported()
    {
        await using var source = new SimulatorDeviceSource(TimeSpan.FromHours(1), commandLatency: TimeSpan.Zero);
        var lite = source.Devices.Single(d => d.Identity.Id == "sim-buds-lite"); // one noise-cancelling switch, nothing else

        var vm = new DeviceInfoViewModel(lite, post: a => a());

        Assert.Contains(vm.AvailableRows, r => r.Name == "Noise cancelling");
        Assert.Matches(@"^Noise control · \d+ more features?$", vm.UnavailableGroups.Single(g => g.Module == "Noise control").Title);
    }

    [Fact]
    public async Task BudsPro_ListsMostFeaturesAsAvailable_WithoutANoiseGroup()
    {
        var (vm, _) = await CreateAsync();

        Assert.True(vm.AvailableRows.Count >= 12);
        Assert.DoesNotContain(vm.UnavailableGroups, g => g.Module == "Noise control");
        Assert.Equal("Simulator · Read / write · verified", vm.AvailableRows.Single(r => r.Name == "Noise cancelling").Meta);
    }

    [Fact]
    public void ProfileMatchAlone_IsRecognised_AndNeverSaysNotInTheCatalog()
    {
        var vm = Basic(profile: Profile(NameOnly()));

        Assert.True(vm.IsRecognised);
        Assert.Equal("Recognised as Zero Lifestyle Quantum Zbuds", vm.RecognitionTitle);
        Assert.Equal("Matched by name · Samaat adapter: none yet", vm.RecognitionMeta);
        Assert.DoesNotContain("catalog", vm.RecognitionTitle + vm.RecognitionMeta, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CatalogMatch_NamesTheCatalogModel_AndWinsOverTheProfile()
    {
        var vm = Basic(profile: Profile(NameOnly()), diagnostics: Catalogued(DriverResolutionKind.KnownModelNoDriver));

        Assert.True(vm.IsRecognised);
        Assert.Equal("Recognised as Acme Pods", vm.RecognitionTitle);
        Assert.Contains("adapter is not built yet", vm.RecognitionMeta);
    }

    [Fact]
    public void NeitherMatching_IsNotRecognised()
    {
        var vm = Basic(diagnostics: Catalogued(DriverResolutionKind.Generic));

        Assert.False(vm.IsRecognised);
        Assert.Equal("Not recognised", vm.RecognitionTitle);
        Assert.Equal("Samaat adapter: none yet", vm.RecognitionMeta);
    }

    [Theory]
    [InlineData("name", "Matched by name")]
    [InlineData("nameAndIds", "Matched by name and vendor/product ID")]
    [InlineData("servicesAndName", "Matched by services and name")]
    public void MatchExplanation_UsesOnlyThePopulatedFields(string kind, string expected)
    {
        var match = kind switch
        {
            "name" => NameOnly(),
            "nameAndIds" => new ProfileMatch(0x05D6, 0x000A, [], new Regex("Quantum")),
            _ => new ProfileMatch(null, null, [BluetoothServices.FromShort(0x111E)], new Regex("Quantum")),
        };

        Assert.StartsWith(expected + " ·", Basic(profile: Profile(match)).RecognitionMeta);
    }

    [Fact]
    public void TechnicalDetails_ShowFriendlyServiceLabels_WhileTheReportKeepsEveryRawUuid()
    {
        var hfp = BluetoothServices.FromShort(0x111E);
        var spp = BluetoothServices.FromShort(0x1101);
        var vendor = Guid.Parse("fe010000-1111-2222-3333-444455556666");
        var vm = Basic(new DeviceDetails { VendorId = 0x05D6, ProductId = 0x000A }, diagnostics: Catalogued(DriverResolutionKind.Generic, hfp, spp, vendor));

        var services = vm.TechnicalRows.Single(r => r.Label == "Services").Value;
        Assert.Contains("HFP", services);
        Assert.Contains("SPP", services);
        Assert.Contains("Vendor (fe010000-", services);
        Assert.DoesNotContain("0000111e", services);
        Assert.Contains(vm.TechnicalRows, r => r.Label == "Device ID" && r.Value == "q");

        var report = vm.BuildReport();
        foreach (var uuid in new[] { hfp, spp, vendor })
        {
            Assert.Contains(uuid.ToString(), report);
        }
    }

    [Fact]
    public async Task ShowsIdentityAndResolution()
    {
        var (vm, _) = await CreateAsync();

        Assert.Contains(vm.Identity, r => r.Label == "Model" && r.Value == "Buds Pro (simulated)");
        Assert.Contains(vm.Signals, r => r.Label == "Name" && r.Value == "Simulated Buds Pro");
        Assert.Equal(DriverResolutionKind.Driver, vm.ResolutionKind);
        Assert.Contains("Simulator", vm.ResolutionText);
    }

    [Fact]
    public async Task LedgerListsEveryCapabilityWithSourceAndVerification()
    {
        var (vm, _) = await CreateAsync();

        var anc = vm.Ledger.Single(r => r.Feature == "noise.anc");
        Assert.Equal("Available", anc.State);
        Assert.Equal("Simulator", anc.Source);
        Assert.True(anc.Verified);
        Assert.Equal("Read / write", anc.Access);
        // Buds Pro reports left, right and case; the overall level is derived from them.
        Assert.Contains(vm.Ledger, r => r.Feature == "battery.combined" && r.State == "Available");
    }

    [Fact]
    public async Task EventLogRecordsDeviceChanges()
    {
        var (vm, pro) = await CreateAsync();

        await pro.GetFeature<INoiseControlFeature>()!.SetModeAsync(NoiseMode.Transparency);
        pro.Tick();
        pro.SetConnected(false);

        Assert.Contains(vm.Events, e => e.Text == "Noise control: Transparency");
        Assert.Contains(vm.Events, e => e.Text.StartsWith("Battery: "));
        // Connection changes are history, not a reading: they must outlive the frequent battery lines.
        Assert.Equal("Disconnected", vm.History[0].Text);
        Assert.DoesNotContain(vm.Events, e => e.Text == "Disconnected");
    }

    [Fact]
    public async Task EventLogIsBounded()
    {
        var (vm, pro) = await CreateAsync();

        for (var i = 0; i < 200; i++)
        {
            pro.Tick();
        }

        Assert.Equal(DeviceInfoViewModel.MaxEvents, vm.Events.Count);
    }

    [Fact]
    public async Task ReportContainsWhatAHardwareBugReportNeeds()
    {
        var (vm, _) = await CreateAsync();

        var report = vm.BuildReport();

        Assert.Contains("Simulated Buds Pro", report);
        Assert.Contains("Resolution:", report);
        Assert.Contains("noise.anc", report);
        Assert.Contains("Samaat ", report);
    }

    [Fact]
    public async Task Report_EndsWithTheRecentLog()
    {
        await using var source = new SimulatorDeviceSource(TimeSpan.FromHours(1), commandLatency: TimeSpan.Zero);
        var pro = source.Devices.Single(d => d.Identity.Id == "sim-buds-pro");
        int? asked = null;
        var vm = new DeviceInfoViewModel(pro, post: a => a(), journal: new DeviceJournal(), recentLog: lines =>
        {
            asked = lines;
            return ["2026-11-05T09:00:00.000Z WARN  Settings: Couldn't save settings", "2026-11-05T09:00:01.000Z ERROR Phone link: Listener stopped"];
        });

        var report = vm.BuildReport();

        Assert.Equal(DeviceInfoViewModel.ReportLogLines, asked);
        // Phone link lines can name a paired phone, so only app-wide sources are quoted.
        Assert.EndsWith(
            "App log:" + Environment.NewLine +
            "2026-11-05T09:00:00.000Z WARN  Settings: Couldn't save settings" + Environment.NewLine, report);
        Assert.DoesNotContain("Phone link", report);
    }

    [Fact]
    public void History_SurvivesTheViewModelAndTheDeviceBeingRebuilt()
    {
        var journal = new DeviceJournal();
        SimulatedEarbudDevice Device() => new(new DeviceIdentity("rebuilt", "Buds"), SimulatedBatteryLayout.CombinedOnly);
        var first = new DeviceInfoViewModel(Device(), post: a => a(), journal: journal);
        journal.Record("rebuilt", LogLevel.Warning, "The Nothing driver gave nothing (8.0 s)");
        journal.Record("rebuilt", LogLevel.Info, "Battery: Combined 80%", DeviceEventKind.Reading);
        first.Dispose();

        var second = new DeviceInfoViewModel(Device(), post: a => a(), journal: journal);

        Assert.Equal("The Nothing driver gave nothing (8.0 s)", Assert.Single(second.History).Text);
        Assert.Equal("Battery: Combined 80%", Assert.Single(second.Events).Text);
    }

    [Fact]
    public void RefreshHistory_PicksUpWhatWasRecordedSince_AndNamesTheLastProblem()
    {
        var journal = new DeviceJournal();
        var vm = new DeviceInfoViewModel(new SimulatedEarbudDevice(new DeviceIdentity("p", "Buds"), SimulatedBatteryLayout.CombinedOnly), post: a => a(), journal: journal);
        Assert.False(vm.HasProblem);
        Assert.Empty(vm.History);

        journal.Record("p", LogLevel.Info, "Identified: Not in the catalog");
        journal.Record("p", LogLevel.Warning, "The Sony headphones driver gave nothing (3.0 s)");
        journal.Record("p", LogLevel.Info, "Connected");
        Assert.Empty(vm.History); // nothing is pushed: the page asks
        vm.RefreshHistory();

        Assert.Equal(["Connected", "The Sony headphones driver gave nothing (3.0 s)", "Identified: Not in the catalog"], vm.History.Select(h => h.Text));
        Assert.True(vm.HasProblem);
        Assert.EndsWith("· The Sony headphones driver gave nothing (3.0 s)", vm.LastProblemText);
        Assert.Equal("Problem: The Sony headphones driver gave nothing (3.0 s)", vm.History[1].Display);
    }

    [Fact]
    public async Task ACommandThatTimesOut_ShowsInThatDevicesHistory()
    {
        var journal = new DeviceJournal();
        var vm = new DeviceInfoViewModel(new SimulatedEarbudDevice(new DeviceIdentity("c", "Buds"), SimulatedBatteryLayout.CombinedOnly), post: a => a(), journal: journal);

        await CommandRunner.RunAsync("c", "Noise control change", async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return CommandResult.Confirmed;
        }, TimeSpan.FromMilliseconds(50), journal: journal);
        vm.RefreshHistory();

        Assert.Equal("Noise control change: The device didn't confirm the change in time.", Assert.Single(vm.History).Text);
        Assert.True(vm.History[0].IsProblem);
    }

    [Fact]
    public void Report_HasNoAddressComputerNameUserFolderOrLocalNetworkAddress()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var journal = new DeviceJournal();
        const string id = "Bluetooth#Bluetooth58:11:22:33:44:55-aa:bb:cc:dd:ee:01";
        var device = new SimulatedEarbudDevice(
            new DeviceIdentity(id, "CMF Buds", Details: new DeviceDetails { Address = "AA:BB:CC:DD:EE:01" }), SimulatedBatteryLayout.CombinedOnly);
        journal.Record(id, LogLevel.Warning, "Nothing: The link didn't open",
            error: new IOException($"Could not find {profile}\\AppData\\x on {Environment.MachineName}"));
        journal.Record(id, LogLevel.Info, "Phone at 192.168.1.23:47821 asked for the earbuds");
        var vm = new DeviceInfoViewModel(device, post: a => a(), journal: journal,
            recentLog: _ => [$"2026-11-05T09:00:00.000Z WARN  Settings: Couldn't save {profile}\\AppData\\Roaming\\Samaat\\settings.json"]);

        var report = vm.BuildReport();

        Assert.DoesNotContain(vm.History, h => h.Display.Contains("IOException"));
        Assert.Contains("(IOException: Could not find", report);
        Assert.DoesNotContain("dd:ee:01", report, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("33:44:55", report);
        Assert.DoesNotContain("192.168.1.23", report);
        Assert.DoesNotContain(profile, report, StringComparison.OrdinalIgnoreCase);
        if (Environment.MachineName.Length >= 3)
        {
            Assert.DoesNotContain(Environment.MachineName, report, StringComparison.OrdinalIgnoreCase);
        }

        // What makes it useful is still there.
        Assert.Contains("CMF Buds", report);
        Assert.Contains("aa:bb:cc:xx:xx:xx", report);
        Assert.Contains("The link didn't open", report);
        Assert.Contains("%USERPROFILE%", report);
        Assert.Contains(DeviceInfoViewModel.ReportNotice, report);
    }

    [Fact]
    public async Task Report_ListsHistoryAndWhatTheDeviceReported()
    {
        var (vm, pro) = await CreateAsync();
        pro.SetConnected(false);
        pro.SetConnected(true);
        pro.Tick();

        var report = vm.BuildReport();

        Assert.Contains("History:", report);
        Assert.Contains(" Disconnected", report);
        Assert.Contains("Reported by the device:", report);
        Assert.Contains("Battery: ", report);
    }

    [Fact]
    public async Task Report_SaysWhenTheLogIsEmpty()
    {
        await using var source = new SimulatorDeviceSource(TimeSpan.FromHours(1), commandLatency: TimeSpan.Zero);
        var pro = source.Devices.Single(d => d.Identity.Id == "sim-buds-pro");

        var report = new DeviceInfoViewModel(pro, post: a => a(), journal: new DeviceJournal(), recentLog: _ => []).BuildReport();

        Assert.EndsWith("App log: nothing logged" + Environment.NewLine, report);
    }
}
