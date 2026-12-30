using System.Text;
using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Demos;

/// <summary>
/// Every in-memory method of the codec, in the order in which a program would use them.
/// </summary>
public static class InMemoryExample
{
    /// <summary>
    /// Calls <paramref name="report"/> after each step, with its name and whether the
    /// result was right.
    /// </summary>
    public static InMemorySummary Run(Action<string, bool> report)
    {
        const int DataShards = 10;
        const int ParityShards = 4;

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var original = Encoding.UTF8.GetBytes("Hello, Reed-Solomon! " + new string('x', 4096));

        var shards = codec.Split(original);
        var shardLength = shards[0].Length;
        codec.Encode(shards);
        report("Split + Encode", codec.Verify(shards));

        // An empty array marks a lost shard; any 10 of the 14 can rebuild the rest.
        shards[2] = [];
        shards[7] = [];
        codec.Reconstruct(shards);
        report("Reconstruct after losing shards 2 and 7", codec.Verify(shards));

        var recovered = new byte[original.Length];
        codec.Join(shards, recovered);

        var isOriginal = recovered
            .AsSpan()
            .SequenceEqual(original);
        report("Join back to the original bytes", isOriginal);

        // Cheaper than encoding everything again.
        var newData = NewShard(shardLength);
        codec.Update(shards, shardIndex: 3, newData);
        report("Update one shard", codec.Verify(shards));

        return new InMemorySummary(
            DataShards,
            ParityShards,
            original.Length,
            ShardBytes: shardLength,
            Hashing.Sha256(original),
            Hashing.Sha256(recovered));
    }

    private static byte[] NewShard(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);

        return bytes;
    }
}
