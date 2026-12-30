using BenchmarkDotNet.Attributes;
using ReedSolomon.NET.Benchmark.Scenarios;
using ReedSolomon.NET.Benchmark.Throughput;
using ReedSolomon.NET.Internal.Kernels;

namespace ReedSolomon.NET.Benchmark;

/// <summary>
/// One <see cref="TableKernel"/> call on buffers that fit in the L1 or L2
/// cache, for each number of outputs. Compares kernels without the effects of
/// memory bandwidth, tiling, or threads.
/// </summary>
[Config(typeof(ThroughputConfig))]
public class KernelBenchmarks
{
    // One row per output, one column per input. Zero and one would be cheaper
    // to compute in some kernels, so neither is here.
    private static readonly byte[][] Rows = [[0x14, 0x12], [0x12, 0x14], [0x1C, 0x1B], [0x1B, 0x1C]];

    public static IEnumerable<KernelScenario> Scenarios()
        => from length in new[] { 1024, 16 * 1024 }
           from outputCount in Enumerable.Range(1, TableKernel.MaxOutputs)
           select new KernelScenario(length, outputCount);

    [ParamsSource(nameof(Scenarios))]
    public KernelScenario Scenario { get; set; } = null!;

    private byte[][] _inputs = null!;
    private byte[][] _outputs = null!;

    [GlobalSetup]
    public void Setup()
    {
        _inputs = BenchmarkData.MakeShards(
            dataShards: 2,
            parityShards: 0,
            Scenario.Length,
            seed: 6);

        _outputs = BenchmarkData.MakeShards(
            dataShards: Scenario.OutputCount,
            parityShards: 0,
            Scenario.Length,
            seed: 7);
    }

    [Benchmark(Baseline = true, Description = "Overwrite")]
    public void Overwrite()
        => Multiply<OverwritePass>();

    [Benchmark(Description = "XOR into outputs")]
    public void Accumulate()
        => Multiply<AccumulatePass>();

    [Benchmark(Description = "Difference (Update)")]
    public void Difference()
        => Multiply<DifferencePass>();

    private void Multiply<TPass>()
        where TPass : struct, IKernelPass
    {
        var firstInput = new KernelInput(_inputs[0], Rows, column: 0);
        var secondInput = new KernelInput(_inputs[1], Rows, column: 1);
        TableKernel.Multiply<TPass>(firstInput, secondInput, _outputs, outputStart: 0);
    }
}
