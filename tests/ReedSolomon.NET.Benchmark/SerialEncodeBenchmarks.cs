using BenchmarkDotNet.Attributes;
using ReedSolomon.NET.Benchmark.Scenarios;
using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark;

/// <summary>
/// Measures <see cref="ReedSolomonCodec.Encode(byte[][])"/> on one core, where the
/// kernels are the limit. On every core, as in <see cref="EncodeBenchmarks"/>, large
/// shards are limited by the memory.
/// </summary>
[Config(typeof(ThroughputConfig))]
public class SerialEncodeBenchmarks
{
    public static IEnumerable<EncodeScenario> Scenarios()
        => EncodeBenchmarks.Scenarios();

    [ParamsSource(nameof(Scenarios))]
    public EncodeScenario Scenario { get; set; } = null!;

    private ReedSolomonCodec _codec = null!;
    private byte[][] _shards = null!;

    [GlobalSetup]
    public void Setup()
    {
        _codec = new ReedSolomonCodec(
            Scenario.DataShards,
            Scenario.ParityShards,
            new ReedSolomonOptions { MaxDegreeOfParallelism = 1 });

        _shards = BenchmarkData.MakeShards(Scenario.DataShards, Scenario.ParityShards, Scenario.ShardSize, seed: 1);
        _codec.Encode(_shards);
    }

    // The result is returned so that the JIT cannot remove the work.
    [Benchmark(Description = "Encode (1 worker)")]
    public byte Encode()
    {
        _codec.Encode(_shards);

        return _shards[Scenario.DataShards][0];
    }
}
