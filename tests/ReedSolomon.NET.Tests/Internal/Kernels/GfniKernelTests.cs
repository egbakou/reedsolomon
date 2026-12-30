using ReedSolomon.NET.Internal.Arithmetic;
using ReedSolomon.NET.Internal.Kernels;
using ReedSolomon.NET.Internal.Multiplication;

namespace ReedSolomon.NET.Tests.Internal.Kernels;

/// <summary>
/// Compares <see cref="GfniKernel"/> with byte-by-byte multiplication. The loop also
/// runs with the instruction emulated, because most machines do not have GFNI.
/// </summary>
public class GfniKernelTests
{
    private delegate int Kernel(in ShardProduct product, int inputCount, int start, int length);

    private static readonly Kernel EmulatedMultiply = GfniKernel.MultiplyVectors<EmulatedGfni, ulong>;

    private const int OutputStart = 3;
    private const int InputStart = 5;

    // Written past the end of an output, these bytes would change.
    private const int GuardBytes = 8;

    // Two vectors of 64 bytes, which is what one step of the loop needs at most.
    private const int MaxBytesPerStep = 128;

    [Fact]
    public void Multiply_MatchesReference()
    {
        Assert.SkipUnless(GfniKernel.IsSupported, "This CPU does not have GFNI.");
        AssertMatchesReferenceForEveryShape(GfniKernel.Multiply);
    }

    [Fact]
    public void Loop_MatchesReference_WithEmulatedInstruction()
        => AssertMatchesReferenceForEveryShape(EmulatedMultiply);

    [Fact]
    public void Multiply_MatchesReference_ForEveryCoefficient()
    {
        Assert.SkipUnless(GfniKernel.IsSupported, "This CPU does not have GFNI.");
        for (var coefficient = 0; coefficient < 256; coefficient++)
        {
            AssertMatchesReference(GfniKernel.Multiply, [[(byte)coefficient]], MaxBytesPerStep);
        }
    }

    [Fact]
    public void Loop_LoadsAheadOfTheEndOfLongShards()
    {
        const int ShardLength = 1024 * 1024;
        byte[][] rows = [[3, 7]];
        byte[][] inputs = [RandomBytes(ShardLength, seed: 1), RandomBytes(ShardLength, seed: 2)];
        byte[][] outputs = [new byte[ShardLength]];
        var expected = new byte[MaxBytesPerStep];

        for (var i = 0; i < MaxBytesPerStep; i++)
        {
            var position = ShardLength - MaxBytesPerStep + i;
            var firstProduct = Galois.Multiply(3, inputs[0][position]);
            var secondProduct = Galois.Multiply(7, inputs[1][position]);

            expected[i] = (byte)(firstProduct ^ secondProduct);
        }

        var product = new ShardProduct(rows, inputs, outputs);
        var processedBytes = EmulatedMultiply(
            product,
            inputCount: inputs.Length,
            start: ShardLength - MaxBytesPerStep,
            length: MaxBytesPerStep);

        processedBytes.ShouldBe(MaxBytesPerStep);
        outputs[0]
            .AsSpan(ShardLength - MaxBytesPerStep)
            .SequenceEqual(expected)
            .ShouldBeTrue();
    }

    [Fact]
    public void Loop_RejectsInvalidBuffers()
    {
        var complete = new byte[MaxBytesPerStep];
        var tooShort = new byte[MaxBytesPerStep - 1];
        byte[] row = [1, 2];

        byte[][] inputs = [complete, complete];

        ShouldReject(rows: [row], inputs: [complete, tooShort], outputs: [complete]);
        ShouldReject(rows: [row, row], inputs, outputs: [complete, tooShort]);
        ShouldReject(rows: [row], inputs, outputs: [complete], inputStart: -8);
        ShouldReject(rows: [row], inputs, outputs: [complete, complete]);
        ShouldReject(rows: [], inputs, outputs: []);

        const int RejectedOutputCount = TableKernel.MaxOutputs + 1;
        var tooManyRows = Enumerable.Repeat(row, RejectedOutputCount)
            .ToArray();

        var tooManyOutputs = Enumerable.Range(0, RejectedOutputCount)
            .Select(_ => new byte[MaxBytesPerStep])
            .ToArray();

        ShouldReject(tooManyRows, inputs, tooManyOutputs);
    }

    private static void ShouldReject(byte[][] rows, byte[][] inputs, byte[][] outputs, int inputStart = 0)
    {
        Should.Throw<ArgumentException>(() =>
        {
            var product = new ShardProduct(rows, inputs, outputs, inputStart);
            EmulatedMultiply(product, inputCount: inputs.Length, start: 0, length: MaxBytesPerStep);
        });
    }

    private static void AssertMatchesReferenceForEveryShape(Kernel kernel)
    {
        int[] lengths = [0, 1, 63, 64, 65, 127, 128, 129, 191, 192, 255, 256, 1000, 4099];
        foreach (var inputCount in new[] { 1, 2, 3, 10, 20, 21, 255 })
        {
            for (var outputCount = 1; outputCount <= TableKernel.MaxOutputs; outputCount++)
            {
                foreach (var length in lengths)
                {
                    var random = new Random(length);
                    var rows = Enumerable.Range(0, outputCount)
                        .Select(_ => RandomRow(random, inputCount))
                        .ToArray();
                    AssertMatchesReference(kernel, rows, length);
                }
            }
        }
    }

    private static byte[] RandomRow(Random random, int length)
    {
        var row = new byte[length];
        random.NextBytes(row);

        return row;
    }

    private static void AssertMatchesReference(Kernel kernel, byte[][] rows, int length)
    {
        var inputCount = rows[0].Length;
        var inputs = Enumerable.Range(0, inputCount)
            .Select(inputIndex => RandomBytes(InputStart + OutputStart + length, seed: 1 + inputIndex))
            .ToArray();

        var outputs = Enumerable.Range(0, rows.Length)
            .Select(outputIndex => RandomBytes(OutputStart + length + GuardBytes, seed: 1000 + outputIndex))
            .ToArray();
        var expected = DeepCopy(outputs);

        var product = new ShardProduct(rows, inputs, outputs, InputStart);
        var processedBytes = kernel(product, inputCount, OutputStart, length);

        processedBytes.ShouldBeLessThanOrEqualTo(length);
        (length - processedBytes).ShouldBeLessThan(MaxBytesPerStep);
        for (var outputIndex = 0; outputIndex < rows.Length; outputIndex++)
        {
            for (var i = OutputStart; i < OutputStart + processedBytes; i++)
            {
                byte sum = 0;
                for (var inputIndex = 0; inputIndex < inputCount; inputIndex++)
                {
                    sum ^= Galois.Multiply(rows[outputIndex][inputIndex], inputs[inputIndex][InputStart + i]);
                }

                expected[outputIndex][i] = sum;
            }

            var matches = outputs[outputIndex]
                .AsSpan()
                .SequenceEqual(expected[outputIndex]);

            matches.ShouldBeTrue(
                $"output {outputIndex} of {rows.Length}, {inputCount} inputs, length {length}, "
                + $"first coefficient {rows[0][0]}");
        }
    }
}
