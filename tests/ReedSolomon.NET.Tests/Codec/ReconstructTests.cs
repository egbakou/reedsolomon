namespace ReedSolomon.NET.Tests.Codec;

public class ReconstructTests
{
    [Theory, ClassData(typeof(ShardConfigCases))]
    public void Reconstruct_NothingMissing_IsNoop(ShardConfigCase testCase)
    {
        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);
        var original = MakeEncodedShards(codec, shardSize: 256, seed: 3);
        var copy = DeepCopy(original);

        codec.Reconstruct(copy);

        copy.ShouldDeepEqual(original);
    }

    [Theory, ClassData(typeof(ShardSizeCases))]
    public void Reconstruct_LostDataAndParityShard_RebuildsBoth(ShardSizeCase testCase)
    {
        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);
        var original = MakeEncodedShards(codec, testCase.ShardSize, seed: 4);
        var shards = WithoutShards(original, 0, codec.DataShards);

        codec.Reconstruct(shards);

        shards.ShouldDeepEqual(original);
    }

    [Theory, ClassData(typeof(ShardConfigCases))]
    public void Reconstruct_MaxRecoverableDataLoss_Succeeds(ShardConfigCase testCase)
    {
        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);
        var original = MakeEncodedShards(codec, shardSize: 512, seed: 5);
        int[] lostIndices = [.. Enumerable.Range(0, testCase.ParityShards)];

        var allShardsRebuilt = WithoutShards(original, lostIndices);
        codec.Reconstruct(allShardsRebuilt);
        allShardsRebuilt.ShouldDeepEqual(original);

        var dataShardsRebuilt = WithoutShards(original, lostIndices);
        codec.ReconstructData(dataShardsRebuilt);
        dataShardsRebuilt.ShouldDeepEqual(original);
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(10, 3)]
    public void Reconstruct_EveryCombinationOfLostShards_Succeeds(int dataShards, int parityShards)
    {
        const int ShardSize = 128;
        var codec = new ReedSolomonCodec(dataShards, parityShards);
        var original = MakeEncodedShards(codec, ShardSize, seed: 99);

        for (var lostCount = 1; lostCount <= parityShards; lostCount++)
        {
            foreach (var lostIndices in Combinations(codec.TotalShards, lostCount))
            {
                var shards = WithoutShards(original, lostIndices);

                codec.Reconstruct(shards);

                shards.ShouldDeepEqual(original);
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReconstructData_PreservesMissingParityMarkers(bool emptyMarker, bool missingData)
    {
        var codec = new ReedSolomonCodec(4, 2);
        var shards = MakeEncodedShards(codec, shardSize: 128, seed: 7002);
        var original = DeepCopy(shards);
        var marker = emptyMarker ? Array.Empty<byte>() : null;

        shards[4] = marker!;
        if (missingData)
        {
            shards[0] = null!;
        }

        codec.ReconstructData(shards);

        ReferenceEquals(shards[4], marker)
            .ShouldBeTrue();

        shards[0].ShouldBe(original[0]);
        codec.Reconstruct(shards);
        shards.ShouldDeepEqual(original);
    }
}
