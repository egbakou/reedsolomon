namespace ReedSolomon.NET.Tests.Infrastructure;

internal static class ShardStreams
{
    public static MemoryStream[] NewShardStreams(int count)
    {
        var streams = new MemoryStream[count];
        for (var i = 0; i < count; i++)
        {
            streams[i] = new MemoryStream();
        }

        return streams;
    }

    public static byte[][] ToShardBytes(MemoryStream[] shardStreams)
        => [.. shardStreams.Select(stream => stream.ToArray())];

    /// <summary>
    /// One stream per shard, with null for each lost one.
    /// </summary>
    public static Stream?[] OpenShardReaders(byte[][] shardBytes, params int[] lostIndices)
    {
        var readers = new Stream?[shardBytes.Length];
        for (var i = 0; i < shardBytes.Length; i++)
        {
            readers[i] = lostIndices.Contains(i)
                ? null
                : new MemoryStream(shardBytes[i], writable: false);
        }

        return readers;
    }
}
