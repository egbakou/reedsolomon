using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark.Scenarios;

/// <summary>
/// The throughput counts the two inputs, as the encode benchmarks do.
/// </summary>
public sealed record KernelScenario(int Length, int OutputCount) : IThroughputScenario
{
    public long BytesPerOp => 2L * Length;

    public override string ToString()
        => $"len={Length} outputs={OutputCount}";
}
