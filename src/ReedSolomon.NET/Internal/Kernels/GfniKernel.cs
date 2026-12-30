using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using ReedSolomon.NET.Internal.Arithmetic;
using ReedSolomon.NET.Internal.Multiplication;

namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// The loop for x64 CPUs with GFNI, where one instruction multiplies a whole
/// vector. Without lookup tables, the outputs fit in registers while many inputs are
/// read, so each output is written once for all of them.
/// </summary>
internal static class GfniKernel
{
    /// <summary>
    /// The CPU loads data ahead of the loop only for so many shards, and with 64 the
    /// loop would be slower than AVX2.
    /// </summary>
    private const int MaxInputsPerPass = 20;

    /// <summary>
    /// For smaller amounts of data the CPU does well by itself, and loading it again only
    /// takes time.
    /// </summary>
    private const int MinShardLengthToPrefetch = 1024 * 1024;

    private const int MinTotalLengthToPrefetch = 16 * 1024 * 1024;

    /// <summary>
    /// Half as far was slower with many inputs.
    /// </summary>
    private const int PrefetchDistance = 1024;

    private const int CacheLineSize = 64;

    /// <summary>
    /// The instruction can also add a constant to each product.
    /// </summary>
    internal const byte NothingToAdd = 0;

    public static bool IsSupported => Gfni512.IsSupported || Gfni256.IsSupported;

    /// <summary>
    /// Returns how many bytes from <paramref name="start"/> are done. The rest is too
    /// short for this loop, or everything when the CPU does not have GFNI.
    /// </summary>
    public static int Multiply(in ShardProduct product, int inputCount, int start, int length)
    {
        if (Gfni512.IsSupported)
        {
            return MultiplyVectors<Gfni512, Vector512<byte>>(product, inputCount, start, length);
        }

        if (Gfni256.IsSupported)
        {
            return MultiplyVectors<Gfni256, Vector256<byte>>(product, inputCount, start, length);
        }

        return 0;
    }

    internal static int MultiplyVectors<TGfni, TVector>(in ShardProduct product, int inputCount, int start, int length)
        where TGfni : struct, IGfni<TVector>
        where TVector : struct
    {
        length -= length % VectorPair<TGfni, TVector>.BytesPerPair;
        if (length > 0)
        {
            var shardLength = product.Inputs[0].Length;
            var shouldPrefetch = shardLength >= MinShardLengthToPrefetch
                || (long)shardLength * inputCount >= MinTotalLengthToPrefetch;

            for (var firstInput = 0; firstInput < inputCount; firstInput += MaxInputsPerPass)
            {
                var endInput = Math.Min(firstInput + MaxInputsPerPass, inputCount);
                AddInputProducts<TGfni, TVector>(product, firstInput..endInput, start, length, shouldPrefetch);
            }
        }

        return length;
    }

