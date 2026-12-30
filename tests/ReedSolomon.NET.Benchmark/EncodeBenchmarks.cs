using BenchmarkDotNet.Attributes;
using ReedSolomon.NET.Benchmark.Scenarios;
using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark;

/// <summary>
/// Measures <see cref="ReedSolomonCodec.Encode(byte[][])"/> and
/// <see cref="ReedSolomonCodec.Verify(byte[][])"/> on every core.
/// </summary>
[Config(typeof(ThroughputConfig))]
public class EncodeBenchmarks
{
    /// <summary>
    /// Common storage shapes. The 4 MB and 16 MB rows are typical object-storage
    /// shard sizes, and (128, 128) is the most expensive shape there is.
    /// </summary>
    public static IEnumerable<EncodeScenario> Scenarios()
        => [
            new(DataShards: 4, ParityShards: 2, ShardSize: 1 * 1024 * 1024),
            new(DataShards: 10, ParityShards: 4, ShardSize: 1024),
            new(DataShards: 10, ParityShards: 4, ShardSize: 64 * 1024),
            new(DataShards: 10, ParityShards: 4, ShardSize: 1 * 1024 * 1024),
            new(DataShards: 10, ParityShards: 4, ShardSize: 4 * 1024 * 1024),
            new(DataShards: 10, ParityShards: 4, ShardSize: 16 * 1024 * 1024),
            new(DataShards: 17, ParityShards: 3, ShardSize: 1 * 1024 * 1024),
            new(DataShards: 32, ParityShards: 16, ShardSize: 1 * 1024 * 1024),
            new(DataShards: 64, ParityShards: 4, ShardSize: 4 * 1024 * 1024),
            new(DataShards: 128, ParityShards: 128, ShardSize: 1024),
        ];

    [ParamsSource(nameof(Scenarios))]
    public EncodeScenario Scenario { get; set; } = null!;

    private ReedSolomonCodec _codec = null!;
    private byte[][] _shards = null!;

    [GlobalSetup]
    public void Setup()
    {
        _codec = new ReedSolomonCodec(Scenario.DataShards, Scenario.ParityShards);
        _shards = BenchmarkData.MakeShards(Scenario.DataShards, Scenario.ParityShards, Scenario.ShardSize, seed: 1);
        _codec.Encode(_shards);
    }

    // Without IterationSetup, which would allow only one call per iteration. The result
    // is returned so that the JIT cannot remove the work.
    [Benchmark(Description = "Encode")]
    public byte Encode()
    {
        _codec.Encode(_shards);

        return _shards[Scenario.DataShards][0];
    }

    [Benchmark(Description = "Verify")]
    public bool Verify()
        => _codec.Verify(_shards);
}
