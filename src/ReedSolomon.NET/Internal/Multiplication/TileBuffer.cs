using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using ReedSolomon.NET.Internal.Kernels;

namespace ReedSolomon.NET.Internal.Multiplication;

/// <summary>
/// One worker's cached copy of a tile, for products larger than the CPU caches.
/// Outputs are computed here and then written past the caches, because an
/// ordinary write to memory reads the old content first. Inputs that are read
/// for several output groups are copied here, because large shards tend to
/// compete for the same few cache lines.
/// </summary>
internal readonly struct TileBuffer(int tileSize, int copiedInputCount) : IDisposable
{
    private readonly byte[][] _copiedInputs = RentTiles(copiedInputCount, tileSize);
    private readonly byte[][] _tileOutputs = RentTiles(TableKernel.MaxOutputs, tileSize);

    /// <summary>
    /// AVX2 only: elsewhere .NET turns these writes into ordinary ones.
    /// </summary>
    public static bool IsSupported => Avx2.IsSupported;

    public void Multiply(ShardMultiplier multiplier, in ShardProduct product, int start, int length)
    {
        var inputs = product.Inputs;
        var inputStart = product.InputStart + start;
        if (_copiedInputs.Length > 0)
        {
            for (var inputIndex = 0; inputIndex < _copiedInputs.Length; inputIndex++)
            {
                inputs[inputIndex]
                    .AsSpan(inputStart, length)
                    .CopyTo(_copiedInputs[inputIndex]);
            }

            inputs = _copiedInputs;
            inputStart = 0;
        }

        for (var firstOutput = 0; firstOutput < product.OutputCount; firstOutput += _tileOutputs.Length)
        {
            var groupSize = Math.Min(_tileOutputs.Length, product.OutputCount - firstOutput);
            var groupProduct = new ShardProduct(
                Rows: product.Rows.Slice(firstOutput, groupSize),
                Inputs: inputs,
                Outputs: _tileOutputs.AsMemory(0, groupSize),
                InputStart: inputStart);
            multiplier.MultiplyTile(groupProduct, start: 0, length);

            for (var i = 0; i < groupSize; i++)
            {
                var tileOutput = _tileOutputs[i].AsSpan(0, length);
                var shardOutput = product.Outputs.Span[firstOutput + i].AsSpan(start, length);
                WritePastCaches(tileOutput, shardOutput);
            }
        }

        // Later writes, such as the one that reports this tile as done, must not
        // become visible to other cores before these.
        Sse.StoreFence();
    }

    public void Dispose()
    {
        ReturnTiles(_copiedInputs);
        ReturnTiles(_tileOutputs);
    }

    // Optimized from the first call, because in the unoptimized first tier every
    // vector operation is a real call and this loop is ten times slower.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static unsafe void WritePastCaches(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        fixed (byte* sourcePointer = source, destinationPointer = destination)
        {
            // These writes fault on an address that is not aligned.
            var misalignment = (int)((nuint)destinationPointer % (nuint)Vector256<byte>.Count);
            var writtenBytes = misalignment == 0 ? 0 : Math.Min(Vector256<byte>.Count - misalignment, source.Length);
            source[..writtenBytes].CopyTo(destination);

            for (; writtenBytes <= source.Length - Vector256<byte>.Count; writtenBytes += Vector256<byte>.Count)
            {
                var vector = Vector256.Load(sourcePointer + writtenBytes);
                vector.StoreAlignedNonTemporal(destinationPointer + writtenBytes);
            }

            source[writtenBytes..].CopyTo(destination[writtenBytes..]);
        }
    }

    private static byte[][] RentTiles(int count, int tileSize)
    {
        var tiles = new byte[count][];
        for (var i = 0; i < count; i++)
        {
            tiles[i] = ArrayPool<byte>.Shared.Rent(tileSize);
        }

        return tiles;
    }

    private static void ReturnTiles(byte[][] tiles)
    {
        foreach (var tile in tiles)
        {
            ArrayPool<byte>.Shared.Return(tile, clearArray: true);
        }
    }
}
