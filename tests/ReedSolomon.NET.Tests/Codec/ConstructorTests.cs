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

    [Theory]
    [InlineData(0, -1)]
    [InlineData(-2, -1)]
    [InlineData(-1, -2)]
    public void InvalidOptions_Throw(int maxDegreeOfParallelism, int maxCachedDecodeMatrices)
    {
        var options = new ReedSolomonOptions
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism,
            MaxCachedDecodeMatrices = maxCachedDecodeMatrices,
        };

        Should.Throw<ArgumentOutOfRangeException>(() => new ReedSolomonCodec(dataShards: 4, parityShards: 2, options));
    }
}
