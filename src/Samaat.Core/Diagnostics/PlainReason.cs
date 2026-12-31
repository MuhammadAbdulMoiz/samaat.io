using System.Runtime.InteropServices;

namespace Samaat.Core.Diagnostics;

/// <summary>
/// Why something failed, in words for the screen. What the system says about an exception (codes, type names, paths) goes
/// to the log, never to a person.
/// </summary>
public static class PlainReason
{
    /// <summary>For a sentence of its own, or null when all there is to say is that it failed.</summary>
    public static string? Of(Exception error) => error switch
    {
        UnauthorizedAccessException => "access was refused",
        IOException { HResult: unchecked((int)0x80070070) or unchecked((int)0x80070027) or 28 } => "the disk is full",
        FileNotFoundException or DirectoryNotFoundException => "the file or folder is gone",
        IOException => "the file is in use or can't be reached",
        ExternalException or OperationCanceledException or ArgumentException or NullReferenceException => null,
        // Thrown by Samaat's own code with words meant for the screen ("no default output").
        InvalidOperationException or NotSupportedException when IsPlain(error.Message) => error.Message.TrimEnd('.'),
        _ => null,
    };

    /// <summary>"Settings couldn't be saved: the disk is full." or, without a reason, "Settings couldn't be saved."</summary>
    public static string Say(string what, Exception error) => Of(error) is { } reason ? $"{what}: {reason}." : $"{what}.";

    private static bool IsPlain(string message) =>
        message.Length is > 0 and <= 160 && !message.Contains("0x", StringComparison.OrdinalIgnoreCase)
        && !message.Contains("Exception", StringComparison.Ordinal) && !message.Contains('\'');
}
