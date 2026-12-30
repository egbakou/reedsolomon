using ReedSolomon.NET.Internal.Recovery;

namespace ReedSolomon.NET.Internal.Streaming;

/// <summary>
/// Rebuilds lost shard streams from the ones that are present.
/// </summary>
internal sealed class StreamRebuilder(
    IReadOnlyList<Stream?> shards,
    IReadOnlyList<Stream?> rebuilt,
    RecoveryPlan plan,
    ShardRebuilder rebuilder,
    ShardStreamPipeline pipeline)
{
    public Task RunAsync()
        => pipeline.RunAsync(ReadPresentShardsAsync, WriteRebuiltShardsAsync);

    private ValueTask<int> ReadPresentShardsAsync(byte[][] chunk)
        => pipeline.ReadShardsAsync(shards, plan.InputIndices, chunk);

    private async ValueTask<bool> WriteRebuiltShardsAsync(byte[][] chunk, int shardLength)
    {
        rebuilder.RebuildChunk(plan, chunk, shardLength);

        await pipeline
            .WriteShardsAsync(writers: rebuilt, shardIndices: plan.OutputIndices, chunk, shardLength)
            .ConfigureAwait(false);

        return true;
    }
}
