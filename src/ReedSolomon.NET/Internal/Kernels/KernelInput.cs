namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// One input of <see cref="TableKernel"/>: the bytes of a shard, and the matrix
/// column that says how much of it goes into each output.
/// </summary>
internal readonly ref struct KernelInput
{
    private const int BitsPerCoefficient = 8;

    // One byte per output, the first in the lowest bits, so there is room for four.
    // The kernel reads them for every call, and going through the rows each time is
    // slow for small shards.
    private readonly uint _coefficients;

    public KernelInput(ReadOnlySpan<byte> data, ReadOnlySpan<byte[]> rows, int column)
    {
        Data = data;

        // A local, because the JIT would store the field on every step.
        var coefficients = 0u;
        for (var outputIndex = rows.Length - 1; outputIndex >= 0; outputIndex--)
        {
            coefficients = (coefficients << BitsPerCoefficient) | rows[outputIndex][column];
        }

        _coefficients = coefficients;
    }

    public ReadOnlySpan<byte> Data { get; }

    /// <summary>
    /// Zero for an output without a row.
    /// </summary>
    public byte CoefficientOf(int outputIndex)
        => (byte)(_coefficients >> (outputIndex * BitsPerCoefficient));
}
