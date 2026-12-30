using ReedSolomon.NET.Internal.Kernels;

namespace ReedSolomon.NET.Internal.Multiplication;

/// <summary>
/// Computes a <see cref="ShardProduct"/>, using several cores when it is large
/// enough to pay off.
/// </summary>
internal sealed class ShardMultiplier(int inputCount, int workerCount)
{
    /// <summary>
    /// GF(2^8) multiplications (length x inputs x outputs) that one core finishes
    /// about as fast as several cores can be put to work.
    /// </summary>
    private static readonly int MinMultiplicationsToRunInParallel =
        GfniKernel.IsSupported ? GfniMinMultiplicationsToRunInParallel : TableMinMultiplicationsToRunInParallel;

    private const int GfniMinMultiplicationsToRunInParallel = 1024 * 1024;
    private const int TableMinMultiplicationsToRunInParallel = 384 * 1024;

    /// <summary>
    /// Shards too short to give every worker this much are split by output instead,
    /// unless one kernel call can write all outputs.
    /// </summary>
    private const int MinBytesPerWorker = 2 * 1024;

    /// <summary>
    /// Small enough for the outputs to stay in cache while every input is added to them.
    /// </summary>
    private const int TileSize = 16 * 1024;

    /// <summary>
    /// For several cores. On one core a <see cref="TileBuffer"/> is slower as often as
    /// it is faster.
    /// </summary>
    private const int MinTotalLengthToBuffer = 32 * 1024 * 1024;

    private const int MinInputsToCopy = 24;

    private const int CacheLineSize = 64;

    private readonly ParallelOptions _parallelOptions = new() { MaxDegreeOfParallelism = workerCount };

    public void Multiply(in ShardProduct product, int length)
    {
        if (ShouldRunInParallel(length, product.OutputCount) is false)
        {
            MultiplyRange(product, start: 0, length);
        }
        else if (ShouldSplitByOutput(length, product.OutputCount))
        {
            MultiplyOutputsInParallel(product, length);
        }
        else if (ShouldBuffer(length, product.OutputCount))
        {
            MultiplyBufferedRangesInParallel(product, length);
        }
        else
        {
            MultiplyRangesInParallel(product, length);
        }
    }

    internal bool ShouldRunInParallel(int length, int outputCount)
    {
        var multiplications = (long)length * inputCount * outputCount;

        return workerCount > 1 && multiplications > MinMultiplicationsToRunInParallel;
    }

    internal bool ShouldSplitByOutput(int length, int outputCount)
        => outputCount > TableKernel.MaxOutputs && length < (long)workerCount * MinBytesPerWorker;

    internal bool ShouldBuffer(int length, int outputCount)
    {
        var totalLength = (long)length * (inputCount + outputCount);

        return TileBuffer.IsSupported && totalLength >= MinTotalLengthToBuffer;
    }

    // Each lambda lives in its own method. In Multiply, its closure would be
    // allocated even when the serial branch runs.

    private void MultiplyOutputsInParallel(ShardProduct product, int length)
    {
        var evenShare = DivideRoundingUp(product.OutputCount, workerCount);
        var outputsPerGroup = Math.Min(evenShare, TableKernel.MaxOutputs);
        var groupCount = DivideRoundingUp(product.OutputCount, outputsPerGroup);

        Parallel.For(0, groupCount, _parallelOptions, groupIndex =>
        {
            var firstOutput = groupIndex * outputsPerGroup;
            var groupSize = Math.Min(outputsPerGroup, product.OutputCount - firstOutput);
            var groupProduct = product.SelectOutputs(firstOutput, groupSize);

            MultiplyRange(groupProduct, start: 0, length);
        });
    }

    private void MultiplyRangesInParallel(ShardProduct product, int length)
    {
        var bytesPerWorker = BytesPerWorker(length);
        var rangeCount = DivideRoundingUp(length, bytesPerWorker);
        Parallel.For(0, rangeCount, _parallelOptions, rangeIndex =>
        {
            var start = rangeIndex * bytesPerWorker;
            var rangeLength = Math.Min(bytesPerWorker, length - start);
            MultiplyRange(product, start, rangeLength);
        });
    }

