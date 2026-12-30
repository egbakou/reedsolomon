namespace ReedSolomon.NET.Tests.Infrastructure;

internal static class ShardData
{
    /// <summary>
    /// Random data shards and zero parity shards.
    /// </summary>
    public static byte[][] MakeShards(int dataShards, int parityShards, int shardSize, int seed)
    {
        var random = new Random(seed);
        var shards = new byte[dataShards + parityShards][];

        for (var i = 0; i < dataShards; i++)
        {
            shards[i] = new byte[shardSize];
            random.NextBytes(shards[i]);
        }

        for (var i = dataShards; i < dataShards + parityShards; i++)
        {
            shards[i] = new byte[shardSize];
        }

        return shards;
    }

    public static byte[][] MakeEncodedShards(ReedSolomonCodec codec, int shardSize, int seed)
    {
        var shards = MakeShards(codec.DataShards, codec.ParityShards, shardSize, seed);
        codec.Encode(shards);

        return shards;
    }

    public static byte[][] DeepCopy(byte[][] shards)
    {
        var copy = new byte[shards.Length][];
        for (var i = 0; i < shards.Length; i++)
        {
            copy[i] = (byte[])shards[i].Clone();
        }

        return copy;
    }

    /// <summary>
    /// The same shards, with null for each lost one.
    /// </summary>
    public static byte[][] WithoutShards(byte[][] shards, params int[] lostIndices)
        => [.. shards.Select((shard, index) => lostIndices.Contains(index) ? null! : shard)];

    public static byte[] RandomBytes(int length, int seed)
    {
        var buffer = new byte[length];
        new Random(seed).NextBytes(buffer);

        return buffer;
    }

    /// <summary>
    /// Every way to choose <paramref name="size"/> of the numbers below <paramref name="count"/>.
    /// </summary>
    public static IEnumerable<int[]> Combinations(int count, int size)
    {
        if (size == 0)
        {
            yield return [];
            yield break;
        }

        for (var last = size - 1; last < count; last++)
        {
            foreach (var smallerNumbers in Combinations(last, size - 1))
            {
                yield return [.. smallerNumbers, last];
            }
        }
    }
}
