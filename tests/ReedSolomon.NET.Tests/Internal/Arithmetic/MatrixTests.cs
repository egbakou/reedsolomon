using ReedSolomon.NET.Internal.Arithmetic;

namespace ReedSolomon.NET.Tests.Internal.Arithmetic;

public class MatrixTests
{
    [Fact]
    public void Multiply_ReturnsKnownProduct()
    {
        var product = Matrix.Multiply([[1, 2], [3, 4]], [[5, 6], [7, 8]]);

        product.ShouldDeepEqual([[11, 22], [19, 42]]);
    }

    [Fact]
    public void Invert_ReturnsKnownInverse()
    {
        byte[][] matrix = [[56, 23, 98], [3, 100, 200], [45, 201, 123]];

        var inverse = Matrix.Invert(matrix);

        inverse.ShouldDeepEqual([[175, 133, 33], [130, 13, 245], [112, 35, 126]]);
        Matrix.Multiply(matrix, inverse)
            .ShouldDeepEqual([[1, 0, 0], [0, 1, 0], [0, 0, 1]]);
    }

    [Fact]
    public void Invert_SwapsRowsWhenThePivotIsZero()
    {
        Matrix.Invert([[0, 1], [1, 0]])
            .ShouldDeepEqual([[0, 1], [1, 0]]);
    }

    [Fact]
    public void Invert_SingularMatrix_Throws()
    {
        Should.Throw<InvalidOperationException>(() => Matrix.Invert([[1, 2], [1, 2]]));
    }

    [Fact]
    public void BuildCodingMatrix_StartsWithTheIdentity()
    {
        const int DataShards = 5;
        var matrix = Matrix.BuildCodingMatrix(DataShards, totalShards: 8);

        matrix.Length.ShouldBe(8);

        for (var row = 0; row < DataShards; row++)
        {
            for (var column = 0; column < DataShards; column++)
            {
                matrix[row][column].ShouldBe((byte)(row == column ? 1 : 0), $"row {row}, column {column}");
            }
        }
    }
}
