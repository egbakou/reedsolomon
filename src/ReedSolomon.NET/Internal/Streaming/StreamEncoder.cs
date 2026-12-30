using ReedSolomon.NET.Internal.Parity;

namespace ReedSolomon.NET.Internal.Streaming;

/// <summary>
/// Encodes one source stream into one stream per shard.
/// </summary>
internal sealed class StreamEncoder(
    Stream source,
    IReadOnlyList<Stream> shards,
    int dataShards,
    ParityCalculator parity,
    ShardStreamPipeline pipeline)
{
    private readonly int[] _allShards = [.. Enumerable.Range(0, shards.Count)];
    private long _bytesRead;
    private bool _sourceEnded;

    /// <summary>
    /// Returns the number of bytes read from the source.
    /// </summary>
    public async Task<long> RunAsync()
    {
        await pipeline
            .RunAsync(FillDataShardsAsync, WriteShardsAsync)
            .ConfigureAwait(false);

        return _bytesRead;
    }

    // Fills one data shard after the other, so the first is the longest and the
    // others are padded to it at the end of the source.
    private async ValueTask<int> FillDataShardsAsync(byte[][] chunk)
    {
        var shardLength = 0;
        for (var i = 0; i < dataShards; i++)
        {
            var filledBytes = 0;
            if (_sourceEnded is false)
            {
                filledBytes = await pipeline
                    .FillShardAsync(source, chunk[i])
                    .ConfigureAwait(false);
            }

            chunk[i]
                .AsSpan(filledBytes, pipeline.ChunkSize - filledBytes)
                .Clear();

            _sourceEnded = filledBytes < pipeline.ChunkSize;
            _bytesRead += filledBytes;
            shardLength = Math.Max(shardLength, filledBytes);
        }

        return shardLength;
    }

    private async ValueTask<bool> WriteShardsAsync(byte[][] chunk, int shardLength)
    {
        parity.Compute(chunk, shardLength);

        await pipeline
            .WriteShardsAsync(writers: shards, shardIndices: _allShards, chunk, shardLength)
            .ConfigureAwait(false);

        return true;
    }
}
