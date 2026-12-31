using System.Text.Json;
using System.Text.RegularExpressions;

namespace Samaat.Core.Profiles;

/// <summary>What must hold for a device to be this model. Unset fields are not checked; see docs/PLAN.md §4.3.</summary>
public sealed record ProfileMatch(int? Vid, int? Pid, IReadOnlyList<Guid> SdpUuids, Regex? NamePattern)
{
    /// <summary>How many fields are specified; more specific profiles win.</summary>
    public int Specificity => (Vid is null ? 0 : 1) + (Pid is null ? 0 : 1) + (SdpUuids.Count > 0 ? 1 : 0) + (NamePattern is null ? 0 : 1);
}

/// <summary>
/// A known model. <paramref name="Shape"/> is the file that says how it's made (tools/pictures/recipes.py), for drawing it
/// in 3D, and <paramref name="ShapeLook"/> the colour to draw it in: a <see cref="ProfileColour.Key"/>, or "" for its first.
/// </summary>
public sealed record DeviceProfile(
    string Id,
    string DisplayName,
    ProfileMatch Match,
    string? Adapter,
    JsonElement? Features,
    IReadOnlyList<string> VerifiedFirmware,
    string? Notes,
    string? Image = null,
    ProfilePartImages? PartImages = null,
    string? Maker = null,
    IReadOnlyList<ProfileColour>? Colours = null,
    string? Shape = null,
    string ShapeLook = "");

/// <summary>
/// One colour a model is sold in, with the maker's name for it and its pictures. <paramref name="Key"/> is what a saved choice
/// holds, so it stays the same when the list is reordered. <paramref name="Swatch"/> is the body's colour, "#rrggbb".
/// </summary>
public sealed record ProfileColour(string Key, string Name, string Swatch, string Image, ProfilePartImages? PartImages);

/// <summary>Separate photos of the left bud, right bud and case, shown with their own battery levels.</summary>
public sealed record ProfilePartImages(string Left, string Right, string Case);
