using System.Runtime.CompilerServices;

namespace ReedSolomon.NET.Internal.Arithmetic;

/// <summary>
/// Arithmetic over GF(2^8). Addition and subtraction are both XOR.
/// </summary>
internal static class Galois
{
    private const int FieldSize = 256;

    /// <summary>
    /// The field polynomial x^8 + x^4 + x^3 + x^2 + 1, without its x^8 term.
    /// Existing shards depend on it, so it must never change.
    /// </summary>
    private const byte Polynomial = 29;

    private const byte HighBit = 0x80;

    private const int BitsPerByte = 8;

    public const int NibbleBits = 4;
    public const byte LowNibbleMask = NibbleValues - 1;

    public const int NibbleValues = 1 << NibbleBits;

    private static readonly byte[] Products = BuildProducts();

    // For each coefficient: 16 products of the low nibble, then 16 of the high
    // nibble. A byte product is the XOR of one entry from each half, which is
    // what lets a 16-entry vector shuffle multiply.
    private static readonly byte[] NibbleProducts = BuildNibbleProducts();

    private static readonly ulong[] BitMatrices = BuildBitMatrices();

    public static byte Multiply(byte left, byte right)
        => ProductsOf(left)[right];

    public static byte Inverse(byte value)
    {
        if (value == 0)
        {
            throw new DivideByZeroException("Zero has no inverse in GF(2^8).");
        }

        return (byte)ProductsOf(value)
            .IndexOf((byte)1);
    }

    public static ReadOnlySpan<byte> ProductsOf(byte coefficient)
        => Products.AsSpan(coefficient * FieldSize, FieldSize);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ReadOnlySpan<byte> NibbleProductsOf(byte coefficient)
        => NibbleProducts.AsSpan(coefficient * 2 * NibbleValues, 2 * NibbleValues);

    /// <summary>
    /// The 8 x 8 bit matrix that multiplies by <paramref name="coefficient"/>, in
    /// the layout of the GFNI affine instruction. GFNI also has an instruction that
    /// multiplies directly, but only in the field of AES.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong BitMatrixOf(byte coefficient)
        => BitMatrices[coefficient];

    private static byte[] BuildProducts()
    {
        var products = new byte[FieldSize * FieldSize];
        for (var coefficient = 1; coefficient < FieldSize; coefficient++)
        {
            var row = products.AsSpan(coefficient * FieldSize, FieldSize);
            for (var value = 1; value < FieldSize; value++)
            {
                row[value] = int.IsOddInteger(value)
                    ? (byte)(row[value - 1] ^ coefficient)
                    : Double(row[value / 2]);
            }
        }

        return products;
    }

    private static byte[] BuildNibbleProducts()
    {
        var products = new byte[FieldSize * 2 * NibbleValues];
        for (var coefficient = 0; coefficient < FieldSize; coefficient++)
        {
            var row = products.AsSpan(coefficient * 2 * NibbleValues, 2 * NibbleValues);
            for (var nibble = 0; nibble < NibbleValues; nibble++)
            {
                row[nibble] = Multiply((byte)coefficient, (byte)nibble);
                row[NibbleValues + nibble] = Multiply((byte)coefficient, (byte)(nibble << NibbleBits));
            }
        }

        return products;
    }

    private static ulong[] BuildBitMatrices()
    {
        var matrices = new ulong[FieldSize];
        for (var coefficient = 0; coefficient < FieldSize; coefficient++)
        {
            for (var inputBit = 0; inputBit < BitsPerByte; inputBit++)
            {
                var product = Multiply((byte)coefficient, (byte)(1 << inputBit));
                for (var outputBit = 0; outputBit < BitsPerByte; outputBit++)
                {
                    // The highest byte is the row for the lowest output bit.
                    var row = BitsPerByte - 1 - outputBit;
                    var bit = (ulong)(product >> outputBit) & 1;
                    matrices[coefficient] |= bit << (row * BitsPerByte + inputBit);
                }
            }
        }

        return matrices;
    }

    private static byte Double(byte value)
    {
        var doubled = value << 1;
        if ((value & HighBit) != 0)
        {
            doubled ^= Polynomial;
        }

        return (byte)doubled;
    }
}
