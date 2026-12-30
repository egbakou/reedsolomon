namespace ReedSolomon.NET.Tests.Codec;

public class ConstructorTests
{
    [Theory]
    [InlineData(200, 100)]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(0, 3)]
    [InlineData(5, 0)]
    public void InvalidShardCounts_Throw(int dataShards, int parityShards)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new ReedSolomonCodec(dataShards, parityShards));
    }
}