    private void MultiplyBufferedRangesInParallel(ShardProduct product, int length)
    {
        var bytesPerWorker = BytesPerWorker(length);
        var copiesInputs = product.OutputCount > TableKernel.MaxOutputs && inputCount >= MinInputsToCopy;
        var copiedInputCount = copiesInputs ? inputCount : 0;
        var rangeCount = DivideRoundingUp(length, bytesPerWorker);

        Parallel.For(0, rangeCount, _parallelOptions, rangeIndex =>
        {
            using var buffer = new TileBuffer(TileSize, copiedInputCount);
            var start = rangeIndex * bytesPerWorker;
            var remaining = Math.Min(bytesPerWorker, length - start);

            while (remaining > 0)
            {
                var tileLength = Math.Min(TileSize, remaining);
                buffer.Multiply(multiplier: this, product, start, tileLength);

                start += tileLength;
                remaining -= tileLength;
            }
        });
    }

    // Whole cache lines per worker, so two workers share at most the line at their
    // boundary, and only when the array is not aligned.
    private int BytesPerWorker(int length)
    {
        var evenShare = DivideRoundingUp(length, workerCount);
        var bytesPerWorker = Math.Max(evenShare, MinBytesPerWorker);
        var cacheLinesPerWorker = DivideRoundingUp(bytesPerWorker, CacheLineSize);

        return cacheLinesPerWorker * CacheLineSize;
    }

    private void MultiplyRange(in ShardProduct product, int start, int length)
    {
        while (length > 0)
        {
            var tileLength = Math.Min(TileSize, length);
            for (var firstOutput = 0; firstOutput < product.OutputCount; firstOutput += TableKernel.MaxOutputs)
            {
                var groupSize = Math.Min(TableKernel.MaxOutputs, product.OutputCount - firstOutput);
                var groupProduct = product.SelectOutputs(firstOutput, groupSize);
                MultiplyTile(groupProduct, start, tileLength);
            }

            start += tileLength;
            length -= tileLength;
        }
    }

    /// <summary>
    /// Computes one range of up to <see cref="TableKernel.MaxOutputs"/> outputs on the
    /// calling thread.
    /// </summary>
    internal void MultiplyTile(in ShardProduct product, int start, int length)
    {
        var multipliedBytes = GfniKernel.Multiply(product, inputCount, start, length);
        if (multipliedBytes < length)
        {
            MultiplyInputPairs(product, start + multipliedBytes, length - multipliedBytes);
        }
    }

    private void MultiplyInputPairs(in ShardProduct product, int start, int length)
    {
        var rows = product.Rows.Span;
        var outputs = product.Outputs.Span;
        var inputs = product.Inputs;
        var inputStart = product.InputStart + start;

        for (var inputIndex = 0; inputIndex + 1 < inputCount; inputIndex += 2)
        {
            var dataA = inputs[inputIndex].AsSpan(inputStart, length);
            var dataB = inputs[inputIndex + 1].AsSpan(inputStart, length);
            var inputA = new KernelInput(dataA, rows, column: inputIndex);
            var inputB = new KernelInput(dataB, rows, column: inputIndex + 1);

            if (inputIndex == 0)
            {
                TableKernel.Multiply<OverwritePass>(inputA, inputB, outputs, start);
            }
            else
            {
                TableKernel.Multiply<AccumulatePass>(inputA, inputB, outputs, start);
            }
        }

        if (int.IsOddInteger(inputCount))
        {
            AddLastInput(product, start, length);
        }
    }

    // Apart from MultiplyInputPairs, because its locals would slow that loop down for
    // small shards.
    private void AddLastInput(in ShardProduct product, int start, int length)
    {
        var outputs = product.Outputs.Span;
        if (inputCount == 1)
        {
            foreach (var output in outputs)
            {
                output
                    .AsSpan(start, length)
                    .Clear();
            }
        }

        var lastIndex = inputCount - 1;
        var lastData = product.Inputs[lastIndex].AsSpan(product.InputStart + start, length);
        var lastInput = new KernelInput(lastData, product.Rows.Span, column: lastIndex);

        TableKernel.Multiply<SingleInputPass>(inputA: lastInput, inputB: lastInput, outputs, start);
    }

    // Not (value + divisor - 1) / divisor, which overflows for shards near 2 GB.
    private static int DivideRoundingUp(int value, int divisor)
        => (value - 1) / divisor + 1;
}
