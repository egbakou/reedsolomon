namespace ReedSolomon.NET.Tests.Codec;

/// <summary>
/// Many threads must be able to share one <see cref="ReedSolomonCodec"/>, as servers do.
/// </summary>
public class ConcurrencyTests
{
    private const int DataShards = 10;
    private const int ParityShards = 4;
    private const int ParallelOperations = 64;

    [Fact]
    public void EncodeAndReconstruct_AtTheSameTime()
    {
        const int ShardSize = 4096;
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var original = MakeEncodedShards(codec, ShardSize, seed: 2);

        Parallel.For(0, ParallelOperations, operationIndex =>
        {
            if (int.IsEvenInteger(operationIndex))
            {
                var shards = MakeShards(DataShards, ParityShards, ShardSize, seed: operationIndex);
                codec.Encode(shards);
                codec
                    .Verify(shards)
                    .ShouldBeTrue();
            }
            else
            {
                // All of them need the same recovery plan, so they compete to cache it.
                var shards = WithoutShards(original, 0, DataShards);
                codec.Reconstruct(shards);
                shards.ShouldDeepEqual(original);
            }
        });
    }
}
