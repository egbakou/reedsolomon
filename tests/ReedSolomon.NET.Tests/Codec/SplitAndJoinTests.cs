namespace ReedSolomon.NET.Tests.Codec;

public class SplitAndJoinTests
{
    [Theory, ClassData(typeof(ShardConfigCases))]
    public void Join_RestoresTheDataThatWasSplit(ShardConfigCase testCase)
    {
        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);

        // Not a multiple of the data shards, so that Split has to pad the last one.
        var source = RandomBytes(testCase.DataShards * 1024 + 7, seed: 99);

        var shards = codec.Split(source);
        shards.Length.ShouldBe(testCase.TotalShards);

        var joined = new byte[source.Length];
        codec.Join(shards, joined);
        joined.ShouldBe(source);
        codec
            .Join(shards, source.Length)
            .ShouldBe(source);
    }

    [Fact]
    public void Split_EmptyData_Throws()
    {
        var codec = new ReedSolomonCodec(5, 3);
        Should.Throw<ArgumentException>(() => codec.Split([]));
    }

    [Fact]
    public void Join_NegativeLength_Throws()
    {
        var codec = new ReedSolomonCodec(5, 3);
        var shards = MakeEncodedShards(codec, shardSize: 128, seed: 11);

        Should.Throw<ArgumentOutOfRangeException>(() => codec.Join(shards, length: -1));
    }

    [Fact]
    public void Join_NotEnoughDataShardBytes_Throws()
    {
        var codec = new ReedSolomonCodec(2, 1);
        byte[][] shards =
        [
            [1, 2],
            [3, 4],
            [0, 0],
        ];

        var destination = new byte[5];

        Should.Throw<InvalidDataException>(() => codec.Join(shards, destination));
    }

    [Fact]
    public void Join_MissingDataShard_Throws()
    {
        var codec = new ReedSolomonCodec(5, 3);
        var shards = MakeEncodedShards(codec, shardSize: 128, seed: 12);
        shards[1] = null!;

        Should.Throw<ArgumentException>(() => codec.Join(shards, length: 200));

        var firstBytes = codec.Join(shards, length: 128);
        firstBytes.ShouldBe(shards[0], "a missing shard past the requested length does not matter");
    }

    [Fact]
    public void Join_EmptyDataShard_Throws()
    {
        // Reconstruct takes an empty array for a lost shard, so Join must not
        // skip it. These shards have enough padding to hide the gap.
        var codec = new ReedSolomonCodec(4, 2);
        byte[] source = [1, 2, 3, 4, 5];

        var shards = codec.Split(source);
        shards[1] = [];

        Should.Throw<ArgumentException>(() => codec.Join(shards, source.Length));
    }

    [Fact]
    public void Join_DataShardsOfDifferentLengths_Throws()
    {
        var codec = new ReedSolomonCodec(2, 1);
        byte[][] shards = [[1, 2], [3, 4, 5], [0, 0]];

        Should.Throw<ArgumentException>(() => codec.Join(shards, length: 4));
    }
}
