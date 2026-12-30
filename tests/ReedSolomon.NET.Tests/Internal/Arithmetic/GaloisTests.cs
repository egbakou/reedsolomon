using ReedSolomon.NET.Internal.Arithmetic;

namespace ReedSolomon.NET.Tests.Internal.Arithmetic;

/// <summary>
/// Checks the lookup tables against multiplication from first principles, so the
/// reference shares no code with the tables.
/// </summary>
public class GaloisTests
{
    /// <summary>
    /// x^8 + x^4 + x^3 + x^2 + 1. Existing shards depend on it.
    /// </summary>
    private const int FieldPolynomial = 0x11D;

    private const int FieldSize = 256;

    [Fact]
    public void Products_MatchPolynomialMultiplication()
    {
        for (var left = 0; left < FieldSize; left++)
        {
            var products = Galois.ProductsOf((byte)left)
                .ToArray();

            for (var right = 0; right < FieldSize; right++)
            {
                var expected = MultiplyPolynomials(left, right);
                products[right].ShouldBe(expected, $"{left} x {right}");
                Galois.Multiply((byte)left, (byte)right)
                    .ShouldBe(expected, $"{left} x {right}");
            }
        }
    }

    [Fact]
    public void NibbleProducts_AddUpToTheFullProduct()
    {
        for (var left = 0; left < FieldSize; left++)
        {
            var nibbleProducts = Galois.NibbleProductsOf((byte)left);
            var lowNibbleProducts = nibbleProducts[..Galois.NibbleValues].ToArray();
            var highNibbleProducts = nibbleProducts[Galois.NibbleValues..].ToArray();

            for (var right = 0; right < FieldSize; right++)
            {
                var product = (byte)(lowNibbleProducts[right & 0x0F] ^ highNibbleProducts[right >> 4]);
                product.ShouldBe(Galois.Multiply((byte)left, (byte)right), $"{left} x {right}");
            }
        }
    }

    [Fact]
    public void BitMatrix_MultipliesLikeTheField()
    {
        for (var left = 0; left < FieldSize; left++)
        {
            var matrix = Galois.BitMatrixOf((byte)left);
            for (var right = 0; right < FieldSize; right++)
            {
                var product = ApplyBitMatrix(matrix, (byte)right);
                product.ShouldBe(Galois.Multiply((byte)left, (byte)right), $"{left} x {right}");
            }
        }
    }

    [Fact]
    public void Inverse_MultipliesBackToOne()
    {
        for (var value = 1; value < FieldSize; value++)
        {
            var inverse = Galois.Inverse((byte)value);
            Galois.Multiply((byte)value, inverse)
                .ShouldBe((byte)1, $"value {value}");
        }

        Should.Throw<DivideByZeroException>(() => Galois.Inverse(0));
    }

    /// <summary>
    /// Multiplies bit by bit, reducing by the field polynomial as it goes.
    /// </summary>
    private static byte MultiplyPolynomials(int left, int right)
    {
        var product = 0;
        for (; right != 0; right >>= 1)
        {
            product ^= (right & 1) * left;
            left <<= 1;
            left ^= left >= FieldSize ? FieldPolynomial : 0;
        }

        return (byte)product;
    }
}
