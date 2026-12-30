namespace ReedSolomon.NET.Tests.Codec;

public class UpdateTests
{
    [Theory, ClassData(typeof(ShardSizeCases))]
    public void Update_GivesTheSameShardsAsEncodingAgain(ShardSizeCase testCase)
    {
        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);
        var shards = MakeEncodedShards(codec, testCase.ShardSize, seed: 42);
        var newData = RandomBytes(testCase.ShardSize, seed: 99);

        foreach (var shardIndex in new[] { 0, codec.DataShards - 1 })
        {
            var expected = DeepCopy(shards);
            newData.CopyTo(expected[shardIndex]);
            codec.Encode(expected);

            codec.Update(shards, shardIndex, newData);

            shards.ShouldDeepEqual(expected);
        }
    }

    [Fact]
    public void Update_IndexOutOfRange_Throws()
    {
        const int ShardSize = 64;
        var codec = new ReedSolomonCodec(5, 3);
        var shards = MakeEncodedShards(codec, ShardSize, seed: 46);
        var newData = new byte[ShardSize];

        Should.Throw<ArgumentOutOfRangeException>(() => codec.Update(shards, shardIndex: 5, newData));
        Should.Throw<ArgumentOutOfRangeException>(() => codec.Update(shards, shardIndex: -1, newData));
    }

    [Fact]
    public void Update_WrongLength_Throws()
    {
        var codec = new ReedSolomonCodec(5, 3);
        var shards = MakeEncodedShards(codec, shardSize: 128, seed: 402);

        Should.Throw<ArgumentException>(() => codec.Update(shards, shardIndex: 0, new byte[127]));
    }

    [Fact]
    public void Update_NewDataAliasingTheShard_Throws()
    {
        var codec = new ReedSolomonCodec(5, 3);
        var shards = MakeEncodedShards(codec, shardSize: 4096, seed: 401);

        Should.Throw<ArgumentException>(() => codec.Update(shards, shardIndex: 0, shards[0]))
            .Message
            .ShouldContain("alias");
    }

    [Fact]
    public void Update_ShardSharedWithAnotherDataShard_ThrowsBeforeAnyMutation()
    {
        // Encode accepts one zero array for several empty data shards.
        var codec = new ReedSolomonCodec(4, 2);
        var shards = MakeShards(dataShards: 4, parityShards: 2, shardSize: 64, seed: 403);
        shards[2] = shards[3] = new byte[64];
        codec.Encode(shards);

        var before = DeepCopy(shards);

        Should.Throw<ArgumentException>(() => codec.Update(shards, shardIndex: 3, RandomBytes(64, seed: 404)));
        shards.ShouldDeepEqual(before);

        codec.Update(shards, shardIndex: 0, RandomBytes(64, seed: 405));
        codec
            .Verify(shards)
            .ShouldBeTrue("a shard that has its own array can still be replaced");
    }

    [Fact]
    public void Update_RejectsBuffersSharedWithParityBeforeAnyMutation()
    {
        var codec = new ReedSolomonCodec(4, 2);
        var shards = MakeEncodedShards(codec, shardSize: 128, seed: 7003);
        var original = DeepCopy(shards);

        Should.Throw<ArgumentException>(() => codec.Update(shards, shardIndex: 0, shards[4]));
        shards.ShouldDeepEqual(original);

        shards[0] = shards[4];
        original = DeepCopy(shards);
        Should.Throw<ArgumentException>(() => codec.Update(shards, shardIndex: 0, RandomBytes(128, seed: 7004)));
        shards.ShouldDeepEqual(original);
    }
}
