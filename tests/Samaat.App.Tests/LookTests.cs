using Avalonia.Headless.XUnit;
using Samaat.App.Features.Overview;
using Samaat.App.Features.Settings;
using Samaat.Core.Battery;
using Samaat.Core.Profiles;
using Samaat.Core.Settings;
using Samaat.Simulator;
using Samaat.Core.Devices;

namespace Samaat.App.Tests;

public sealed class LookTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "samaat-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static readonly string Photo = Path.Combine(AppContext.BaseDirectory, "devices", "audionic", "paradox-e.webp");

    private static DeviceProfile Profile(string id, string name, string? image = null, bool parts = false) =>
        new(id, name, new ProfileMatch(null, null, [], null), null, null, [], null,
            Image: image, PartImages: parts ? new ProfilePartImages(Photo, Photo, Photo) : null);

    private static readonly DeviceProfile Matched = Profile("a", "Alpha Buds", Photo);
    private static readonly DeviceProfile Other = Profile("b", "Beta Buds", Photo);
    private static readonly DeviceProfile OtherWithParts = Profile("c", "Gamma Buds", Photo, parts: true);
    private static readonly DeviceProfile NoPhoto = Profile("d", "Delta");
    private static readonly IReadOnlyList<DeviceProfile> All = [Matched, Other, OtherWithParts, NoPhoto];

    [Fact]
    public void ResolveLook_Auto_WithPhoto_UsesPhoto()
    {
        var look = DeviceViewModel.ResolveLook(null, Matched, All, reportsBuds: true, looksLikeEarbuds: true);
        Assert.Equal((LookKind.Photo, Matched), (look.Kind, look.Profile));
    }

    [Fact]
    public void ResolveLook_Auto_NoPhoto_BudsReported_UnknownPieces() =>
        Assert.Equal(LookKind.UnknownPieces, DeviceViewModel.ResolveLook(null, NoPhoto, All, true, true).Kind);

    [Fact]
    public void ResolveLook_Auto_NoPhoto_Combined_UnknownSingle()
    {
        Assert.Equal(LookKind.UnknownSingle, DeviceViewModel.ResolveLook(null, null, All, false, false).Kind);
        Assert.Equal(LookKind.UnknownSingle, DeviceViewModel.ResolveLook("auto", null, All, false, true).Kind);
    }

    [Fact]
    public void ResolveLook_ChosenProfile_UsesThatPhoto()
    {
        var look = DeviceViewModel.ResolveLook("b", Matched, All, reportsBuds: true, looksLikeEarbuds: true);
        Assert.Equal((LookKind.Photo, Other), (look.Kind, look.Profile));
    }

    [Fact]
    public void ResolveLook_ChosenProfileWithParts_AndBuds_UsesParts()
    {
        Assert.Equal(LookKind.PartsPhoto, DeviceViewModel.ResolveLook("c", null, All, true, true).Kind);
        Assert.Equal(LookKind.Photo, DeviceViewModel.ResolveLook("c", null, All, false, true).Kind); // combined battery: the single photo
    }

    [Fact]
    public void ResolveLook_UnknownChoices_PickTheUnknownLooks()
    {
        Assert.Equal(LookKind.UnknownSingle, DeviceViewModel.ResolveLook("unknown.single", Matched, All, true, true).Kind);
        Assert.Equal(LookKind.UnknownPieces, DeviceViewModel.ResolveLook("unknown.pieces", Matched, All, false, false).Kind);
    }

    [Fact]
    public void ResolveLook_UnknownProfileId_FallsBackToAuto()
    {
        var look = DeviceViewModel.ResolveLook("removed", Matched, All, true, true);
        Assert.Equal((LookKind.Photo, Matched), (look.Kind, look.Profile));
        Assert.Equal(LookKind.UnknownSingle, DeviceViewModel.ResolveLook("removed", null, All, false, false).Kind);
    }

    [Fact]
    public void ResolveLook_ChosenProfileWithoutPhoto_FallsBackToAuto() =>
        Assert.Equal(LookKind.UnknownSingle, DeviceViewModel.ResolveLook("d", null, All, false, false).Kind);

    [Fact]
    public void ResolveLook_PartsWithoutFullPhoto_AreNotUsed()
    {
        var partsOnly = Profile("p", "Parts only", image: null, parts: true);
        Assert.Equal(LookKind.UnknownPieces, DeviceViewModel.ResolveLook(null, partsOnly, [partsOnly], true, true).Kind);
    }

    private SettingsViewModel Settings() =>
        new(new SettingsStore(Path.Combine(_dir, "settings.json")), new LowBatteryDetector(), new FakeStartup());

    private static DeviceViewModel Create(SettingsViewModel? settings, DeviceProfile? matched = null,
        SimulatedBatteryLayout layout = SimulatedBatteryLayout.CombinedOnly) =>
        new(new SimulatedEarbudDevice(new DeviceIdentity("id", "Some Device"), layout), new(), TimeProvider.System, (_, _) => { },
            matched, All, settings);

    [AvaloniaFact]
    public void ChangeLook_SavesChoice_AndUpdatesArtwork()
    {
        var settings = Settings();
        var device = Create(settings);
        Assert.True(device.ShowUnknownSingle);
        Assert.False(device.HasArtworkImage);

        device.ChangeLookCommand.Execute("b");

        Assert.True(device.HasArtworkImage);
        Assert.False(device.ShowUnknownSingle);
        Assert.Equal("b", settings.GetArtworkChoice("id"));
        Assert.Equal("b", new SettingsStore(Path.Combine(_dir, "settings.json")).Load().ArtworkChoices["id"]);

        device.ChangeLookCommand.Execute("unknown.pieces");
        Assert.True(device.ShowUnknownPieces);
        Assert.False(device.HasArtworkImage);

        device.ChangeLookCommand.Execute("auto");
        Assert.Null(settings.GetArtworkChoice("id"));
        Assert.True(device.ShowUnknownSingle);
    }

    [AvaloniaFact]
    public void SavedChoice_IsUsedWhenTheDeviceAppears()
    {
        var settings = Settings();
        settings.SetArtworkChoice("id", "c");

        var device = Create(settings, layout: SimulatedBatteryLayout.BudsAndCase);

        Assert.True(device.ShowArtworkParts);
        Assert.Equal(3, device.ArtworkParts.Count);
    }

    [AvaloniaFact]
    public void BatteryTiles_ShowTheChosenModelsOwnPieces_AndGlyphsOtherwise()
    {
        var device = Create(Settings(), layout: SimulatedBatteryLayout.BudsAndCase);
        var (overall, parts) = (device.Figures[0], device.Figures.Skip(1).ToList());

        device.ChangeLookCommand.Execute("c"); // a model with part photos
        Assert.All(parts, f => Assert.NotNull(f.Photo));
        Assert.NotNull(overall.Photo); // the whole picture
        Assert.False(parts[0].ShowsBudGlyph);
        Assert.False(parts[2].ShowsCaseGlyph);

        device.ChangeLookCommand.Execute("b"); // a model with only a full photo
        Assert.All(device.Figures.Skip(1), f => Assert.Null(f.Photo));
        Assert.True(parts[0].ShowsBudGlyph);
        Assert.True(parts[2].ShowsCaseGlyph);
    }

    [AvaloniaFact]
    public void LookOptions_ListAutoUnknownsAndPhotoProfiles_WithCurrentChecked()
    {
        var device = Create(Settings(), Matched);

        Assert.Equal(["Automatic", "Your own photo…", "Unknown · single", "Unknown · separate pieces", "Another model"], device.LookOptions.Select(o => o.Label));
        Assert.Equal(["Alpha Buds", "Beta Buds", "Gamma Buds"], device.LookOptions[^1].Entries!.Select(o => o.Label)); // "Delta" has no photo
        Assert.Equal(["auto"], device.LookOptions.Where(o => o.IsSelected).Select(o => o.Key));

        device.LookOptions[^1].Entries![1].Select!.Execute(null);
        Assert.Equal(["Another model"], device.LookOptions.Where(o => o.IsSelected).Select(o => o.Label));
        Assert.Equal(["b"], device.LookOptions[^1].Entries!.Where(o => o.IsSelected).Select(o => o.Key));
    }

    private static Func<Task<Stream?>> Picks(string? path) => () => Task.FromResult<Stream?>(path is null ? null : File.OpenRead(path));

    [AvaloniaFact]
    public async Task OwnPhoto_IsKept_Remembered_AndRemoved()
    {
        var settings = Settings();
        var device = Create(settings, Matched);
        device.PickPicture = Picks(Photo);

        await device.ChooseOwnPictureAsync();

        Assert.Equal("own", settings.GetArtworkChoice("id"));
        Assert.True(device.HasArtworkImage);
        var kept = Assert.Single(Directory.GetFiles(Path.Combine(_dir, "pictures")));
        Assert.DoesNotContain("id", Path.GetFileNameWithoutExtension(kept), StringComparison.Ordinal);
        Assert.Contains("Your photo", device.LookOptions.Where(o => o.IsSelected).Select(o => o.Label));

        // A second one takes its place, on the screen too
        var first = device.ArtworkImage;
        await device.ChooseOwnPictureAsync();
        Assert.NotSame(first, device.ArtworkImage);
        Assert.Single(Directory.GetFiles(Path.Combine(_dir, "pictures")));

        // The next start shows it again
        Assert.Contains("Your photo", Create(Settings(), Matched).LookOptions.Where(o => o.IsSelected).Select(o => o.Label));

        device.ChangeLookCommand.Execute("own.remove");
        Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "pictures")));
        Assert.Null(settings.GetArtworkChoice("id"));
        Assert.Contains("Your own photo…", device.LookOptions.Select(o => o.Label));
    }

    [AvaloniaFact]
    public async Task OwnPhoto_ThatCantBeRead_ChangesNothing_AndSaysWhy()
    {
        var text = Path.Combine(_dir, "notes.png");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(text, "not a picture");
        List<string> said = [];
        var settings = Settings();
        var device = new DeviceViewModel(new SimulatedEarbudDevice(new DeviceIdentity("id", "Some Device"), SimulatedBatteryLayout.CombinedOnly),
            new(), TimeProvider.System, (_, _) => { }, Matched, All, settings, said.Add);

        device.PickPicture = Picks(null); // the person closed the dialog
        await device.ChooseOwnPictureAsync();
        Assert.Empty(said);

        device.PickPicture = Picks(text);
        await device.ChooseOwnPictureAsync();
        device.PickPicture = () => throw new IOException("gone");
        await device.ChooseOwnPictureAsync();

        Assert.Equal(["Samaat can't read that file. Choose a JPG, PNG or WebP picture.", "Samaat couldn't open or keep that picture. Try another file."], said);
        Assert.Null(settings.GetArtworkChoice("id"));
        Assert.False(Directory.Exists(Path.Combine(_dir, "pictures")));
    }

    [AvaloniaFact]
    public void ConnectingLater_IsNews_ButNotWhatWasConnectedAtTheStart()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var buds = new SimulatedEarbudDevice(new DeviceIdentity("id", "Some Device"), SimulatedBatteryLayout.BudsAndCase);
        var device = new DeviceViewModel(buds, new(), time, (_, _) => { }, Matched, All);
        Assert.True(device.IsConnected);
        Assert.False(device.HasJustConnected);

        buds.SetConnected(false);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.False(device.HasJustConnected);
        buds.SetConnected(true);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(device.HasJustConnected);

        time.Advance(TimeSpan.FromSeconds(2));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.False(device.HasJustConnected);
        device.Dispose();
    }

    [AvaloniaFact]
    public void ArtworkChoices_RoundTripAndNullSafe()
    {
        var settings = Settings();
        settings.SetArtworkChoice("x", "unknown.single");
        Assert.Equal("unknown.single", new SettingsStore(Path.Combine(_dir, "settings.json")).Load().ArtworkChoices["x"]);
        settings.SetArtworkChoice("x", null);
        Assert.Empty(new SettingsStore(Path.Combine(_dir, "settings.json")).Load().ArtworkChoices);
        Assert.Empty((new AppSettings { ArtworkChoices = null! }).Normalize().ArtworkChoices);
    }

    [AvaloniaFact]
    public void ChangingTheLook_DisposesTheEarlierBitmaps()
    {
        var device = Create(Settings(), layout: SimulatedBatteryLayout.BudsAndCase);

        device.ChangeLookCommand.Execute("c");
        var parts = device.ArtworkParts.Select(p => p.Image).ToList();
        var photo = device.ArtworkImage!;
        device.ChangeLookCommand.Execute("b");
        Assert.All(parts, b => Assert.ThrowsAny<Exception>(() => _ = b.PixelSize));
        Assert.ThrowsAny<Exception>(() => _ = photo.PixelSize);

        var second = device.ArtworkImage!;
        device.ChangeLookCommand.Execute("unknown.single");
        Assert.ThrowsAny<Exception>(() => _ = second.PixelSize);
    }
}
