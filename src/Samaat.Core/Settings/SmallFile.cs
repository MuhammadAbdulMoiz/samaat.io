namespace Samaat.Core.Settings;

/// <summary>Reads Samaat's own files, which are small. One that isn't was damaged or put there by something else.</summary>
public static class SmallFile
{
    public const long Most = 8 * 1024 * 1024;

    /// <exception cref="InvalidDataException">The file is larger than <see cref="Most"/>.</exception>
    public static string ReadAllText(string path) =>
        new FileInfo(path).Length <= Most ? File.ReadAllText(path) : throw new InvalidDataException("The file is far larger than Samaat ever writes.");
}
