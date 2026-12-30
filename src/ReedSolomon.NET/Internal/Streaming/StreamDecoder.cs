using ReedSolomon.NET.Internal.Recovery;

namespace ReedSolomon.NET.Internal.Streaming;

/// <summary>
/// Restores the data that a <see cref="StreamEncoder"/> distributed over the shards.
/// </summary>
internal sealed class StreamDecoder(
    IReadOnlyList<Stream?> shards,
    Stream destination,
    long length,
    int dataShards,
    RecoveryPlan plan,
    ShardRebuilder rebuilder,
    ShardStreamPipeline pipeline)
{
    private readonly long _length = length;
    private long _unreadBytes = length;
    private long _unwrittenBytes = length;

    public Task RunAsync()
        => pipeline.RunAsync(ReadChunkAsync, WriteDataAsync);

    private async ValueTask<int> ReadChunkAsync(byte[][] chunk)
    {
        if (_unreadBytes == 0)
        {
            return 0;
        }

        var shardLength = await pipeline
            .ReadShardsAsync(shards, plan.InputIndices, chunk)
            .ConfigureAwait(false);

        // The encoder fills the first shard before the next, so a short first shard
        // means missing data even if the others could cover the byte count.
        var expectedLength = Math.Min(pipeline.ChunkSize, _unreadBytes);
        if (shardLength < expectedLength)
        {
            throw new EndOfStreamException(
                $"The shards ended with {_unreadBytes} of {_length} bytes still to read.");
        }

        var chunkBytes = (long)dataShards * shardLength;
        _unreadBytes -= Math.Min(chunkBytes, _unreadBytes);

        return shardLength;
    }

    private async ValueTask<bool> WriteDataAsync(byte[][] chunk, int shardLength)
    {
        rebuilder.RebuildChunk(plan, chunk, shardLength);

        for (var i = 0; i < dataShards && _unwrittenBytes > 0; i++)
        {
            var bytesToWrite = (int)Math.Min(shardLength, _unwrittenBytes);
            await pipeline
                .WriteShardAsync(destination, chunk[i], bytesToWrite)
                .ConfigureAwait(false);

            _unwrittenBytes -= bytesToWrite;
        }

        return true;
    }
}
