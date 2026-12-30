using ReedSolomon.NET.Internal.Kernels;
using ReedSolomon.NET.Internal.Multiplication;

namespace ReedSolomon.NET.Internal.Parity;

/// <summary>
/// Computes, updates, and checks the parity of complete shard sets.
/// </summary>
internal sealed class ParityCalculator(byte[][] parityRows, int dataShards, ShardMultiplier multiplier)
{
    /// <summary>
    /// Most bytes of parity recomputed at a time by <see cref="Matches(byte[][], int)"/>.
    /// </summary>
    private const int MaxParityBytesPerBlock = 4 * 1024 * 1024;

    private int ParityShards => parityRows.Length;

    public void Compute(byte[][] shards, int length)
    {
        var parity = shards.AsMemory(dataShards);
        var product = new ShardProduct(parityRows, Inputs: shards, Outputs: parity);
        multiplier.Multiply(product, length);
    }

    /// <summary>
    /// Replaces one data shard and adds the difference to the parity, which must match the
    /// old data, or the result is wrong without an error.
    /// </summary>
    public void Update(byte[][] shards, int shardIndex, ReadOnlySpan<byte> newData)
    {
        var oldData = shards[shardIndex];
        for (var firstOutput = 0; firstOutput < ParityShards; firstOutput += TableKernel.MaxOutputs)
        {
            var groupSize = Math.Min(TableKernel.MaxOutputs, ParityShards - firstOutput);
            var groupRows = parityRows.AsSpan(firstOutput, groupSize);
            var groupParity = shards.AsSpan(dataShards + firstOutput, groupSize);
            var oldInput = new KernelInput(oldData, groupRows, shardIndex);
            var newInput = new KernelInput(newData, groupRows, shardIndex);

            TableKernel.Multiply<DifferencePass>(oldInput, newInput, groupParity, outputStart: 0);
        }

        newData.CopyTo(oldData);
    }

    /// <summary>
    /// Compares the parity shards with the data, one block at a time, so that the memory
    /// use does not grow with the shards.
    /// </summary>
    public bool Matches(byte[][] shards, int shardLength)
    {
        var maxBlockLength = Math.Min(shardLength, MaxParityBytesPerBlock / ParityShards);
        using var expectedParity = new PooledParity(ParityShards, maxBlockLength);

        // Adding the whole block length would overflow for shards near 2 GB.
        for (int start = 0, blockLength; start < shardLength; start += blockLength)
        {
            blockLength = Math.Min(maxBlockLength, shardLength - start);
            if (Matches(shards, start, blockLength, expectedParity) is false)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Recomputes the parity of a byte range into <paramref name="expectedParity"/>
    /// and compares it with the parity shards.
    /// </summary>
    public bool Matches(byte[][] shards, int start, int length, PooledParity expectedParity)
    {
        var product = new ShardProduct(
            parityRows,
            Inputs: shards,
            Outputs: expectedParity.Shards,
            InputStart: start);
        multiplier.Multiply(product, length);

        var expectedShards = expectedParity.Shards.Span;
        for (var i = 0; i < ParityShards; i++)
        {
            var actual = shards[dataShards + i].AsSpan(start, length);
            var expected = expectedShards[i].AsSpan(0, length);
            if (actual.SequenceEqual(expected) is false)
            {
                return false;
            }
        }

        return true;
    }
}