    // Optimized from the first call, for the reason given at
    // TableKernel.MultiplyVectors.
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private static void AddInputProducts<TGfni, TVector>(
        in ShardProduct product,
        Range inputRange,
        int start,
        int length,
        bool shouldPrefetch)
        where TGfni : struct, IGfni<TVector>
        where TVector : struct
    {
        var outputs = product.Outputs.Span;
        var outputCount = outputs.Length;
        ArgumentOutOfRangeException.ThrowIfZero(outputCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(outputCount, TableKernel.MaxOutputs);
        ArgumentOutOfRangeException.ThrowIfNotEqual(product.Rows.Length, outputCount);

        Span<ulong> bitMatrices = stackalloc ulong[MaxInputsPerPass * TableKernel.MaxOutputs];
        LoadBitMatrices(product.Rows.Span, inputRange, bitMatrices);

        // The loop loads and stores without bounds checks. The outputs are
        // checked here, by slicing, and each input when the loop gets to it.
        ref var output0 = ref TableKernel.OutputReference(outputs, outputIndex: 0, start, length);
        ref var output1 = ref TableKernel.OutputReference(outputs, outputIndex: 1, start, length);
        ref var output2 = ref TableKernel.OutputReference(outputs, outputIndex: 2, start, length);
        ref var output3 = ref TableKernel.OutputReference(outputs, outputIndex: 3, start, length);
        ref var firstBitMatrix = ref MemoryMarshal.GetReference(bitMatrices);
        var inputs = product.Inputs.AsSpan(inputRange);
        var inputStart = product.InputStart + start;
        var overwrites = inputRange.Start.Value == 0;

        for (nuint offset = 0; offset < (nuint)length; offset += (nuint)VectorPair<TGfni, TVector>.BytesPerPair)
        {
            VectorPair<TGfni, TVector> sum0 = default, sum1 = default, sum2 = default, sum3 = default;
            if (overwrites is false)
            {
                sum0 = VectorPair<TGfni, TVector>.Load(in output0, offset);
                sum1 = outputCount > 1 ? VectorPair<TGfni, TVector>.Load(in output1, offset) : default;
                sum2 = outputCount > 2 ? VectorPair<TGfni, TVector>.Load(in output2, offset) : default;
                sum3 = outputCount > 3 ? VectorPair<TGfni, TVector>.Load(in output3, offset) : default;
            }

            for (var inputIndex = 0; inputIndex < inputs.Length; inputIndex++)
            {
                ref var source = ref MemoryMarshal.GetReference(inputs[inputIndex].AsSpan(inputStart, length));
                if (shouldPrefetch)
                {
                    Prefetch(in source, offset + PrefetchDistance, VectorPair<TGfni, TVector>.BytesPerPair);
                }

                var data = VectorPair<TGfni, TVector>.Load(in source, offset);
                ref var inputBitMatrix = ref Unsafe.Add(ref firstBitMatrix, inputIndex * TableKernel.MaxOutputs);

                sum0.AddProduct(data, inputBitMatrix);
                if (outputCount == 1)
                {
                    continue;
                }

                sum1.AddProduct(data, Unsafe.Add(ref inputBitMatrix, 1));
                if (outputCount == 2)
                {
                    continue;
                }

                sum2.AddProduct(data, Unsafe.Add(ref inputBitMatrix, 2));
                if (outputCount == 3)
                {
                    continue;
                }

                sum3.AddProduct(data, Unsafe.Add(ref inputBitMatrix, 3));
            }

            sum0.Store(ref output0, offset);
            if (outputCount == 1)
            {
                continue;
            }

            sum1.Store(ref output1, offset);
            if (outputCount == 2)
            {
                continue;
            }

            sum2.Store(ref output2, offset);
            if (outputCount == 3)
            {
                continue;
            }

            sum3.Store(ref output3, offset);
        }
    }

    // Only a hint to the CPU, so the address may be past the end of the shard, or old
    // because the garbage collector has moved the shard. The tests run this on ARM.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static unsafe void Prefetch(ref readonly byte source, nuint offset, int stepSize)
    {
        if (Sse.IsSupported is false)
        {
            return;
        }

        var address = (byte*)Unsafe.AsPointer(in source) + offset;
        Sse.Prefetch0(address);
        if (stepSize > CacheLineSize)
        {
            Sse.Prefetch0(address + CacheLineSize);
        }
    }

    // One group of bit matrices per input, in the order the loop reads them.
    private static void LoadBitMatrices(ReadOnlySpan<byte[]> rows, Range inputRange, Span<ulong> bitMatrices)
    {
        for (var outputIndex = 0; outputIndex < rows.Length; outputIndex++)
        {
            var row = rows[outputIndex].AsSpan(inputRange);
            for (var inputIndex = 0; inputIndex < row.Length; inputIndex++)
            {
                var position = inputIndex * TableKernel.MaxOutputs + outputIndex;
                bitMatrices[position] = Galois.BitMatrixOf(row[inputIndex]);
            }
        }
    }
}
