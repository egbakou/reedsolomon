namespace ReedSolomon.NET.Tests.Infrastructure;

internal static class ShardData
{
    public static byte[][] DeepCopy(byte[][] shards)
    {
        var copy = new byte[shards.Length][];
        for (var i = 0; i < shards.Length; i++)
        {
            copy[i] = (byte[])shards[i].Clone();
        }

        return copy;
    }

    public static byte[] RandomBytes(int length, int seed)
    {
        var buffer = new byte[length];
        new Random(seed).NextBytes(buffer);

        return buffer;
    }
}
