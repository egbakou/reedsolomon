using System.Runtime.CompilerServices;

namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// Working on two vectors at a time keeps the multipliers busy while the next bit matrix
/// is loaded.
/// </summary>
internal struct VectorPair<TGfni, TVector>
    where TGfni : struct, IGfni<TVector>
    where TVector : struct
{
    private TVector _first;
    private TVector _second;

    public static int BytesPerPair => 2 * TGfni.BytesPerVector;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static VectorPair<TGfni, TVector> Load(ref readonly byte source, nuint offset)
        => new()
        {
            _first = TGfni.Load(in source, offset),
            _second = TGfni.Load(in source, offset + (nuint)TGfni.BytesPerVector),
        };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddProduct(VectorPair<TGfni, TVector> data, ulong bitMatrix)
    {
        var repeatedBitMatrix = TGfni.Repeat(bitMatrix);
        _first = TGfni.Xor(_first, TGfni.Multiply(data._first, repeatedBitMatrix));
        _second = TGfni.Xor(_second, TGfni.Multiply(data._second, repeatedBitMatrix));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void Store(ref byte destination, nuint offset)
    {
        TGfni.Store(_first, ref destination, offset);
        TGfni.Store(_second, ref destination, offset + (nuint)TGfni.BytesPerVector);
    }
}
