namespace ReedSolomon.NET.Tests.Codec;

/// <summary>
/// Round trips with random shapes, lengths, and losses. Each failure message contains the
/// seed that reproduces it.
/// </summary>
public class RandomizedRoundTripTests
{
    private const int BaseSeed = 2026_0703;
    private const int InMemoryIterations = 20;
    private const int MaxDataShards = 16;
    private const int MaxParityShards = 8;
    private const int MaxInMemorySourceLength = 40_000;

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
