using BenchmarkDotNet.Attributes;
using ReedSolomon.NET.Benchmark.Scenarios;
using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark;

/// <summary>
/// Compares <see cref="ReedSolomonCodec.Update(byte[][], int, ReadOnlySpan{byte})"/>
/// with a full <see cref="ReedSolomonCodec.Encode(byte[][])"/> after one data shard
/// changes.
/// </summary>
[Config(typeof(ThroughputConfig))]
public class UpdateBenchmarks
{
    public static IEnumerable<UpdateScenario> Scenarios()
        => [
            new(DataShards: 10, ParityShards: 4, ShardSize: 1024),
            new(DataShards: 10, ParityShards: 4, ShardSize: 64 * 1024),
            new(DataShards: 10, ParityShards: 4, ShardSize: 1 * 1024 * 1024),
            new(DataShards: 10, ParityShards: 4, ShardSize: 16 * 1024 * 1024),
            new(DataShards: 17, ParityShards: 3, ShardSize: 1 * 1024 * 1024),
            new(DataShards: 32, ParityShards: 16, ShardSize: 1 * 1024 * 1024),
            new(DataShards: 64, ParityShards: 4, ShardSize: 1 * 1024 * 1024),
        ];

    [ParamsSource(nameof(Scenarios))]
    public UpdateScenario Scenario { get; set; } = null!;

    private ReedSolomonCodec _codec = null!;
    private byte[][] _shards = null!;
    private byte[] _newData = null!;

    [GlobalSetup]
    public void Setup()
    {
        _codec = new ReedSolomonCodec(Scenario.DataShards, Scenario.ParityShards);
        _shards = BenchmarkData.MakeEncodedShards(_codec, Scenario.ShardSize, seed: 3);
        _newData = BenchmarkData.RandomBytes(Scenario.ShardSize, seed: 99);
    }

    // The shard need not be restored: writing the same data again takes as long, and
    // IterationSetup would allow only one call per iteration.
    [Benchmark(Baseline = true, Description = "Full re-encode")]
    public void FullReEncode()
    {
        _newData.CopyTo(_shards[0], 0);
        _codec.Encode(_shards);
    }

    [Benchmark(Description = "Incremental Update")]
    public void IncrementalUpdate()
        => _codec.Update(_shards, shardIndex: 0, _newData);
}
