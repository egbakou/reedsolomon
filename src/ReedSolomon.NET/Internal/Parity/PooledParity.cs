using System.Buffers;

namespace ReedSolomon.NET.Internal.Parity;

/// <summary>
/// Pooled arrays that hold recomputed parity. Both levels are pooled, so verifying
/// allocates nothing.
/// </summary>
internal readonly struct PooledParity : IDisposable
{
    // Can be longer than the number of parity shards.
    private readonly byte[][] _arrays;
    private readonly int _parityShards;

    public PooledParity(int parityShards, int length)
    {
        _parityShards = parityShards;
        _arrays = ArrayPool<byte[]>.Shared.Rent(parityShards);
        for (var i = 0; i < parityShards; i++)
        {
            _arrays[i] = ArrayPool<byte>.Shared.Rent(length);
        }
    }

    /// <summary>
    /// One array per parity shard. They can be longer than requested.
    /// </summary>
    public ReadOnlyMemory<byte[]> Shards => _arrays.AsMemory(0, _parityShards);

    public void Dispose()
    {
        foreach (var array in Shards.Span)
        {
            ArrayPool<byte>.Shared.Return(array, clearArray: true);
        }

        ArrayPool<byte[]>.Shared.Return(_arrays, clearArray: true);
    }
}
