namespace ReedSolomon.NET.Benchmark;

internal static class BenchmarkData
{
    private const int BytesPerKilobyte = 1024;
    private const int BytesPerMegabyte = 1024 * BytesPerKilobyte;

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

    public static byte[] RandomBytes(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);

        return bytes;
    }

    /// <summary>
    /// Formats a size for the benchmark tables, in the largest unit that fits.
    /// </summary>
    public static string FormatSize(int bytes)
        => bytes switch
        {
            < BytesPerKilobyte => $"{bytes}B",
            < BytesPerMegabyte => $"{bytes / BytesPerKilobyte}KB",
            _ => $"{bytes / BytesPerMegabyte}MB",
        };
}
