using System.Buffers;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Turns names that come from elsewhere into names that are valid on every system.
/// </summary>
public static class FileNames
{
    private const char Replacement = '_';

    // Windows rejects these. Unix allows most of them, but a shard set encoded
    // there can be decoded on Windows.
    private static readonly IEnumerable<char> ControlCharacters = Enumerable.Range(0, ' ')
        .Select(code => (char)code);

    private static readonly SearchValues<char> NotPortable = SearchValues.Create(
        [.. "<>:\"/\\|?*", .. ControlCharacters]);

    /// <summary>
    /// Replaces every character that some system does not allow in a file name.
    /// </summary>
    public static string ToPortable(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Replacement.ToString();
        }

        var portableCharacters = name.Select(
            character => NotPortable.Contains(character) ? Replacement : character);

        return string.Concat(portableCharacters);
    }

    /// <summary>
    /// The portable file name at the end of a path from an untrusted source, or
    /// null when there is none. The result never contains a directory.
    /// </summary>
    public static string? FromUntrustedPath(string? path)
    {
        var name = path?[(path.LastIndexOfAny(['/', '\\']) + 1)..];

        if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
        {
            return null;
        }

        return ToPortable(name);
    }
}
