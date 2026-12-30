using ReedSolomon.NET.Internal.Arithmetic;
using ReedSolomon.NET.Internal.Multiplication;

namespace ReedSolomon.NET.Tests.Internal.Multiplication;

/// <summary>
/// Compares <see cref="ShardMultiplier"/> with a byte-by-byte matrix product on
/// each of its paths: serial, split by bytes, and split by outputs.
/// </summary>
public class ShardMultiplierTests
{
    private const int BaseSeed = 2026_1111;
    private const int ParallelWorkers = 4;

    [Fact]
    public void Multiply_MatchesReference_ForSmallShapes()
    {
        // Odd and even inputs, every kernel output count, and several groups.
        (int Inputs, int Outputs)[] shapes = [(1, 1), (2, 1), (3, 2), (4, 3), (5, 4), (10, 4), (7, 5), (9, 9)];
        int[] lengths = [1, 15, 16, 17, 31, 32, 33, 64, 100, 1000];
        foreach (var (inputs, outputs) in shapes)
        {
            foreach (var length in lengths)
            {
                AssertMatchesReference(
                    inputCount: inputs,
                    outputCount: outputs,
                    length,
                    workerCount: 1,
                    seed: BaseSeed + length);
            }
        }
    }

    [Fact]
    public void Multiply_MatchesReference_ForRandomShapes()
    {
        const int ShapeCount = 40;
        for (var seed = BaseSeed; seed < BaseSeed + ShapeCount; seed++)
        {
            var random = new Random(seed);

            // The longest shards span more than two 16 KB tiles.
            AssertMatchesReference(
                inputCount: random.Next(1, 21),
                outputCount: random.Next(1, 11),
                length: random.Next(1, 40_001),
                workerCount: random.Next(2) == 0 ? 1 : ParallelWorkers,
                seed);
        }
    }

    [Theory]
    [InlineData(24, 6, 8_000, true)]
    [InlineData(8, 19, 8_000, true)] // more outputs per worker than one kernel call writes
    [InlineData(8, 6, 70_001, false)] // uneven last range
    [InlineData(200, 1, 6_000, false)] // one output cannot be split
    [InlineData(200, 4, 1_400, false)] // one kernel call writes all outputs
    public void Multiply_MatchesReference_InParallel(int inputCount, int outputCount, int length, bool splitsByOutput)
    {
        var multiplier = new ShardMultiplier(inputCount, ParallelWorkers);
        multiplier
            .ShouldRunInParallel(length, outputCount)
            .ShouldBeTrue();

        multiplier
            .ShouldSplitByOutput(length, outputCount)
            .ShouldBe(splitsByOutput);

        AssertMatchesReference(inputCount, outputCount, length, ParallelWorkers, seed: BaseSeed + length);
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(5, 6)]
    [InlineData(24, 7)] // enough inputs and output groups to copy the inputs
    public void Multiply_MatchesReference_ForShardsLargerThanTheCaches(int inputCount, int outputCount)
    {
        const int BytesLargerThanTheCaches = 32 * 1024 * 1024;
        const int UnevenTail = 77;

        var length = BytesLargerThanTheCaches / (inputCount + outputCount) + UnevenTail;
        var multiplier = new ShardMultiplier(inputCount, ParallelWorkers);
        multiplier
            .ShouldBuffer(length, outputCount)
            .ShouldBe(TileBuffer.IsSupported);

        AssertMatchesReference(inputCount, outputCount, length, ParallelWorkers, seed: BaseSeed);
    }

    [Fact]
    public void OneWorker_NeverRunsInParallel()
    {
        new ShardMultiplier(inputCount: 10, workerCount: 1)
            .ShouldRunInParallel(length: 1024 * 1024, outputCount: 4)
            .ShouldBeFalse();
    }

    private static void AssertMatchesReference(int inputCount, int outputCount, int length, int workerCount, int seed)
    {
        const int InputStart = 5;
        var random = new Random(seed);
        var rows = RandomArrays(random, outputCount, inputCount);
        var inputs = RandomArrays(random, inputCount, InputStart + length);

        // Outputs start with garbage, which must be overwritten.
        var outputs = RandomArrays(random, outputCount, length);

        var product = new ShardProduct(rows, inputs, outputs, InputStart);
        new ShardMultiplier(inputCount, workerCount).Multiply(product, length);

        for (var outputIndex = 0; outputIndex < outputCount; outputIndex++)
        {
            var expected = new byte[length];
            for (var inputIndex = 0; inputIndex < inputCount; inputIndex++)
            {
                for (var i = 0; i < length; i++)
                {
                    expected[i] ^= Galois.Multiply(rows[outputIndex][inputIndex], inputs[inputIndex][InputStart + i]);
                }
            }

            var matches = outputs[outputIndex]
                .AsSpan()
                .SequenceEqual(expected);

            matches.ShouldBeTrue(
                $"output {outputIndex}: {inputCount} inputs, {outputCount} outputs, length {length}, "
                + $"{workerCount} workers, seed {seed}");
        }
    }

    private static byte[][] RandomArrays(Random random, int count, int length)
    {
        var arrays = new byte[count][];
        for (var i = 0; i < count; i++)
        {
            arrays[i] = new byte[length];
            random.NextBytes(arrays[i]);
        }

        return arrays;
    }
}
