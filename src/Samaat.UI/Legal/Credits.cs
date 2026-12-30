namespace Samaat.UI.Legal;

public sealed record Credit(string Name, string What);

/// <summary>Whose work is inside Samaat, for About. The full licences are in THIRD_PARTY_NOTICES.md, which both apps carry.</summary>
public static class Credits
{
    public static Uri NoticesUri { get; } = new("https://github.com/MuhammadAbdulMoiz/samaat.io/blob/main/THIRD_PARTY_NOTICES.md");

    public static IReadOnlyList<Credit> All { get; } =
    [
        new("GalaxyBudsClient, OpenSCQ30, BudsLink, QuickBuds, OpenFreebuds and over 20 others", "How each brand's earbuds talk"),
        new("Avalonia", "The windows and controls"),
        new("Skia, SkiaSharp, HarfBuzz and ANGLE", "Drawing and text"),
        new(".NET and the Community Toolkit, by Microsoft and the .NET Foundation", "What the app runs on"),
        new("NAudio, by Mark Heath", "Sharing sound on Windows"),
        new("Fluent UI System Icons, by Microsoft", "The icons"),
        new("Archivo, by Omnibus-Type, and Inter, by Rasmus Andersson", "The typefaces"),
    ];
}
