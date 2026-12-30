using System.Globalization;
using System.Text;

namespace Samaat.Handoff.Protocol;

/// <summary>
/// Makes words that came from another device safe to store and show: one line, no control characters, no direction
/// overrides that could make a name read as another one, and never longer than a screen can hold.
/// </summary>
public static class PeerText
{
    /// <summary>Longest name taken from another device; longer ones are cut.</summary>
    public const int MaxName = 64;

    /// <summary>Longest message (a refusal, a move's progress) taken from another device; longer ones are cut.</summary>
    public const int MaxMessage = 300;

    /// <summary>Most earbuds one device may list. Far above what a phone or computer pairs with.</summary>
    public const int MaxDevices = 200;

    /// <summary>A device's or person-given name, or <paramref name="fallback"/> when nothing readable is left.</summary>
    public static string Name(string? text, string fallback = "") => Clean(text, MaxName) is { Length: > 0 } name ? name : fallback;

    /// <summary>A sentence for the screen; null stays null, so "no message" keeps meaning that.</summary>
    public static string? Message(string? text) => text is null ? null : Clean(text, MaxMessage);

    private static string Clean(string? text, int max)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        // Only look at what can end up on screen: the text may be as long as a whole frame.
        var head = text.Length > max * 4 ? text.AsSpan(0, max * 4) : text.AsSpan();
        var clean = new StringBuilder(Math.Min(head.Length, max));
        foreach (var rune in head.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                // Line breaks and tabs too: a name stays on one line.
                if (clean.Length > 0 && clean[^1] != ' ')
                {
                    clean.Append(' ');
                }
            }
            else if (!Rune.IsControl(rune) && !IsDirectionOverride(rune.Value) && rune != Rune.ReplacementChar)
            {
                clean.Append(rune.ToString());
            }
        }

        var result = clean.ToString().Trim();
        if (result.Length <= max)
        {
            return result;
        }

        // Cut between whole characters, so an emoji or an accented letter is never left half drawn.
        var end = 0;
        for (var next = 0; next < result.Length; end = next)
        {
            next += StringInfo.GetNextTextElementLength(result, next);
            if (next > max)
            {
                break;
            }
        }

        return result[..(end == 0 ? max : end)].TrimEnd();
    }

    // Embeddings, overrides and isolates (U+202A to U+202E, U+2066 to U+2069). Right-to-left names don't need them; the
    // joiners emoji and Urdu do need are left alone.
    private static bool IsDirectionOverride(int c) => c is >= 0x202A and <= 0x202E or >= 0x2066 and <= 0x2069;
}
