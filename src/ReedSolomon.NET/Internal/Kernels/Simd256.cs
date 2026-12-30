using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using ReedSolomon.NET.Internal.Arithmetic;

namespace ReedSolomon.NET.Internal.Kernels;

internal readonly struct Simd256 : ISimd<Vector256<byte>>
{
    public static bool IsSupported => Avx2.IsSupported;

    public static int BytesPerVector => Vector256<byte>.Count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<byte> Load(ref readonly byte source, nuint offset)
        => Vector256.LoadUnsafe(in source, offset);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Store(Vector256<byte> value, ref byte destination, nuint offset)
        => value.StoreUnsafe(ref destination, offset);

    // The AVX2 shuffle works on each 16-byte half separately, so both halves
    // need the table.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<byte> LoadTable(ReadOnlySpan<byte> table)
    {
        var tableHalf = Vector128.Create(table);

        return Vector256.Create(tableHalf, tableHalf);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<byte> Lookup(Vector256<byte> table, Vector256<byte> indices)
        => Avx2.Shuffle(table, indices);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<byte> Repeat(byte value)
        => Vector256.Create(value);

    // The tables take all sixteen registers, so the mask is read from memory.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<byte> LowNibbles(Vector256<byte> value, Vector256<byte> mask)
        => value & Vector256.Create(Galois.LowNibbleMask);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<byte> HighNibbles(Vector256<byte> value)
        => value >>> Galois.NibbleBits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<byte> Xor(Vector256<byte> left, Vector256<byte> right)
        => left ^ right;
}
