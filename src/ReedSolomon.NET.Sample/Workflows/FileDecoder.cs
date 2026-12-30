using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Workflows;

/// <summary>
/// Restores a file from the chunks that are still good.
/// </summary>
/// <remarks>
/// It does not use <see cref="ReedSolomonCodec.DecodeAsync"/>, which has to know the lost shards
/// before it starts. Here, a shard with a damaged chunk is still used for its other chunks.
/// </remarks>
public static class FileDecoder
{
    /// <summary>
    /// The output file is replaced only when the restored data has the SHA-256 of the original.
    /// </summary>
    /// <param name="shardDirectory">Directory with the shards.</param>
    /// <param name="outputFile">The file to write, or null for the original filename in the shard directory.</param>
    /// <param name="cancellationToken">Stops the work and leaves the output file as it was.</param>
    public static async Task<DecodeResult> DecodeAsync(
        string shardDirectory,
        string? outputFile = null,
        CancellationToken cancellationToken = default)
    {
        using var set = await ShardSet.OpenAsync(shardDirectory, cancellationToken);
        set.ThrowIfNotRecoverable();

        outputFile ??= Path.Combine(shardDirectory, set.Metadata.OriginalFileName);
        var outputPath = Path.GetFullPath(outputFile);
        var outputDirectory = Path.GetDirectoryName(outputPath)!;
        Directory.CreateDirectory(outputDirectory);

        var temporaryPath = TemporaryFiles.CreatePath(outputDirectory);
        try
        {
            long rebuiltChunks;
            string recoveredHash;
            await using (var temporaryFile = File.Create(temporaryPath))
            {
                ThrowIfShardWouldBeReplaced(shardDirectory, temporaryPath, outputPath);

                (rebuiltChunks, recoveredHash) = await RestoreAsync(set, temporaryFile, cancellationToken);

                TemporaryFiles.FlushToDisk(temporaryFile);
            }

            cancellationToken.ThrowIfCancellationRequested();

            var integrityVerified = Hashing.AreEqual(recoveredHash, set.Metadata.Sha256);
            if (integrityVerified)
            {
                File.Move(temporaryPath, outputPath, overwrite: true);
            }

            return new DecodeResult(
                set.Metadata,
                set.States,
                rebuiltChunks,
                outputPath,
                recoveredHash,
                integrityVerified);
        }
        finally
        {
            TemporaryFiles.TryDelete(temporaryPath);
        }
    }

    private static void ThrowIfShardWouldBeReplaced(string shardDirectory, string temporaryPath, string outputPath)
    {
        // The temporary file shows whether the output is in the shard directory, even
        // when the two paths name it differently (links).
        var temporaryName = Path.GetFileName(temporaryPath);
        var pathInShardDirectory = Path.Combine(shardDirectory, temporaryName);
        if (File.Exists(pathInShardDirectory) && ShardDirectory.HasShardName(outputPath))
        {
            throw new IOException("The output must not replace a shard file.");
        }
    }

    private static async Task<(long RebuiltChunks, string Sha256)> RestoreAsync(
        ShardSet set,
        Stream destination,
        CancellationToken cancellationToken)
    {
        var metadata = set.Metadata;
        var codec = new ReedSolomonCodec(metadata.DataShards, metadata.ParityShards);
        using var restoredData = new RestoredData(metadata);
        long rebuiltChunks = 0;

        await foreach (var stripe in set.ReadStripesAsync(wantedChunks: metadata.DataShards, cancellationToken))
        {
            restoredData.ThrowIfNotRecoverable(stripe.GoodChunks);
            rebuiltChunks += stripe.Rebuild(codec, metadata.DataShards);
            await restoredData.ProcessAsync(stripe, data => WriteAsync(data, destination, cancellationToken));
        }

        restoredData.ThrowIfIncomplete();

        return (rebuiltChunks, restoredData.GetSha256());
    }

    private static async Task WriteAsync(
        ReadOnlyMemory<byte>[] data,
        Stream destination,
        CancellationToken cancellationToken)
    {
        foreach (var part in data)
        {
            await destination.WriteAsync(part, cancellationToken);
        }
    }
}
