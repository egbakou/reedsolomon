using System.Runtime.CompilerServices;

namespace ReedSolomon.NET.Internal.Shards;

/// <summary>
/// Finds a parity shard whose array is also used for another shard. Writing
/// parity to it would destroy data, or parity that was already written.
/// </summary>
internal static class ParityAliasCheck
{
    /// <summary>
    /// With more shards hashing is faster. The time for all pairs grows with the
    /// square of the count, and would be most of the time that a small update of a
    /// wide set takes.
    /// </summary>
    private const int MaxShardsToCompareInPairs = 32;

    /// <summary>
    /// A power of two, and at least twice the 256 shards a codec can have, so
    /// that searches end quickly.
    /// </summary>
    private const int TableSize = 512;

    /// <summary>
    /// Data shards may share an array.
    /// </summary>
    public static int IndexOfSharedParity(ReadOnlySpan<byte[]> shards, int dataShards)
        => shards.Length <= MaxShardsToCompareInPairs
            ? CompareInPairs(shards, dataShards)
            : CompareByHash(shards, dataShards);

    private static int CompareInPairs(ReadOnlySpan<byte[]> shards, int dataShards)
    {
        for (var parityIndex = dataShards; parityIndex < shards.Length; parityIndex++)
        {
            foreach (var earlierShard in shards[..parityIndex])
            {
                if (ReferenceEquals(shards[parityIndex], earlierShard))
                {
                    return parityIndex;
                }
            }
        }

        return -1;
    }

    private static int CompareByHash(ReadOnlySpan<byte[]> shards, int dataShards)
    {
        // Holds the indices of parity shards. Parity is never at index zero, so
        // zero marks a free slot.
        Span<short> parityByHash = stackalloc short[TableSize];
        parityByHash.Clear();

        // Backwards, so that the table is complete when the data shards come.
        for (var shardIndex = shards.Length - 1; shardIndex >= 0; shardIndex--)
        {
            // Unsigned, because some runtimes return negative hash codes.
            var hash = (uint)RuntimeHelpers.GetHashCode(shards[shardIndex]);
            var slot = (int)(hash % TableSize);
            while (parityByHash[slot] != 0)
            {
                var parityIndex = parityByHash[slot];
                if (ReferenceEquals(shards[parityIndex], shards[shardIndex]))
                {
                    return parityIndex;
                }

                slot = (slot + 1) % TableSize;
            }

            if (shardIndex >= dataShards)
            {
                parityByHash[slot] = (short)shardIndex;
            }
        }

        return -1;
    }
}
