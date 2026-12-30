using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using ReedSolomon.NET.Internal.Arithmetic;

namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// The loop for CPUs without GFNI. The others use it for updates and for what is too
/// short for <see cref="GfniKernel"/>. It multiplies with lookup tables, reads two
/// inputs, and writes up to four outputs per pass, so an output is loaded and stored
/// once per input pair and each input is split into nibbles once for all outputs.
/// </summary>
internal static class TableKernel
{
    public const int MaxOutputs = 4;

    /// <summary>
    /// Multiplies two inputs by their coefficients, then writes the sum to each output
    /// or adds it, as <typeparamref name="TPass"/> says. No output may overlap an input.
    /// </summary>
    /// <remarks>
    /// Both inputs must have the same length. That is also checked for a pass that uses
    /// only the first one, so its caller passes the same input twice.
    /// </remarks>
    public static void Multiply<TPass>(
        in KernelInput inputA,
        in KernelInput inputB,
        ReadOnlySpan<byte[]> outputs,
        int outputStart)
        where TPass : struct, IKernelPass
    {
        ArgumentOutOfRangeException.ThrowIfZero(outputs.Length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(outputs.Length, MaxOutputs);
        ArgumentOutOfRangeException.ThrowIfNotEqual(inputB.Data.Length, inputA.Data.Length);

        var processedBytes = 0;
        if (Simd256.IsSupported)
        {
            processedBytes = MultiplyVectors<Simd256, Vector256<byte>, TPass>(inputA, inputB, outputs, outputStart);
        }
        else if (Simd128.IsSupported)
        {
            processedBytes = MultiplyVectors<Simd128, Vector128<byte>, TPass>(inputA, inputB, outputs, outputStart);
        }

        if (processedBytes < inputA.Data.Length)
        {
            MultiplyRemainingBytes<TPass>(inputA, inputB, outputs, outputStart, processedBytes);
        }
    }

    // The loop keeps sixteen table vectors live. Without inlining, the caller's
    // locals cannot compete with them for registers. AggressiveOptimization
    // skips the unoptimized first tier, where every vector operation would be a
    // real call and a short-lived process would spend all of its time.
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private static int MultiplyVectors<TSimd, TVector, TPass>(
        in KernelInput inputA,
        in KernelInput inputB,
        ReadOnlySpan<byte[]> outputs,
        int outputStart)
        where TSimd : struct, ISimd<TVector>
        where TVector : struct
        where TPass : struct, IKernelPass
    {
        var length = inputA.Data.Length - inputA.Data.Length % TSimd.BytesPerVector;
        var outputCount = outputs.Length;

        // The loop loads and stores without bounds checks. Every length it
        // relies on is checked here, by slicing.
        ref var dataA = ref MemoryMarshal.GetReference(inputA.Data[..length]);
        ref var dataB = ref MemoryMarshal.GetReference(inputB.Data[..length]);
        ref var output0 = ref OutputReference(outputs, outputIndex: 0, outputStart, length);
        ref var output1 = ref OutputReference(outputs, outputIndex: 1, outputStart, length);
        ref var output2 = ref OutputReference(outputs, outputIndex: 2, outputStart, length);
        ref var output3 = ref OutputReference(outputs, outputIndex: 3, outputStart, length);

        // Loading all sixteen, even for fewer outputs, keeps the JIT from storing
        // tables back to the stack inside the loop.
        LoadTables<TSimd, TVector>(inputA, outputIndex: 0, isUsed: true, out var lowTableA0, out var highTableA0);
        LoadTables<TSimd, TVector>(inputB, outputIndex: 0, isUsed: TPass.MultipliesSecondInput, out var lowTableB0, out var highTableB0);
        LoadTables<TSimd, TVector>(inputA, outputIndex: 1, isUsed: true, out var lowTableA1, out var highTableA1);
        LoadTables<TSimd, TVector>(inputB, outputIndex: 1, isUsed: TPass.MultipliesSecondInput, out var lowTableB1, out var highTableB1);
        LoadTables<TSimd, TVector>(inputA, outputIndex: 2, isUsed: true, out var lowTableA2, out var highTableA2);
        LoadTables<TSimd, TVector>(inputB, outputIndex: 2, isUsed: TPass.MultipliesSecondInput, out var lowTableB2, out var highTableB2);
        LoadTables<TSimd, TVector>(inputA, outputIndex: 3, isUsed: true, out var lowTableA3, out var highTableA3);
        LoadTables<TSimd, TVector>(inputB, outputIndex: 3, isUsed: TPass.MultipliesSecondInput, out var lowTableB3, out var highTableB3);

        // ARM64 would otherwise rebuild the mask for every vector.
        var mask = TSimd.Repeat(Galois.LowNibbleMask);

        for (nuint offset = 0; offset < (nuint)length; offset += (nuint)TSimd.BytesPerVector)
        {
            var vectorA = TSimd.Load(in dataA, offset);
            var vectorB = TSimd.Load(in dataB, offset);
            if (TPass.MultipliesDifference)
            {
                vectorA = TSimd.Xor(vectorA, vectorB);
            }

            var lowNibblesA = TSimd.LowNibbles(vectorA, mask);
            var highNibblesA = TSimd.HighNibbles(vectorA);
            var lowNibblesB = TSimd.LowNibbles(vectorB, mask);
            var highNibblesB = TSimd.HighNibbles(vectorB);

            var product0 = SumNibbleProducts<TSimd, TVector, TPass>(
                lowTableA0, highTableA0, lowTableB0, highTableB0,
                lowNibblesA, highNibblesA, lowNibblesB, highNibblesB);
            WriteOrAdd<TSimd, TVector, TPass>(product0, ref output0, offset);
            if (outputCount == 1)
            {
                continue;
            }

            var product1 = SumNibbleProducts<TSimd, TVector, TPass>(
                lowTableA1, highTableA1, lowTableB1, highTableB1,
                lowNibblesA, highNibblesA, lowNibblesB, highNibblesB);
            WriteOrAdd<TSimd, TVector, TPass>(product1, ref output1, offset);
            if (outputCount == 2)
            {
                continue;
            }

            var product2 = SumNibbleProducts<TSimd, TVector, TPass>(
                lowTableA2, highTableA2, lowTableB2, highTableB2,
                lowNibblesA, highNibblesA, lowNibblesB, highNibblesB);
            WriteOrAdd<TSimd, TVector, TPass>(product2, ref output2, offset);
            if (outputCount == 3)
            {
                continue;
            }

            var product3 = SumNibbleProducts<TSimd, TVector, TPass>(
                lowTableA3, highTableA3, lowTableB3, highTableB3,
                lowNibblesA, highNibblesA, lowNibblesB, highNibblesB);
            WriteOrAdd<TSimd, TVector, TPass>(product3, ref output3, offset);
        }

        return length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static TVector SumNibbleProducts<TSimd, TVector, TPass>(
        TVector lowTableA,
        TVector highTableA,
        TVector lowTableB,
        TVector highTableB,
        TVector lowNibblesA,
        TVector highNibblesA,
        TVector lowNibblesB,
        TVector highNibblesB)
        where TSimd : struct, ISimd<TVector>
        where TVector : struct
        where TPass : struct, IKernelPass
    {
        var productA = TSimd.Xor(TSimd.Lookup(lowTableA, lowNibblesA), TSimd.Lookup(highTableA, highNibblesA));
        if (TPass.MultipliesSecondInput is false)
        {
            return productA;
        }

        var productB = TSimd.Xor(TSimd.Lookup(lowTableB, lowNibblesB), TSimd.Lookup(highTableB, highNibblesB));

        return TSimd.Xor(productA, productB);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void WriteOrAdd<TSimd, TVector, TPass>(TVector product, ref byte output, nuint offset)
        where TSimd : struct, ISimd<TVector>
        where TVector : struct
        where TPass : struct, IKernelPass
    {
        if (TPass.Overwrites is false)
        {
            product = TSimd.Xor(product, TSimd.Load(in output, offset));
        }

        TSimd.Store(product, ref output, offset);
    }

    // The loops never touch an output at or past outputs.Length.
    internal static ref byte OutputReference(ReadOnlySpan<byte[]> outputs, int outputIndex, int start, int length)
    {
        if (outputIndex >= outputs.Length)
        {
            return ref Unsafe.NullRef<byte>();
        }

        return ref MemoryMarshal.GetReference(outputs[outputIndex].AsSpan(start, length));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void LoadTables<TSimd, TVector>(
        in KernelInput input,
        int outputIndex,
        bool isUsed,
        out TVector low,
        out TVector high)
        where TSimd : struct, ISimd<TVector>
        where TVector : struct
    {
        if (isUsed is false)
        {
            low = high = default;

            return;
        }

        var coefficient = input.CoefficientOf(outputIndex);
        var products = Galois.NibbleProductsOf(coefficient);
        low = TSimd.LoadTable(products[..Galois.NibbleValues]);
        high = TSimd.LoadTable(products[Galois.NibbleValues..]);
    }

    // Without a supported instruction set, this processes everything.
    private static void MultiplyRemainingBytes<TPass>(
        in KernelInput inputA,
        in KernelInput inputB,
        ReadOnlySpan<byte[]> outputs,
        int outputStart,
        int processedBytes)
        where TPass : struct, IKernelPass
    {
        var dataA = inputA.Data;
        var dataB = inputB.Data;
        for (var outputIndex = 0; outputIndex < outputs.Length; outputIndex++)
        {
            var productsA = Galois.ProductsOf(inputA.CoefficientOf(outputIndex));
            var productsB = Galois.ProductsOf(inputB.CoefficientOf(outputIndex));
            var output = outputs[outputIndex].AsSpan(outputStart, dataA.Length);

            for (var i = processedBytes; i < output.Length; i++)
            {
                var byteA = TPass.MultipliesDifference ? dataA[i] ^ dataB[i] : dataA[i];
                var productA = productsA[byteA];
                var productB = TPass.MultipliesSecondInput ? productsB[dataB[i]] : 0;
                var product = productA ^ productB;

                output[i] = (byte)(TPass.Overwrites ? product : output[i] ^ product);
            }
        }
    }
}
