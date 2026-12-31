using System.Text.RegularExpressions;

namespace Samaat.Core.Diagnostics;

/// <summary>
/// Removes what identifies a person or a place from report text: the device half of Bluetooth addresses, the computer
/// and user names, and local network addresses. Model names, vendor and product ids, service UUIDs and firmware
/// versions stay, because they are what makes a report useful.
/// </summary>
public static partial class DiagnosticRedactor
{
    public static string Redact(string text, string? computerName = null, string? userProfile = null, string? userName = null)
    {
        computerName ??= Environment.MachineName;
        userName ??= Environment.UserName;
        userProfile ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (userProfile.Length > 3)
        {
            text = text.Replace(userProfile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        }

        text = UserFolder().Replace(text, "${root}<user>");
        // The first three bytes name the chip vendor and help identify a model; the last three name the unit.
        text = Address().Replace(text, "$1$2$3$2$4$2xx$2xx$2xx");
        text = AddressInDeviceId().Replace(text, "$1$2xxxxxx");
        text = PrivateAddress().Replace(text, "<ip>");
        text = LinkLocalAddress().Replace(text, "<ip>");
        text = RemoveName(text, computerName, "<computer>");
        return RemoveName(text, userName, "<user>");
    }

    // A one or two letter name would eat ordinary words.
    private static string RemoveName(string text, string name, string replacement) => name.Length < 3 ? text
        : Regex.Replace(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}])", replacement,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    [GeneratedRegex(@"(?<root>[A-Za-z]:\\Users\\|/home/|/Users/)[^\\/\s""']+", RegexOptions.CultureInvariant)]
    private static partial Regex UserFolder();

    [GeneratedRegex(@"([0-9A-Fa-f]{2})([:-])([0-9A-Fa-f]{2})\2([0-9A-Fa-f]{2})\2[0-9A-Fa-f]{2}\2[0-9A-Fa-f]{2}\2[0-9A-Fa-f]{2}", RegexOptions.CultureInvariant)]
    private static partial Regex Address();

    // Windows device instance ids carry the address as 12 bare hex digits. Only after "_" or "&": a 12-digit
    // group after "-" is how a service UUID ends, and those must survive.
    [GeneratedRegex(@"([_&])([0-9A-Fa-f]{6})[0-9A-Fa-f]{6}(?![0-9A-Fa-f])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddressInDeviceId();

    [GeneratedRegex(@"(?<![\d.])(?:10\.\d{1,3}|192\.168|169\.254|172\.(?:1[6-9]|2\d|3[01]))\.\d{1,3}\.\d{1,3}(?![\d.])(?::\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex PrivateAddress();

    [GeneratedRegex(@"fe80:[0-9a-f:]+(?:%\w+)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LinkLocalAddress();
}
