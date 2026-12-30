namespace ReedSolomon.NET.Tests.Infrastructure;

/// <summary>
/// Every configuration with shard sizes that reach the scalar, the vector, and the
/// parallel code.
/// </summary>
public sealed class ShardSizeCases : TheoryData<ShardSizeCase>
{
    private static readonly int[] ShardSizes = [2, 127, 1024, 65_536];

    public ShardSizeCases()
    {
        foreach (var config in ShardConfigCases.All)
        {
            foreach (var shardSize in ShardSizes)
            {
                Add(new ShardSizeCase(config.DataShards, config.ParityShards, shardSize));
            }
        }
    }
}
