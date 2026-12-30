using ReedSolomon.NET.Internal.Arithmetic;

namespace ReedSolomon.NET.Internal.Kernels;

internal interface IGfni<TVector>
    where TVector : struct
{
    static abstract int BytesPerVector { get; }

    static abstract TVector Load(ref readonly byte source, nuint offset);

    static abstract void Store(TVector value, ref byte destination, nuint offset);

    static abstract TVector Repeat(ulong bitMatrix);

    /// <summary>
    /// <paramref name="bitMatrix"/> repeats one <see cref="Galois.BitMatrixOf"/>.
    /// </summary>
    static abstract TVector Multiply(TVector value, TVector bitMatrix);

    static abstract TVector Xor(TVector left, TVector right);
}
