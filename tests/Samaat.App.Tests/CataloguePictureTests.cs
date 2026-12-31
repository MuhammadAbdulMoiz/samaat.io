using Avalonia.Media;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.Profiles;
using SkiaSharp;

namespace Samaat.App.Tests;

/// <summary>The pictures that ship with the models, as they arrive next to the app.</summary>
public class CataloguePictureTests
{
    private static readonly string Devices = Path.Combine(AppContext.BaseDirectory, "devices");
    private static readonly DeviceProfileDb Db = DeviceProfileDb.Load(Devices);

    private static IEnumerable<string> PicturesOf(DeviceProfile p) =>
        new[] { (Image: p.Image!, Parts: p.PartImages) }.Concat(p.Colours?.Select(c => (c.Image, Parts: c.PartImages)) ?? [])
            .SelectMany(s => new[] { s.Image, s.Parts?.Left, s.Parts?.Right, s.Parts?.Case }).OfType<string>();

    [Fact]
    public void EveryModelHasItsOwnPicture()
    {
        Assert.Empty(Db.Errors);
        Assert.Equal([], Db.Profiles.Where(p => p.Image is null).Select(p => p.Id));
        Assert.Equal([], Db.Profiles.Where(p => p.Maker is null).Select(p => p.Id)); // the menu groups by it

        var shared = Db.Profiles.SelectMany(p => PicturesOf(p).Distinct().Select(path => (p.Id, path))).GroupBy(x => x.path).Where(g => g.Count() > 1);
        Assert.Equal([], shared.Select(g => g.Key));
    }

    [Fact]
    public void EveryColour_HasAllThePiecesOfItsModel_AndADotToPickItBy()
    {
        foreach (var p in Db.Profiles.Where(p => p.Colours is not null))
        {
            Assert.All(p.Colours!, c => Assert.True(Color.TryParse(c.Swatch, out _) && (c.PartImages is null) == (p.PartImages is null), $"{p.Id} {c.Name}"));
            Assert.Equal(p.Image, p.Colours![0].Image);
            Assert.Equal(p.Colours.Count, p.Colours.Select(c => c.Image).Distinct().Count());
        }
    }

    /// <summary>The set is part of every download, so each file stays small and none is left behind.</summary>
    [Fact]
    public void Drawings_AreSmall_AndAllInUse()
    {
        var used = Db.Profiles.SelectMany(PicturesOf).ToHashSet(StringComparer.Ordinal);
        var files = Directory.GetFiles(Devices, "*.webp", SearchOption.AllDirectories);
        Assert.Equal([], files.Where(f => !used.Contains(f)).Select(Path.GetFileName));
        foreach (var file in files)
        {
            using var codec = SKCodec.Create(file);
            Assert.NotNull(codec);
            Assert.True(codec.Info.Width <= 512 && codec.Info.Height <= 512 && new FileInfo(file).Length < 60_000, Path.GetFileName(file));
        }
    }

    /// <summary>A model that Samaat only has a picture of says so, and never takes the place of one it can control.</summary>
    [Fact]
    public void PictureOnlyModels_ClaimNothing_AndMatchOnlyThemselves()
    {
        static bool IsPictureOnly(DeviceProfile p) => p.Notes!.StartsWith("Samaat shows its picture", StringComparison.Ordinal);
        var catalog = DeviceCatalog.FromDirectory(Devices).Entries.ToDictionary(e => e.Id);
        var only = Db.Profiles.Where(IsPictureOnly).ToList();
        Assert.True(only.Count > 30);
        Assert.All(only, p =>
        {
            Assert.True(catalog[p.Id] is { Driver: "none", Features.Count: 0, Verified: false }, p.Id);
            Assert.Contains("don't work for this model yet", p.Notes!, StringComparison.Ordinal);
            Assert.Equal(p.Id, Db.Match(new DeviceIdentity("id", p.DisplayName))?.Id);
        });
        foreach (var known in Db.Profiles.Where(p => !IsPictureOnly(p)))
        {
            Assert.False(Db.Match(new DeviceIdentity("id", known.DisplayName)) is { } match && IsPictureOnly(match), known.Id);
        }
    }
}
