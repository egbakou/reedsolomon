using System.Runtime.CompilerServices;
using ReedSolomon.NET.Internal.Kernels;

namespace ReedSolomon.NET.Tests.Internal.Kernels;

/// <summary>
/// The GFNI instructions in ordinary code, on vectors of eight bytes, because most
/// machines do not have GFNI.
/// </summary>
internal readonly struct EmulatedGfni : IGfni<ulong>
{
    public static int BytesPerVector => sizeof(ulong);

    public static ulong Load(ref readonly byte source, nuint offset)
        => Unsafe.ReadUnaligned<ulong>(in Unsafe.AddByteOffset(ref Unsafe.AsRef(in source), offset));

    public static void Store(ulong value, ref byte destination, nuint offset)
        => Unsafe.WriteUnaligned(ref Unsafe.AddByteOffset(ref destination, offset), value);

    public static ulong Repeat(ulong bitMatrix)
        => bitMatrix;

    public static ulong Multiply(ulong value, ulong bitMatrix)
    {
        var product = 0UL;
        for (var shift = 0; shift < 64; shift += 8)
        {
            var byteProduct = ApplyBitMatrix(bitMatrix, (byte)(value >> shift));
            product |= (ulong)byteProduct << shift;
        }

        return product;
    }

    public static ulong Xor(ulong left, ulong right)
        => left ^ right;
}
