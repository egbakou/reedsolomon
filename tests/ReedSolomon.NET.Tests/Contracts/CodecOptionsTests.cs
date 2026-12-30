namespace ReedSolomon.NET.Tests.Contracts;

public class CodecOptionsTests
{
    // Shards written with the default chunk size decode only with the same one.
    [Fact]
    public void DefaultValues_AreUnchanged()
    {
        var codecOptions = new ReedSolomonOptions();
        codecOptions.MaxDegreeOfParallelism.ShouldBe(-1);
        codecOptions.MaxCachedDecodeMatrices.ShouldBe(1024);
        codecOptions.ShouldBe(ReedSolomonOptions.Default);

        var streamOptions = new ReedSolomonStreamOptions();
        streamOptions.ChunkSize.ShouldBe(65_536);
        streamOptions.MaxConcurrentReads.ShouldBe(1);
        streamOptions.MaxConcurrentWrites.ShouldBe(1);
        streamOptions.ShouldBe(ReedSolomonStreamOptions.Default);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void MaxCachedDecodeMatrices_LimitsTheCache(int limit, int expectedCount)
    {
        var codec = new ReedSolomonCodec(
            dataShards: 10,
            parityShards: 4,
            new ReedSolomonOptions { MaxCachedDecodeMatrices = limit });
        var original = MakeEncodedShards(codec, shardSize: 4096, seed: 1);

        // Two different loss patterns, the first one twice.
        foreach (var lostShard in new[] { 2, 2, 5 })
        {
            var shards = WithoutShards(original, lostShard);
            codec.Reconstruct(shards);
            shards.ShouldDeepEqual(original);
        }

        codec.CachedPlanCount.ShouldBe(expectedCount);
    }

    [Fact]
    public void DefaultOptions_LimitTheCache()
    {
        // A shared codec would otherwise grow with every new loss pattern.
        const int DataShards = 16;
        const int ParityShards = 4;
        const int LostShards = 4;
        const int DefaultMaxCachedPlans = 1024;

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var original = MakeEncodedShards(codec, shardSize: 1, seed: 3);

        var lossPatterns = Combinations(codec.TotalShards, LostShards)
            .Take(DefaultMaxCachedPlans + 1);

        foreach (var lost in lossPatterns)
        {
            var shards = (byte[][])original.Clone();
            foreach (var index in lost)
            {
                shards[index] = null!;
            }

            codec.Reconstruct(shards);
            codec.CachedPlanCount.ShouldBeInRange(1, DefaultMaxCachedPlans);
        }

        codec.CachedPlanCount.ShouldBe(1, "a full cache starts over");
    }
}
