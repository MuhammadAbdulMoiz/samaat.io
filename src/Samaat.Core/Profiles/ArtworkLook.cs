namespace Samaat.Core.Profiles;

/// <summary>What the hero artwork shows: a model photo, the split part photos, one of the two "?" looks, or the person's own picture.</summary>
public enum LookKind { Photo, PartsPhoto, UnknownSingle, UnknownPieces, Own }

public sealed record ResolvedLook(LookKind Kind, DeviceProfile? Profile = null, string? OwnPicture = null)
{
    /// <summary>The picture of the whole device; null for the two "?" looks.</summary>
    public string? Image => OwnPicture ?? Profile?.Image;
}

/// <summary>
/// One entry of the "Change look" menu. <paramref name="Key"/> is what is saved when it's picked, or one of
/// <see cref="ArtworkLook.ChooseOwn"/> and <see cref="ArtworkLook.RemoveOwn"/>; a group has <paramref name="Entries"/> and no key.
/// <paramref name="Swatch"/> is the colour ("#rrggbb") of the dot before a colour's name.
/// </summary>
public sealed record LookEntry(string? Key, string Label, bool IsSelected, string? Swatch = null, IReadOnlyList<LookEntry>? Entries = null);

/// <summary>Picks the hero artwork for a device. Shared by the desktop and the phone, so both draw a device the same way.</summary>
public static class ArtworkLook
{
    public const string Automatic = "auto";
    public const string UnknownSingle = "unknown.single";
    public const string UnknownPieces = "unknown.pieces";

    /// <summary>The person's own picture of this device.</summary>
    public const string Own = "own";

    /// <summary>Menu entries that do something first instead of being saved.</summary>
    public const string ChooseOwn = "own.choose", RemoveOwn = "own.remove";

    /// <summary>
    /// <paramref name="choice"/> is "auto" (or null), "own", one of the unknown keys, or a profile id, with "#" and a colour's key
    /// after it for another colour than the model's first. A photo needs the profile's full photo;
    /// its part photos are used only with it and when each bud is reported. A choice that names no usable model, or an own picture
    /// (<paramref name="ownPicture"/>) that's gone, acts as Automatic.
    /// </summary>
    public static ResolvedLook Resolve(string? choice, DeviceProfile? matched, IReadOnlyList<DeviceProfile> profiles, bool reportsBuds, string? ownPicture = null)
    {
        switch (choice)
        {
            case UnknownSingle:
                return new ResolvedLook(LookKind.UnknownSingle);
            case UnknownPieces:
                return new ResolvedLook(LookKind.UnknownPieces);
            case Own when ownPicture is not null:
                return new ResolvedLook(LookKind.Own, OwnPicture: ownPicture);
        }

        var profile = Chosen(choice, profiles).Profile ?? (matched?.Image is not null ? matched : null);
        return profile is null
            ? new ResolvedLook(reportsBuds ? LookKind.UnknownPieces : LookKind.UnknownSingle)
            : new ResolvedLook(reportsBuds && profile.PartImages is not null ? LookKind.PartsPhoto : LookKind.Photo, profile);
    }

    /// <summary>The key a choice is shown under in the "Change look" menu: the choice when it's usable, else "auto".</summary>
    public static string MenuKey(string? choice, IReadOnlyList<DeviceProfile> profiles, bool hasOwn = false) =>
        choice is UnknownSingle or UnknownPieces || (choice == Own && hasOwn) ? choice! : Chosen(choice, profiles).Key;

    /// <summary>
    /// The "Change look" menu, one entry marked: Automatic, the colours of the model on show, the person's own picture, the two
    /// "?" looks, and then every other model with a picture under its maker, since hundreds are too many for one list.
    /// </summary>
    public static IReadOnlyList<LookEntry> Menu(string? choice, DeviceProfile? matched, IReadOnlyList<DeviceProfile> profiles, bool hasOwn)
    {
        var key = MenuKey(choice, profiles, hasOwn);
        var shown = key is UnknownSingle or UnknownPieces or Own ? null : Chosen(choice, profiles).Profile ?? matched;
        LookEntry Entry(string k, string label, string? swatch = null) => new(k, label, k == key, swatch);
        LookEntry Group(string label, IReadOnlyList<LookEntry> entries) => new(null, label, entries.Any(e => e.IsSelected), Entries: entries);

        // In the maker's list a model stands for all its colours
        LookEntry Model(DeviceProfile p) => new(p.Id, p.DisplayName, key.Split('#')[0] == p.Id);
        var models = profiles.Where(p => p.Image is not null).OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        IReadOnlyList<LookEntry> makers =
        [
            .. models.Where(p => p.Maker is not null).GroupBy(p => p.Maker!, StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(g => Group(g.Key, [.. g.Select(Model)])),
            .. models.Where(p => p.Maker is null).Select(Model),
        ];
        return
        [
            Entry(Automatic, "Automatic"),
            .. shown?.Colours?.Select((c, i) => Entry(i == 0 ? shown.Id : $"{shown.Id}#{c.Key}", c.Name, c.Swatch)) ?? [],
            .. hasOwn
                ? new[] { Entry(Own, "Your photo"), new LookEntry(ChooseOwn, "Choose another photo…", false), new LookEntry(RemoveOwn, "Remove your photo", false) }
                : [new LookEntry(ChooseOwn, "Your own photo…", false)],
            Entry(UnknownSingle, "Unknown · single"),
            Entry(UnknownPieces, "Unknown · separate pieces"),
            .. makers.Count > 0 ? new[] { Group("Another model", makers) } : [],
        ];
    }

    /// <summary>The model a choice names, with the pictures of the colour it names; a colour that's gone leaves the model's first.</summary>
    private static (string Key, DeviceProfile? Profile) Chosen(string? choice, IReadOnlyList<DeviceProfile> profiles)
    {
        var parts = (choice ?? Automatic).Split('#', 2);
        if (profiles.FirstOrDefault(p => p.Id == parts[0] && p.Image is not null) is not { } profile)
        {
            return (Automatic, null);
        }

        return parts.Length == 2 && profile.Colours?.Skip(1).FirstOrDefault(c => c.Key == parts[1]) is { } colour
            ? (choice!, profile with { Image = colour.Image, PartImages = colour.PartImages, ShapeLook = colour.Key })
            : (profile.Id, profile);
    }
}
