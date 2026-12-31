namespace Samaat.App.Features.Help;

/// <summary>What one version added, newest thing people notice first.</summary>
public sealed record Release(string Version, IReadOnlyList<string> Notes)
{
    public string Title => "Version " + Version;
}

/// <summary>
/// What each version added, newest first: the What's new page shows it, and the Microsoft Store text is the same list.
/// A new version puts its entry on top; a test fails while it is missing.
/// </summary>
public static class ReleaseNotes
{
    public static IReadOnlyList<Release> All { get; } =
    [
        new("1.2.0",
        [
            "A new look for every screen, with your earbuds on a lit stage.",
            "Samaat knows more than 250 earbud and headphone models, up from 30.",
            "Change the noise mode on many more models. Samaat says so when nobody has tried a model on a real pair yet.",
            "Every known model has its own picture. You can also pick a colour or use your own photo.",
            "The icon next to the clock shows your earbuds' battery and whether they're charging.",
            "See the battery over the last hours, and about how much time is left.",
            "Keyboard shortcuts, and a Help page with search. Press F1.",
            "Copy report leaves out full Bluetooth addresses, and your name and your computer's.",
            "Clearer messages when something goes wrong, and many fixes.",
        ]),
    ];
}
