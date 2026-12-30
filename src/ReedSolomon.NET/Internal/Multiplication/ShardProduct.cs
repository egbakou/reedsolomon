namespace ReedSolomon.NET.Internal.Multiplication;

/// <summary>
/// A matrix product over shards: output k is the sum over j of
/// <c>Rows[k][j] x Inputs[j]</c>. Encoding, verifying, and rebuilding differ only
/// in these values.
/// </summary>
/// <remarks>
/// No output may also be an input. Inputs beyond the columns of a row are ignored.
/// <paramref name="InputStart"/> does not shift the outputs.
/// </remarks>
internal readonly record struct ShardProduct(
    ReadOnlyMemory<byte[]> Rows,
    byte[][] Inputs,
    ReadOnlyMemory<byte[]> Outputs,
    int InputStart = 0)
{
    public int OutputCount => Rows.Length;

    public ShardProduct SelectOutputs(int firstOutput, int count)
        => this with
        {
            Rows = Rows.Slice(firstOutput, count),
            Outputs = Outputs.Slice(firstOutput, count),
        };
}
