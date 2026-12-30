using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Workflows;

/// <summary>
/// Encodes a file into one file per shard. Each one also holds what is needed to decode them.
/// </summary>
public static class FileEncoder
{
    // The checksums take longer than the codec, so several shards are hashed and
    // written at the same time.
    private const int ConcurrentWrites = 4;

    /// <summary>
    /// A shard set that is already in the directory is replaced only after the new one
    /// is complete. <paramref name="onBytesRead"/> receives the number of bytes read so
    /// far, for a progress bar.
    /// </summary>
    public static async Task<ShardMetadata> EncodeAsync(
        string sourceFile,
        string shardDirectory,
        int dataShards,
        int parityShards,
        Action<long>? onBytesRead = null,
        CancellationToken cancellationToken = default)
    {
        if (File.Exists(sourceFile) is false)
        {
            throw new FileNotFoundException("Source file not found.", sourceFile);
        }

        var codec = new ReedSolomonCodec(dataShards, parityShards);
        await using var fileStream = SharedFile.OpenStream(sourceFile);
        var lastChange = File.GetLastWriteTimeUtc(fileStream.SafeFileHandle);
        var chunkSize = ChunkSizing.Choose(fileStream.Length, dataShards, parityShards);
        await using var source = new HashingReadStream(fileStream, onBytesRead);

        var stagingDirectory = TemporaryFiles.CreateDirectory(shardDirectory);
        try
        {
            ThrowIfSourceWouldBeReplaced(sourceFile, stagingDirectory);

            var originalFileName = Path.GetFileName(sourceFile);
            var metadata = await WriteShardsAsync(
                codec,
                source,
                stagingDirectory,
                chunkSize,
                FileNames.ToPortable(originalFileName),
                cancellationToken);

            // Other programs can write to the file, so the shards could mix two versions of it.
            if (File.GetLastWriteTimeUtc(fileStream.SafeFileHandle) != lastChange)
            {
                throw new IOException("The source changed while it was encoded. Try again.");
            }

            await ShardSetReplacer.ReplaceAsync(
                stagingDirectory,
                shardDirectory,
                codec.TotalShards,
                cancellationToken);

            return metadata;
        }
        finally
        {
            TemporaryFiles.TryDelete(stagingDirectory);
        }
    }

    private static void ThrowIfSourceWouldBeReplaced(string sourceFile, string stagingDirectory)
    {
        // The staging directory shows whether the source is in the shard directory,
        // even when the two paths name it differently (links).
        var target = ShardDirectory.FollowLinks(sourceFile);
        var stagingName = Path.GetFileName(stagingDirectory);
        var stagingBesideSource = Path.Combine(target.DirectoryName!, stagingName);

        if (Directory.Exists(stagingBesideSource) && ShardDirectory.HasShardName(target.Name))
        {
            throw new IOException("The source must not be one of the files that encoding writes.");
        }
    }

    private static async Task<ShardMetadata> WriteShardsAsync(
        ReedSolomonCodec codec,
        HashingReadStream source,
        string directory,
        int chunkSize,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        var allShards = Enumerable.Range(0, codec.TotalShards)
            .ToArray();
        await using var writers = new ShardWriterGroup(directory, allShards, chunkSize);

        var options = new ReedSolomonStreamOptions
        {
            ChunkSize = chunkSize,
            MaxConcurrentWrites = ConcurrentWrites,
        };
        var originalLength = await codec.EncodeAsync(source, writers.Streams, options, cancellationToken);

        var metadata = new ShardMetadata(
            codec.DataShards,
            codec.ParityShards,
            originalLength,
            chunkSize,
            source.Sha256Hex,
            originalFileName);
        await writers.CompleteAsync(metadata, cancellationToken);

        return metadata;
    }
}
