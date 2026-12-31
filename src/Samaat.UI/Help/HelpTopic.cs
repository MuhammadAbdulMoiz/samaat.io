namespace Samaat.UI.Help;

[Flags]
public enum HelpFor
{
    Computer = 1,
    /// <summary>An Android phone.</summary>
    Phone = 2,
    /// <summary>Apple lets apps see and do less, so some answers differ.</summary>
    IPhone = 4,
    Phones = Phone | IPhone,
    All = Computer | Phones,
}

/// <summary>One question people ask, and its answer in a few plain sentences.</summary>
/// <param name="Words">Other words someone might search with.</param>
/// <param name="Soon">The answer in a build without the phone link, where it is still coming.</param>
public sealed record HelpTopic(string Question, string Answer, string Words, HelpFor For = HelpFor.All, string? Soon = null)
{
    public bool Matches(string word) => Has(Question, word) || Has(Answer, word) || Has(Words, word);

    internal static bool Has(string text, string word) =>
        System.Globalization.CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, word,
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
}

/// <summary>The help both apps show. One list, so the answers can't drift apart.</summary>
public static class HelpTopics
{
    private static readonly HelpTopic[] All =
    [
        new("My earbuds aren't listed", "Pair them in Windows first: Bluetooth settings, then Add device. Samaat lists what Windows has paired. If they're paired but not connected, choose All paired under the filter above the list.",
            "missing find add pair new empty detect", HelpFor.Computer),
        new("My earbuds aren't listed", "Pair them in your phone's Bluetooth settings first. Samaat lists what the phone has paired. Then pull them out of the case and come back here.",
            "missing find add pair new empty detect", HelpFor.Phone),
        new("My earbuds aren't listed", "Pair them with your iPhone first: Settings, then Bluetooth. Then connect them while Samaat is open. Apple tells apps only about earbuds in use, so the others can't be listed.",
            "missing find add pair new empty detect", HelpFor.IPhone),
        new("Why does a level show a dash?", "The earbuds haven't sent that level, or this model never does. Many report the case only while its lid is open. Samaat doesn't guess, so it shows a dash.",
            "battery percent unknown case blank – -"),
        new("Why is only one battery level shown?", "Some earbuds and every headset report one level for the whole device. Each bud and the case show up when Samaat knows the model's own language.",
            "battery left right case single lowest"),
        new("Can I see my earbuds from the other side?", "Yes. On Overview, drag them to the left or right, or press the turn button beside them. With the keyboard, Left and Right turn them and Home shows the front again. Earbuds Samaat doesn't know, and your own photo, don't turn.",
            "rotate turn spin 3d model picture drag angle", HelpFor.Computer),
        new("Can I see my earbuds from the other side?", "Yes. On their page, drag them to the left or right, or tap the turn button above them. Earbuds Samaat doesn't know, and your own photo, don't turn.",
            "rotate turn spin 3d model picture drag swipe angle", HelpFor.Phones),
        new("Why is one of my earbuds in the case on Overview?", "Your earbuds say that this one is charging, in the case or not connected, and its level is still under its ring. It comes out when it connects. Not every model tells Samaat where each earbud is; those always stand beside their case.",
            "left right bud inside box case missing one placement", HelpFor.Computer),
        new("How does Samaat know the time left?", "It watches how fast the level falls while you listen and works out the rest. It needs about 20 minutes first, and it's a guess: louder sound and noise cancelling use more.",
            "battery hours minutes remaining estimate", HelpFor.Computer),
        new("What do the noise modes do?", "Cancelling quiets the world around you. Transparency lets it in, so you can hear a voice or a car. Adaptive changes by itself with the noise. Off uses the least battery.",
            "anc ambient hear through quiet mode"),
        new("Why can't I change the noise mode?", "The earbuds have to be connected to this device, and Samaat has to know the model. If it doesn't, the page says so. The button on the earbuds always works.",
            "anc grey disabled unavailable not supported"),
        new("What does \"Not tried on a real pair yet\" mean?", "Samaat has the commands for this model, but nobody has told us how it went on a real pair. It should work. If it doesn't, the button on the earbuds still does.",
            "unverified new model test"),
        new("How do I disconnect my earbuds?", "On their page, press Connected under their name, then Disconnect. They stay paired, and a Connect button shows up in the same place. Where Windows has no switch for a device, you'll find a button to Bluetooth settings there.",
            "disconnect connect unlink stop free release bluetooth", HelpFor.Computer),
        new("How do I disconnect my earbuds?", "On their page, tap Connected under them, then Disconnect. They stay paired, and a Connect button shows up in the same place. Most phones keep the last step to themselves; Samaat then opens Bluetooth settings for you.",
            "disconnect connect unlink stop free release bluetooth", HelpFor.Phone),
        new("How do I disconnect my earbuds?", "Only you can, on an iPhone. Open Control Centre, touch and hold the Bluetooth button and tap your earbuds. They stay paired. Tapping Connected on their page shows these steps too.",
            "disconnect connect unlink stop free release bluetooth", HelpFor.IPhone),
        new("Can my earbuds play from two devices?", "Yes, if they have multipoint: a phone and a computer stay connected at once, and the one that plays is heard. Turn it on under Links when your earbuds let Samaat change it.",
            "multipoint two dual connect switch links", HelpFor.Computer),
        new("Can my earbuds play from two devices?", "Yes, if they have multipoint: this phone and a computer stay connected at once, and the one that plays is heard. You find it under Devices on their page when your earbuds let Samaat change it.",
            "multipoint two dual connect switch links", HelpFor.Phones),
        new("How do I move earbuds to my phone?", "Pair the phone once: Settings, Phone, Pair a phone, then the Computer tab in Samaat on the phone. After that, Links has a button that moves them there and back.",
            "handoff switch android transfer", HelpFor.Computer,
            Soon: "That's coming soon. Until then, disconnect them here and connect them in the phone's Bluetooth settings."),
        new("How do I move earbuds to my computer?", "Pair the computer once in the Computer tab. After that, the page of your earbuds has a button that moves them there and back.",
            "handoff switch pc laptop windows transfer", HelpFor.Phone),
        new("How do I move earbuds to my computer?", "Pair the computer once in the Computer tab. After that, the page of your earbuds has a button that moves them there and back. Keep Samaat open meanwhile: only you can connect or disconnect earbuds on an iPhone, so Samaat asks for a tap.",
            "handoff switch pc laptop windows transfer", HelpFor.IPhone),
        new("Is there a quicker way to connect?", "Yes. On the list, swipe the picture of your earbuds to the left and let go. That connects them, or disconnects them if they're connected.",
            "swipe fast connect disconnect gesture list", HelpFor.Phone),
        new("Can two people listen at once?", "Yes. Open Sound, then Share audio, and switch on the other output. Most computers manage two headsets.",
            "share audio friend both headphones together output", HelpFor.Computer),
        new("How do I get fewer battery warnings?", "In Settings, under Battery alerts, choose the levels Samaat warns at and whether the case counts. System notifications have their own switch.",
            "alert notification low quiet stop"),
        new("Can I turn off the animations?", "Yes: Settings, Look, Reduce motion. Samaat starts with what your device is set to.",
            "motion movement accessibility"),
        new("What does Samaat know about me?", "Nothing leaves your devices. There is no account, no advertising and nothing sent over the internet. Settings and a small log stay in Samaat's own folder.",
            "privacy data tracking internet account"),
        new("Something doesn't work", "Open Diagnostics on the page of your earbuds and choose Copy report. Paste it into an issue on GitHub; Source code in About leads there. Take out names or addresses you don't want to share.",
            "bug problem error report broken contact support feedback"),
    ];

    /// <param name="phoneLink">False in a build without the phone link, so no answer describes what isn't there.</param>
    public static IReadOnlyList<HelpTopic> For(HelpFor app, bool phoneLink = true) =>
        [.. All.Where(t => t.For.HasFlag(app)).Select(t => !phoneLink && t.Soon is { } soon ? t with { Answer = soon } : t)];

    /// <summary>Topics that have every word of the search; the ones with it in the question first.</summary>
    public static IReadOnlyList<HelpTopic> Search(IEnumerable<HelpTopic> topics, string? text)
    {
        var words = (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return [.. topics.Where(t => words.All(t.Matches)).OrderBy(t => words.All(w => HelpTopic.Has(t.Question, w)) ? 0 : 1)];
    }
}
