using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Workflows;

/// <summary>
/// Rebuilds the damaged shards of a set, so that it can survive new losses.
/// </summary>
public static class FileRepairer
{
    /// <summary>
    /// Returns the indices of the rebuilt shards. They are put in place only when all of
    /// them are complete and the data has the SHA-256 of the original.
    /// </summary>
    /// <exception cref="InvalidOperationException">Too much is damaged.</exception>
    /// <exception cref="InvalidDataException">The good shards do not match each other or the original.</exception>
    /// <exception cref="IOException">A damaged shard is a link, or a file cannot be read or written.</exception>
    public static async Task<int[]> RepairAsync(string shardDirectory, CancellationToken cancellationToken = default)
    {
        var set = await ShardSet.OpenAsync(shardDirectory, cancellationToken);
        var stagingDirectory = TemporaryFiles.CreatePath(shardDirectory);
        try
        {
            int[] damagedShards;

            // Windows cannot replace a file that is open, so the set is closed first.
            using (set)
            {
                damagedShards = await FindDamagedShardsAsync(set, shardDirectory, cancellationToken);
                if (damagedShards.Length == 0)
                {
                    return damagedShards;
                }

                Directory.CreateDirectory(stagingDirectory);
                await WriteShardsAsync(set, stagingDirectory, damagedShards, cancellationToken);
            }

            foreach (var index in damagedShards)
            {
                ReplaceShard(stagingDirectory, shardDirectory, index);
            }

            return damagedShards;
        }
        finally
        {
            TemporaryFiles.TryDelete(stagingDirectory);
        }
    }

    private static async Task<int[]> FindDamagedShardsAsync(
        ShardSet set,
        string shardDirectory,
        CancellationToken cancellationToken)
    {
        set.ThrowIfNotRecoverable();

        var report = await ShardInspector.InspectAsync(set, cancellationToken);
        if (report.IsRecoverable is false)
        {
            throw new InvalidOperationException(
                $"{report.UnrecoverableStripes} part(s) of the file have too many damaged chunks.");
        }

        if (report.IsConsistent is false)
        {
            throw new InvalidDataException("The parity does not match the data. No shard was replaced.");
        }

        foreach (var index in report.DamagedShards)
        {
            ThrowIfLink(ShardDirectory.ShardPath(shardDirectory, index));
        }

        return report.DamagedShards;
    }

    private static void ThrowIfLink(string path)
    {
        // Replacing it would put the shard on this disk, next to the others.
        if (new FileInfo(path).LinkTarget is { } target)
        {
            throw new IOException(
                $"'{path}' is damaged and a link to '{target}'. Delete the link to rebuild the shard in this directory.");
        }
    }

    private static void ReplaceShard(string stagingDirectory, string shardDirectory, int index)
    {
        var rebuiltPath = ShardDirectory.ShardPath(stagingDirectory, index);
        var shardPath = ShardDirectory.ShardPath(shardDirectory, index);
        try
        {
            File.Move(rebuiltPath, shardPath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The shards before this one are good now, so another repair does the rest.
            throw new IOException(
                $"Cannot replace '{shardPath}'. It may be in use or protected. Run 'repair' again afterward.",
                exception);
        }
    }

    private static async Task WriteShardsAsync(
        ShardSet set,
        string directory,
        int[] shardIndices,
        CancellationToken cancellationToken)
    {
        var metadata = set.Metadata;
        var codec = new ReedSolomonCodec(metadata.DataShards, metadata.ParityShards);
        using var restoredData = new RestoredData(metadata);

        await using var writers = new ShardWriterGroup(directory, shardIndices, metadata.ChunkSize);
        await foreach (var stripe in set.ReadStripesAsync(wantedChunks: metadata.TotalShards, cancellationToken))
        {
            restoredData.ThrowIfNotRecoverable(stripe.GoodChunks);
            stripe.Rebuild(codec, metadata.TotalShards);
            await restoredData.ProcessAsync(stripe, _ => writers.WriteAsync(stripe, cancellationToken));
        }

        restoredData.ThrowIfIncomplete();
        if (Hashing.AreEqual(restoredData.GetSha256(), metadata.Sha256) is false)
        {
            throw new InvalidDataException("The shards do not contain the original data. No shard was replaced.");
        }

        await writers.CompleteAsync(metadata, cancellationToken);
    }
}
