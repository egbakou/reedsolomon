using ReedSolomon.NET.Internal.Arithmetic;
using ReedSolomon.NET.Internal.Kernels;

namespace ReedSolomon.NET.Tests.Internal.Kernels;

/// <summary>
/// Compares the kernel with byte-by-byte multiplication. Only the instruction
/// set of this machine runs; AGENTS.md lists the settings that select the others.
/// </summary>
public class TableKernelTests
{
    // One row per output, one column per input. Zero and one are the values most
    // likely to hide a mistake.
    private static readonly byte[][] MixedRows = [[0x00, 0x07], [0x01, 0x8E], [0x1D, 0x00], [0xFF, 0x2B]];

    // Written past the end of an output or into an unused one, these bytes
    // would change.
    private const int GuardBytes = 8;

    /// <summary>
    /// Every length up to four 32-byte vectors, then lengths with many vectors
    /// and with and without a tail.
    /// </summary>
    private static readonly int[] Lengths = [.. Enumerable.Range(0, 130), 1024, 4099];

    [Fact]
    public void OverwritePass_MatchesReference()
        => AssertMatchesReferenceForEveryShape<OverwritePass>();

    [Fact]
    public void AccumulatePass_MatchesReference()
        => AssertMatchesReferenceForEveryShape<AccumulatePass>();

    [Fact]
    public void SingleInputPass_MatchesReference()
        => AssertMatchesReferenceForEveryShape<SingleInputPass>();

    [Fact]
    public void DifferencePass_MatchesReference()
        => AssertMatchesReferenceForEveryShape<DifferencePass>();

    [Fact]
    public void Multiply_MatchesReference_ForEveryCoefficient()
    {
        // One 32-byte vector, one 16-byte vector, and a scalar tail.
        const int ShardLength = 32 + 16 + 3;
        for (var coefficient = 0; coefficient < 256; coefficient++)
        {
            byte[] row = [(byte)coefficient, (byte)(coefficient + 1)];
            AssertMatchesReference<OverwritePass>([row, row, row, row], ShardLength, start: 0);
        }
    }

    [Fact]
    public void Multiply_RejectsInvalidBuffers()
    {
        var input = new byte[32];
        var output = new byte[32];
        var tooShort = new byte[31];

        Should.Throw<ArgumentException>(() => Multiply(input, input, []));
        Should.Throw<ArgumentException>(() => Multiply(input, input, [output, output, output, output, output]));
        Should.Throw<ArgumentException>(() => Multiply(input, tooShort, [output]));
        Should.Throw<ArgumentException>(() => Multiply(input, input, [output, tooShort]));
    }

    private static void Multiply(byte[] inputA, byte[] inputB, byte[][] outputs)
    {
        byte[][] rows = [[1]];
        var kernelInputA = new KernelInput(inputA, rows, column: 0);
        var kernelInputB = new KernelInput(inputB, rows, column: 0);

        TableKernel.Multiply<OverwritePass>(kernelInputA, kernelInputB, outputs, outputStart: 0);
    }

    private static void AssertMatchesReferenceForEveryShape<TPass>()
        where TPass : struct, IKernelPass
    {
        const int OutputStart = 3;
        foreach (var length in Lengths)
        {
            for (var outputCount = 1; outputCount <= TableKernel.MaxOutputs; outputCount++)
            {
                AssertMatchesReference<TPass>(MixedRows[..outputCount], length, OutputStart);
            }
        }
    }

    private static void AssertMatchesReference<TPass>(byte[][] rows, int length, int start)
        where TPass : struct, IKernelPass
    {
        var inputA = RandomBytes(length, seed: 1);
        var inputB = RandomBytes(length, seed: 2);
        var outputs = Enumerable.Range(0, TableKernel.MaxOutputs)
            .Select(outputIndex => RandomBytes(start + length + GuardBytes, seed: 3 + outputIndex))
            .ToArray();
        var expected = DeepCopy(outputs);

        for (var outputIndex = 0; outputIndex < rows.Length; outputIndex++)
        {
            for (var i = 0; i < length; i++)
            {
                var valueA = TPass.MultipliesDifference ? inputA[i] ^ inputB[i] : inputA[i];
                var valueB = TPass.MultipliesSecondInput ? inputB[i] : 0;
                var productA = Galois.Multiply(rows[outputIndex][0], (byte)valueA);
                var productB = Galois.Multiply(rows[outputIndex][1], (byte)valueB);
                var sum = productA ^ productB;
                var previousValue = TPass.Overwrites ? 0 : expected[outputIndex][start + i];

                expected[outputIndex][start + i] = (byte)(previousValue ^ sum);
            }
        }

        var kernelInputA = new KernelInput(inputA, rows, column: 0);
        var kernelInputB = new KernelInput(inputB, rows, column: 1);
        TableKernel.Multiply<TPass>(kernelInputA, kernelInputB, outputs.AsSpan(0, rows.Length), start);

        for (var outputIndex = 0; outputIndex < outputs.Length; outputIndex++)
        {
            var matches = outputs[outputIndex]
                .AsSpan()
                .SequenceEqual(expected[outputIndex]);

            matches.ShouldBeTrue(
                $"output {outputIndex} of {rows.Length}, length {length}, {typeof(TPass).Name}, "
                + $"first row {rows[0][0]}, {rows[0][1]}");
        }
    }
}
