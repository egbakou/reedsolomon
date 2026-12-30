namespace ReedSolomon.NET.Tests.Codec;

/// <summary>
/// Round trips with random shapes, lengths, and losses. Each failure message contains the
/// seed that reproduces it.
/// </summary>
public class RandomizedRoundTripTests
{
    private const int BaseSeed = 2026_0703;
    private const int InMemoryIterations = 20;
    private const int StreamingIterations = 12;
    private const int MaxDataShards = 16;
    private const int MaxParityShards = 8;
    private const int MaxInMemorySourceLength = 40_000;
    private const int MinChunkSize = 64;
    private const int MaxChunkSize = 4_096;
    private const int MaxChunks = 3;

    [Fact]
    public void InMemory_SplitEncodeDamageReconstructJoin_RoundTripsForRandomShapes()
    {
        for (var iteration = 0; iteration < InMemoryIterations; iteration++)
        {
            var seed = BaseSeed + iteration;
            var random = new Random(seed);

            var dataShards = random.Next(1, MaxDataShards + 1);
            var parityShards = random.Next(1, MaxParityShards + 1);
            var sourceLength = random.Next(1, MaxInMemorySourceLength + 1);

            var codec = new ReedSolomonCodec(dataShards, parityShards);
            var source = new byte[sourceLength];
            random.NextBytes(source);

            var shards = codec.Split(source);
            codec.Encode(shards);
            codec
                .Verify(shards)
                .ShouldBeTrue($"Verify failed straight after Encode (seed {seed}).");

            var damaged = DeepCopy(shards);
            foreach (var index in PickDistinctIndices(random, codec.TotalShards, maxCount: parityShards))
            {
                damaged[index] = null!;
            }

            codec.Reconstruct(damaged);

            for (var i = 0; i < codec.TotalShards; i++)
            {
                damaged[i].ShouldBe(shards[i], $"Shard {i} wrong after Reconstruct (seed {seed}).");
            }

            codec
                .Verify(damaged)
                .ShouldBeTrue($"Verify failed after Reconstruct (seed {seed}).");

            var joined = codec.Join(damaged, sourceLength);
            joined.ShouldBe(source, $"Join output differs from source (seed {seed}).");
        }
    }

    [Fact]
    public async Task Streaming_SingleSourceEncodeThenLossyDecode_RoundTripsForRandomShapes()
    {
        for (var iteration = 0; iteration < StreamingIterations; iteration++)
        {
            var seed = BaseSeed + iteration;
            var random = new Random(seed);

            var dataShards = random.Next(1, MaxDataShards + 1);
            var parityShards = random.Next(1, MaxParityShards + 1);
            var chunkSize = random.Next(MinChunkSize, MaxChunkSize + 1);
            var options = new ReedSolomonStreamOptions { ChunkSize = chunkSize };

            var codec = new ReedSolomonCodec(dataShards, parityShards);

            var maxSourceLength = MaxChunks * chunkSize * dataShards;
            var sourceLength = random.Next(1, maxSourceLength + 1);
            var source = new byte[sourceLength];
            random.NextBytes(source);

            var shardStreams = NewShardStreams(codec.TotalShards);
            var bytesConsumed = await codec.EncodeAsync(new MemoryStream(source), shardStreams, options);
            bytesConsumed.ShouldBe(sourceLength, $"EncodeAsync byte count wrong (seed {seed}).");

            var shardBytes = ToShardBytes(shardStreams);
            var lostIndices = PickDistinctIndices(random, codec.TotalShards, maxCount: parityShards);
            var readers = OpenShardReaders(shardBytes, lostIndices);

            var destination = new MemoryStream();
            await codec.DecodeAsync(readers, destination, sourceLength, options);

            destination
                .ToArray()
                .ShouldBe(
                    source,
                    $"Decoded payload differs from source (seed {seed}, chunk {chunkSize}, "
                    + $"lost [{string.Join(',', lostIndices)}]).");
        }
    }

    [Fact]
    public async Task Streaming_ParityFromDataStreams_ReconstructsAgainstTheOriginalInputs()
    {
        // EncodeParityAsync does not write the data shards, so its parity has to fit the
        // files that the caller already has.
        for (var iteration = 0; iteration < StreamingIterations; iteration++)
        {
            var seed = BaseSeed + iteration;
            var random = new Random(seed);

            var dataShards = random.Next(1, MaxDataShards + 1);
            var parityShards = random.Next(1, MaxParityShards + 1);
            var chunkSize = random.Next(MinChunkSize, MaxChunkSize + 1);
            var options = new ReedSolomonStreamOptions { ChunkSize = chunkSize };

            var codec = new ReedSolomonCodec(dataShards, parityShards);

            var maxShardLength = MaxChunks * chunkSize;
            var shardLength = random.Next(1, maxShardLength + 1);
            var originalDataShards = new byte[dataShards][];

            for (var i = 0; i < dataShards; i++)
            {
                originalDataShards[i] = new byte[shardLength];
                random.NextBytes(originalDataShards[i]);
            }

            var dataReaders = originalDataShards
                .Select(bytes => (Stream)new MemoryStream(bytes, writable: false))
                .ToArray();

            var parityStreams = NewShardStreams(codec.ParityShards);
            await codec.EncodeParityAsync(dataReaders, parityStreams, options);

            var parity = ToShardBytes(parityStreams);
            for (var i = 0; i < codec.ParityShards; i++)
            {
                parity[i].Length.ShouldBe(shardLength,
                    $"Parity shard {i} length must match the input shard length (seed {seed}, chunk {chunkSize}).");
            }

            var lostIndex = random.Next(0, dataShards);
            byte[][] shardSet = [.. originalDataShards, .. parity];
            var readers = OpenShardReaders(shardSet, lostIndex);
            var writers = new Stream?[codec.TotalShards];
            var rebuiltShard = new MemoryStream();

            writers[lostIndex] = rebuiltShard;

            await codec.ReconstructAsync(readers, writers, options);

            rebuiltShard
                .ToArray()
                .ShouldBe(
                    originalDataShards[lostIndex],
                    $"Reconstructed shard {lostIndex} differs from the original input "
                    + $"(seed {seed}, chunk {chunkSize}).");
        }
    }

    /// <summary>
    /// May return no index, because a set without losses must also survive a round trip.
    /// </summary>
    private static int[] PickDistinctIndices(Random random, int totalShards, int maxCount)
    {
        var highestCount = Math.Min(maxCount, totalShards);
        var count = random.Next(0, highestCount + 1);
        var picked = new HashSet<int>();

        while (picked.Count < count)
        {
            picked.Add(random.Next(0, totalShards));
        }

        return [.. picked];
    }
}
