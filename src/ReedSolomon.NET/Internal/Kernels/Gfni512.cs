using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// Where .NET does not call 64-byte vectors accelerated, they lower the clock speed of
/// the CPU, and 32-byte vectors are the better choice.
/// </summary>
internal readonly struct Gfni512 : IGfni<Vector512<byte>>
{
    public static bool IsSupported => Gfni.V512.IsSupported && Vector512.IsHardwareAccelerated;

    public static int BytesPerVector => Vector512<byte>.Count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector512<byte> Load(ref readonly byte source, nuint offset)
        => Vector512.LoadUnsafe(in source, offset);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Store(Vector512<byte> value, ref byte destination, nuint offset)
        => value.StoreUnsafe(ref destination, offset);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector512<byte> Repeat(ulong bitMatrix)
        => Vector512.Create(bitMatrix)
            .AsByte();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector512<byte> Multiply(Vector512<byte> value, Vector512<byte> bitMatrix)
        => Gfni.V512.GaloisFieldAffineTransform(value, bitMatrix, GfniKernel.NothingToAdd);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector512<byte> Xor(Vector512<byte> left, Vector512<byte> right)
        => left ^ right;
}
