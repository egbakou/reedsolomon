using ReedSolomon.NET.Internal.Parity;

namespace ReedSolomon.NET.Internal.Streaming;

/// <summary>
/// Computes the parity streams of data that is already split into shards.
/// </summary>
internal sealed class StreamParityEncoder(
    IReadOnlyList<Stream> data,
    IReadOnlyList<Stream> parity,
    ParityCalculator calculator,
    ShardStreamPipeline pipeline)
{
    private readonly Stream[] _shards = [.. data, .. parity];
    private readonly int[] _dataIndices = [.. Enumerable.Range(0, data.Count)];
    private readonly int[] _parityIndices = [.. Enumerable.Range(data.Count, parity.Count)];

    public Task RunAsync()
        => pipeline.RunAsync(ReadDataAsync, WriteParityAsync);

    private ValueTask<int> ReadDataAsync(byte[][] chunk)
        => pipeline.ReadShardsAsync(_shards, _dataIndices, chunk);

    private async ValueTask<bool> WriteParityAsync(byte[][] chunk, int shardLength)
    {
        calculator.Compute(chunk, shardLength);

        await pipeline
            .WriteShardsAsync(writers: _shards, shardIndices: _parityIndices, chunk, shardLength)
            .ConfigureAwait(false);

        return true;
    }
}
