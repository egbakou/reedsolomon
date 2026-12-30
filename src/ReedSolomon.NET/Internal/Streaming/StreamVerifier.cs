using ReedSolomon.NET.Internal.Parity;

namespace ReedSolomon.NET.Internal.Streaming;

/// <summary>
/// Checks that the parity streams match the data streams.
/// </summary>
internal sealed class StreamVerifier(
    IReadOnlyList<Stream> shards,
    int parityShards,
    ParityCalculator parity,
    ShardStreamPipeline pipeline)
{
    private readonly int[] _allShards = [.. Enumerable.Range(0, shards.Count)];
    private bool _matches = true;

    /// <summary>
    /// Returns false at the first chunk that does not match.
    /// </summary>
    public async Task<bool> RunAsync()
    {
        using var expectedParity = new PooledParity(parityShards, pipeline.ChunkSize);

        await pipeline
            .RunAsync(ReadShardsAsync, CompareParityAsync)
            .ConfigureAwait(false);

        return _matches;

        ValueTask<bool> CompareParityAsync(byte[][] chunk, int shardLength)
        {
            _matches = parity.Matches(shards: chunk, start: 0, shardLength, expectedParity);

            return ValueTask.FromResult(_matches);
        }
    }

    private ValueTask<int> ReadShardsAsync(byte[][] chunk)
        => pipeline.ReadShardsAsync(shards, _allShards, chunk);
}
