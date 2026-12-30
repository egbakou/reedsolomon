using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Workflows;

/// <summary>
/// Chooses the chunk size for a file.
/// </summary>
public static class ChunkSizing
{
    private const int MinChunkSize = 4 * 1024;

    // Encoding and decoding keep two stripes in memory.
    private const int MaxStripeSize = 64 * 1024 * 1024;

    /// <summary>
    /// Large files get large chunks, which need fewer reads and writes. The size divides the
    /// file into equal stripes, because a last stripe with little data costs as much disk
    /// space as a full one.
    /// </summary>
    public static int Choose(long fileLength, int dataShards, int parityShards)
    {
        var largestChunk = Math.Min(ShardMetadata.MaxChunkSize, MaxStripeSize / (dataShards + parityShards));
        var bytesPerShard = DivideRoundingUp(fileLength, dataShards);
        var stripes = Math.Max(DivideRoundingUp(bytesPerShard, largestChunk), 1);
        var chunkSize = DivideRoundingUp(bytesPerShard, stripes);

        return (int)Math.Max(chunkSize, MinChunkSize);
    }

    private static long DivideRoundingUp(long value, long divisor)
    {
        var quotient = value / divisor;
        var hasRemainder = value % divisor != 0;

        return hasRemainder ? quotient + 1 : quotient;
    }
}
