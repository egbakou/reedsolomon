using System.Numerics;

namespace ReedSolomon.NET.Tests.Infrastructure;

internal static class BitMatrix
{
    /// <summary>
    /// What the GFNI affine instruction does to one byte: each output bit is the
    /// parity of the input bits that its row selects. The highest byte of the matrix
    /// is the row for bit 0.
    /// </summary>
    public static byte ApplyBitMatrix(ulong matrix, byte value)
    {
        var product = 0;
        for (var bit = 0; bit < 8; bit++)
        {
            var row = (byte)(matrix >> (8 * (7 - bit)));
            product |= (BitOperations.PopCount((uint)(row & value)) & 1) << bit;
        }

        return (byte)product;
    }
}
