namespace ReedSolomon.NET.Tests.Codec;

public class InvalidArgumentTests
{
    [Fact]
    public void Encode_WithoutAnArrayPerShard_Throws()
    {
        var codec = new ReedSolomonCodec(5, 3);
        var tooFewShards = MakeShards(dataShards: 5, parityShards: 2, shardSize: 32, seed: 9);

        Should.Throw<ArgumentNullException>(() => codec.Encode(null!));
        Should.Throw<ArgumentException>(() => codec.Encode(tooFewShards));
    }

    [Fact]
    public void Reconstruct_FewerThanDataShardsPresent_Throws()
    {
        var codec = new ReedSolomonCodec(5, 3);
        var shards = MakeEncodedShards(codec, shardSize: 128, seed: 9);

        const int LostShards = 4;
        for (var i = 0; i < LostShards; i++)
        {
            shards[i] = null!;
        }

        Should.Throw<ArgumentException>(() => codec.Reconstruct(shards));
    }

    [Fact]
    public void InMemoryMethods_RejectMissingOrUnequalShards()
    {
        var codec = new ReedSolomonCodec(2, 1);
        byte[][] missing = [new byte[8], null!, new byte[8]];
        byte[][] empty = [new byte[8], [], new byte[8]];
        byte[][] unequal = [new byte[8], new byte[9], new byte[8]];

        foreach (var shards in new[] { missing, empty, unequal })
        {
            Should.Throw<ArgumentException>(() => codec.Encode(shards));
            Should.Throw<ArgumentException>(() => codec.Verify(shards));
        }

        Should.Throw<ArgumentException>(() => codec.Reconstruct(unequal));
    }
}
