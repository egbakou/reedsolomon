namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// Implementations are structs, so the JIT compiles <see cref="TableKernel"/> once
/// per vector size with every call inlined.
/// </summary>
internal interface ISimd<TVector>
    where TVector : struct
{
    static abstract int BytesPerVector { get; }

    static abstract TVector Load(ref readonly byte source, nuint offset);

    static abstract void Store(TVector value, ref byte destination, nuint offset);

    static abstract TVector LoadTable(ReadOnlySpan<byte> table);

    /// <summary>
    /// Every index must be below 16.
    /// </summary>
    static abstract TVector Lookup(TVector table, TVector indices);

    static abstract TVector Repeat(byte value);

    /// <summary>
    /// <paramref name="mask"/> is 0x0F repeated, for CPUs with a register to spare for it.
    /// </summary>
    static abstract TVector LowNibbles(TVector value, TVector mask);

    static abstract TVector HighNibbles(TVector value);

    static abstract TVector Xor(TVector left, TVector right);
}
