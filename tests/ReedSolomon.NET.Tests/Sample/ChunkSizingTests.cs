using ReedSolomon.NET.Sample.Workflows;

namespace ReedSolomon.NET.Tests.Sample;

public class ChunkSizingTests
{
    /// <summary>
    /// The shards need (K + M) / K times the size of the file, and little more. A stripe also
    /// stays small enough to keep two in memory.
    /// </summary>
    [Theory]
    [InlineData(100_000_000, 10, 4)]
    [InlineData(41_943_041, 10, 4)]
    [InlineData(6_135_633_920, 10, 4)]
    [InlineData(1_000_000_000, 200, 56)]
    public void Choose_WastesLittleDiskSpaceAndMemory(long fileLength, int dataShards, int parityShards)
    {
        var chunkSize = ChunkSizing.Choose(fileLength, dataShards, parityShards);

        var stripeData = (long)chunkSize * dataShards;
        var stripes = (fileLength + stripeData - 1) / stripeData;
        var storedData = stripes * stripeData;
        var stripeSize = (long)chunkSize * (dataShards + parityShards);

        (storedData - fileLength).ShouldBeLessThan(fileLength / 1000);
        stripeSize.ShouldBeLessThanOrEqualTo(64 * 1024 * 1024);
    }
}
