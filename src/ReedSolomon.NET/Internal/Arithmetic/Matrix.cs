namespace ReedSolomon.NET.Internal.Arithmetic;

/// <summary>
/// Operations on row-major matrices over GF(2^8).
/// </summary>
internal static class Matrix
{
    /// <summary>
    /// Builds the coding matrix, one row per shard. The top rows are the
    /// identity, so encoding leaves the data shards unchanged.
    /// </summary>
    /// <remarks>
    /// This construction defines the parity bytes of every existing shard set,
    /// so it must never change. It is also the default of klauspost/reedsolomon.
    /// </remarks>
    public static byte[][] BuildCodingMatrix(int dataShards, int totalShards)
    {
        var vandermonde = BuildVandermonde(totalShards, dataShards);
        var inverseOfTopRows = Invert(vandermonde[..dataShards]);

        return Multiply(vandermonde, inverseOfTopRows);
    }

    public static byte[][] Multiply(byte[][] left, byte[][] right)
    {
        var columnCount = right[0].Length;

        return Array.ConvertAll(left, leftRow =>
        {
            var productRow = new byte[columnCount];
            for (var i = 0; i < right.Length; i++)
            {
                AddScaled(source: right[i], factor: leftRow[i], target: productRow);
            }

            return productRow;
        });
    }

    public static byte[][] Invert(byte[][] matrix)
    {
        var size = matrix.Length;

        // Gauss-Jordan elimination: reduce [matrix | identity] to [identity | inverse].
        var augmented = new byte[size][];
        for (var row = 0; row < size; row++)
        {
            augmented[row] = new byte[2 * size];
            matrix[row].CopyTo(augmented[row], 0);
            augmented[row][size + row] = 1;
        }

        for (var pivot = 0; pivot < size; pivot++)
        {
            var candidate = pivot;
            while (candidate < size && augmented[candidate][pivot] == 0)
            {
                candidate++;
            }

            if (candidate == size)
            {
                throw new InvalidOperationException("Matrix is singular.");
            }

            (augmented[pivot], augmented[candidate]) = (augmented[candidate], augmented[pivot]);

            var pivotRow = augmented[pivot];
            Scale(pivotRow, Galois.Inverse(pivotRow[pivot]));

            for (var row = 0; row < size; row++)
            {
                if (row != pivot)
                {
                    AddScaled(source: pivotRow, factor: augmented[row][pivot], target: augmented[row]);
                }
            }
        }

        return Array.ConvertAll(augmented, row => row[size..]);
    }

    // The element at row r and column c is r to the power c. BuildCodingMatrix depends on
    // it, so it is part of the storage format.
    private static byte[][] BuildVandermonde(int rowCount, int columnCount)
    {
        var matrix = new byte[rowCount][];
        for (var row = 0; row < rowCount; row++)
        {
            matrix[row] = new byte[columnCount];
            matrix[row][0] = 1;
            for (var column = 1; column < columnCount; column++)
            {
                matrix[row][column] = Galois.Multiply(matrix[row][column - 1], (byte)row);
            }
        }

        return matrix;
    }

    private static void Scale(Span<byte> row, byte factor)
    {
        var products = Galois.ProductsOf(factor);
        foreach (ref var element in row)
        {
            element = products[element];
        }
    }

    private static void AddScaled(ReadOnlySpan<byte> source, byte factor, Span<byte> target)
    {
        // Decode matrices are mostly identity rows, so this is the common case.
        if (factor == 0)
        {
            return;
        }

        var products = Galois.ProductsOf(factor);
        for (var i = 0; i < source.Length; i++)
        {
            target[i] ^= products[source[i]];
        }
    }
}
