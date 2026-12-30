namespace ReedSolomon.NET.Tests.Streaming;

/// <summary>
/// <see cref="ReedSolomonStreamOptions.MaxConcurrentReads"/> and
/// <see cref="ReedSolomonStreamOptions.MaxConcurrentWrites"/> must have an effect. A
/// <see cref="ConcurrencyTracker"/> counts the transfers that overlap.
/// </summary>
public class StreamConcurrencyTests
{
    private const int ChunkSize = 16 * 1024;

    // Long enough for a busy machine. Only a failing test waits for it.
    private const int OverlapTimeoutMilliseconds = 1_000;

    // Sequential transfers each wait for the whole timeout, so it is short.
    private const int SequentialTimeoutMilliseconds = 50;
    private readonly ReedSolomonCodec _codec = new(dataShards: 4, parityShards: 2);

    // Decoding reads as many shards as there are data shards.
    [Theory]
    [InlineData(4, OverlapTimeoutMilliseconds, 4)]
    [InlineData(1, SequentialTimeoutMilliseconds, 1)]
    public async Task DecodeAsync_LimitsConcurrentReads(
        int maxConcurrentReads,
        int timeoutMilliseconds,
        int expectedPeak)
    {
        var tracker = new ConcurrencyTracker(_codec.DataShards, timeoutMilliseconds);
        var shards = MakeEncodedShards(_codec, ChunkSize, seed: 11);
        var readers = shards
            .Select(shard => new TrackingMemoryStream(shard, tracker))
            .ToArray();

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize, MaxConcurrentReads = maxConcurrentReads };

        await _codec.DecodeAsync(readers, Stream.Null, length: _codec.DataShards * ChunkSize, options);

        tracker.PeakConcurrent.ShouldBe(expectedPeak);
    }

    [Fact]
    public async Task EncodeParityAsync_ReadsDataConcurrently()
    {
        var tracker = new ConcurrencyTracker(_codec.DataShards, OverlapTimeoutMilliseconds);
        var readers = Enumerable.Range(0, _codec.DataShards)
            .Select(seed => new TrackingMemoryStream(RandomBytes(ChunkSize, seed), tracker))
            .ToArray();

        var writers = NewShardStreams(_codec.ParityShards);
        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize, MaxConcurrentReads = _codec.DataShards };

        await _codec.EncodeParityAsync(readers, writers, options);

        tracker.PeakConcurrent.ShouldBe(_codec.DataShards);
    }

    [Theory]
    [InlineData(6, OverlapTimeoutMilliseconds, 6)]
    [InlineData(1, SequentialTimeoutMilliseconds, 1)]
    public async Task EncodeAsync_LimitsConcurrentWrites(
        int maxConcurrentWrites,
        int timeoutMilliseconds,
        int expectedPeak)
    {
        var tracker = new ConcurrencyTracker(_codec.TotalShards, timeoutMilliseconds);
        var source = new MemoryStream(RandomBytes(_codec.DataShards * ChunkSize, seed: 14));
        var writers = Enumerable.Range(0, _codec.TotalShards)
            .Select(_ => new TrackingMemoryStream(tracker))
            .ToArray();

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize, MaxConcurrentWrites = maxConcurrentWrites };

        await _codec.EncodeAsync(source, writers, options);

        tracker.PeakConcurrent.ShouldBe(expectedPeak);
    }

    [Fact]
    public async Task ReconstructAsync_WritesRebuiltShardsConcurrently()
    {
        int[] lostIndices = [0, 4];
        var tracker = new ConcurrencyTracker(lostIndices.Length, OverlapTimeoutMilliseconds);
        var shards = MakeEncodedShards(_codec, ChunkSize, seed: 16);
        var readers = OpenShardReaders(shards, lostIndices);
        var writers = new Stream?[_codec.TotalShards];

        foreach (var index in lostIndices)
        {
            writers[index] = new TrackingMemoryStream(tracker);
        }

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize, MaxConcurrentWrites = lostIndices.Length };
        await _codec.ReconstructAsync(readers, writers, options);

        tracker.PeakConcurrent.ShouldBe(lostIndices.Length);
    }
}
