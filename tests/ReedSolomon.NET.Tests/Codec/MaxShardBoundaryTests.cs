namespace ReedSolomon.NET.Tests.Codec;

/// <summary>
/// Shapes with exactly 256 shards, the most that GF(2^8) allows.
/// </summary>
public class MaxShardBoundaryTests
{
    // Small, because these shapes need up to 16,384 multiplications per byte.
    private const int ShardSize = 256;

    public static TheoryData<int, int> Shapes => new()
    {
        { 128, 128 },
        { 250, 6 },
        { 200, 56 },
        { 1, 255 },
        { 255, 1 },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Reconstruct_RecoversAllMissingDataShards(int dataShards, int parityShards)
    {
        var codec = new ReedSolomonCodec(dataShards, parityShards);
        var original = MakeEncodedShards(codec, ShardSize, seed: 202);
        var shards = DeepCopy(original);

        var lostCount = Math.Min(parityShards, dataShards);
        for (var i = 0; i < lostCount; i++)
        {
            shards[i] = null!;
        }

        codec.Reconstruct(shards);

        for (var i = 0; i < lostCount; i++)
        {
            shards[i].ShouldBe(original[i]);
        }

        codec
            .Verify(shards)
            .ShouldBeTrue();
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Update_KeepsParityValid(int dataShards, int parityShards)
    {
        var codec = new ReedSolomonCodec(dataShards, parityShards);
        var shards = MakeEncodedShards(codec, ShardSize, seed: 203);
        var newData = RandomBytes(ShardSize, seed: 204);

        codec.Update(shards, shardIndex: 0, newData);

        codec
            .Verify(shards)
            .ShouldBeTrue();

        shards[0].ShouldBe(newData);
    }
}
