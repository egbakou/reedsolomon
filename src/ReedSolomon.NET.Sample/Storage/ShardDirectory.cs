using System.Globalization;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// The files of a shard set: one per shard, named <c>shard.NN</c>.
/// </summary>
internal static class ShardDirectory
{
    private const string NamePrefix = "shard.";

    public static string ShardPath(string directory, int index)
        => Path.Combine(directory, $"{NamePrefix}{index:D2}");

    /// <summary>
    /// The files in a directory that have the name of a shard.
    /// </summary>
    public static IEnumerable<(int Index, string Path)> Enumerate(string directory)
    {
        foreach (var path in Directory.EnumerateFiles(directory, $"{NamePrefix}*"))
        {
            if (TryGetIndex(path, out var index))
            {
                yield return (index, path);
            }
        }
    }

    public static bool HasShardName(string path)
        => TryGetIndex(path, out _);

    /// <summary>
    /// The file that the path leads to, after any links. Only for checks: .NET can
    /// resolve a relative link differently from the system, so open the path itself.
    /// </summary>
    public static FileInfo FollowLinks(string path)
    {
        var fullPath = Path.GetFullPath(path);

        return File.ResolveLinkTarget(fullPath, returnFinalTarget: true) as FileInfo ?? new FileInfo(fullPath);
    }

    private static bool TryGetIndex(string path, out int index)
    {
        var name = Path.GetFileName(path);
        index = -1;

        // Windows and macOS find the same file with other capital letters.
        return name.StartsWith(NamePrefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name.AsSpan(NamePrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out index)
            && name.Length == ShardPath(directory: string.Empty, index).Length;
    }
}
