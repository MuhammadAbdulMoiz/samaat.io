using Samaat.Core.Profiles;

namespace Samaat.Core.Tests;

public class ArtworkLookTests
{
    private static DeviceProfile Profile(string id, string name, string? maker = null, string? image = "x.webp", IReadOnlyList<ProfileColour>? colours = null) =>
        new(id, name, new ProfileMatch(null, null, [], null), null, null, [], null, Image: image, Maker: maker, Colours: colours);

    private static readonly DeviceProfile Buds = Profile("s.buds", "Galaxy Buds", "Samsung", "buds.webp",
        [new("white", "White", "#eeeeee", "buds.webp", null), new("mint", "Mint", "#bfe3d0", "buds.mint.webp", new("l", "r", "c"))]);

    private static readonly IReadOnlyList<DeviceProfile> All =
        [Buds, Profile("s.old", "Another Galaxy", "Samsung"), Profile("b.one", "One", "Bose"), Profile("n", "No maker"), Profile("x", "No picture", "Bose", image: null)];

    [Fact]
    public void AColour_BringsItsOwnPictures()
    {
        var look = ArtworkLook.Resolve("s.buds#mint", null, All, reportsBuds: true);
        Assert.Equal((LookKind.PartsPhoto, "buds.mint.webp"), (look.Kind, look.Image));
        Assert.Equal("buds.webp", ArtworkLook.Resolve("s.buds", null, All, reportsBuds: true).Image);
    }

    [Theory]
    [InlineData("s.buds#gone", "s.buds")] // the model without that colour
    [InlineData("s.buds#", "s.buds")]
    [InlineData("s.buds#white", "s.buds")] // the first colour is the model itself
    [InlineData("s.buds#mint", "s.buds#mint")]
    [InlineData("b.one#mint", "b.one")]
    [InlineData("gone#mint", "auto")]
    [InlineData("x", "auto")]
    [InlineData("#", "auto")]
    [InlineData("", "auto")]
    [InlineData("own", "auto")] // no picture kept
    public void AChoiceThatNoLongerFits_FallsBackToTheNearest(string choice, string shown) =>
        Assert.Equal(shown, ArtworkLook.MenuKey(choice, All));

    [Fact]
    public void Menu_PutsTheColoursOfTheShownModelFirst_AndTheOthersUnderTheirMakers()
    {
        var menu = ArtworkLook.Menu(null, Buds, All, hasOwn: false);

        Assert.Equal(["Automatic", "White", "Mint", "Your own photo…", "Unknown · single", "Unknown · separate pieces", "Another model"], menu.Select(e => e.Label));
        Assert.Equal(["Bose", "Samsung", "No maker"], menu[^1].Entries!.Select(e => e.Label));
        Assert.Equal(["Another Galaxy", "Galaxy Buds"], menu[^1].Entries![1].Entries!.Select(e => e.Label));
        Assert.Equal(["Automatic"], menu.Where(e => e.IsSelected).Select(e => e.Label));
        Assert.Equal(("s.buds#mint", "#bfe3d0"), (menu[2].Key, menu[2].Swatch));
    }

    [Fact]
    public void Menu_MarksAColour_AndTheModelItBelongsTo()
    {
        var menu = ArtworkLook.Menu("s.buds#mint", All[2], All, hasOwn: false);

        Assert.Equal(["Mint", "Another model"], menu.Where(e => e.IsSelected).Select(e => e.Label));
        Assert.True(menu[^1].Entries!.Single(e => e.Label == "Samsung").Entries!.Single(e => e.Key == "s.buds").IsSelected);
    }

    [Fact]
    public void Menu_OffersToChangeOrRemoveAnOwnPicture()
    {
        var menu = ArtworkLook.Menu("own", Buds, All, hasOwn: true);

        Assert.Equal(["Automatic", "Your photo", "Choose another photo…", "Remove your photo"], menu.Take(4).Select(e => e.Label));
        Assert.Equal(["own"], menu.Where(e => e.IsSelected).Select(e => e.Key));
        Assert.Equal((LookKind.Own, "me.webp"), (ArtworkLook.Resolve("own", Buds, All, true, "me.webp").Kind, ArtworkLook.Resolve("own", Buds, All, true, "me.webp").Image));
        Assert.Equal("buds.webp", ArtworkLook.Resolve("own", Buds, All, true).Image); // the file is gone: automatic
    }
}
