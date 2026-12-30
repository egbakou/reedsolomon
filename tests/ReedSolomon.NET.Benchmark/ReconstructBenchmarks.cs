using BenchmarkDotNet.Attributes;
using ReedSolomon.NET.Benchmark.Scenarios;
using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark;

/// <summary>
/// Measures reconstruction of lost data and parity shards, with and without cached
/// decode matrices.
/// </summary>
[Config(typeof(ThroughputConfig))]
public class ReconstructBenchmarks
{
    public static IEnumerable<ReconstructScenario> Scenarios()
        => [
            new(DataShards: 5, ParityShards: 2, ShardSize: 1 * 1024 * 1024, MissingDataShards: 2),
            new(DataShards: 10, ParityShards: 4, ShardSize: 1024, MissingDataShards: 4),
            new(DataShards: 10, ParityShards: 4, ShardSize: 64 * 1024, MissingDataShards: 1),
            new(DataShards: 10, ParityShards: 4, ShardSize: 64 * 1024, MissingDataShards: 4),
            new(DataShards: 10, ParityShards: 4, ShardSize: 64 * 1024, MissingDataShards: 1, MissingParityShards: 1),
            new(DataShards: 10, ParityShards: 4, ShardSize: 64 * 1024, MissingDataShards: 0, MissingParityShards: 1),
            new(DataShards: 10, ParityShards: 4, ShardSize: 1 * 1024 * 1024, MissingDataShards: 1),
            new(DataShards: 10, ParityShards: 4, ShardSize: 1 * 1024 * 1024, MissingDataShards: 4),
            new(DataShards: 10, ParityShards: 4, ShardSize: 16 * 1024 * 1024, MissingDataShards: 1),
            new(DataShards: 10, ParityShards: 4, ShardSize: 16 * 1024 * 1024, MissingDataShards: 4),
            new(DataShards: 17, ParityShards: 3, ShardSize: 1 * 1024 * 1024, MissingDataShards: 3),
            new(DataShards: 32, ParityShards: 16, ShardSize: 1 * 1024 * 1024, MissingDataShards: 1),
            new(DataShards: 32, ParityShards: 16, ShardSize: 1 * 1024 * 1024, MissingDataShards: 16),
        ];

    [ParamsSource(nameof(Scenarios))]
    public ReconstructScenario Scenario { get; set; } = null!;

    [Params(true, false)]
    public bool CacheDecodeMatrices { get; set; }

    private ReedSolomonCodec _codec = null!;
    private byte[][] _shards = null!;
    private int[] _lostIndices = null!;
    private byte[][] _rebuiltArrays = null!;
    private byte[][] _oneRebuiltArray = null!;

    [GlobalSetup]
    public void Setup()
    {
        _codec = new ReedSolomonCodec(
            Scenario.DataShards,
            Scenario.ParityShards,
            new ReedSolomonOptions { MaxCachedDecodeMatrices = CacheDecodeMatrices ? -1 : 0 });

        _shards = BenchmarkData.MakeEncodedShards(_codec, Scenario.ShardSize, seed: 2);
        _lostIndices =
        [
            .. Enumerable.Range(0, Scenario.MissingDataShards),
            .. Enumerable.Range(Scenario.DataShards, Scenario.MissingParityShards),
        ];

        _rebuiltArrays = new byte[Scenario.TotalShards][];
        foreach (var index in _lostIndices)
        {
            _rebuiltArrays[index] = new byte[Scenario.ShardSize];
        }

        var firstLost = _lostIndices[0];

        _oneRebuiltArray = new byte[Scenario.TotalShards][];
        _oneRebuiltArray[firstLost] = _rebuiltArrays[firstLost];
    }

    // Each call has to lose the shards again, or the next one would have nothing to do.
    // IterationSetup would allow only one call per iteration.
    private void LoseShards()
    {
        foreach (var index in _lostIndices)
        {
            _shards[index] = null!;
        }
    }

    [Benchmark(Description = "Reconstruct (data + parity)")]
    public void Reconstruct()
    {
        LoseShards();
        _codec.Reconstruct(_shards);
    }

    [Benchmark(Description = "Reconstruct into own arrays")]
    public void ReconstructInto()
    {
        LoseShards();
        _codec.Reconstruct(_shards, _rebuiltArrays);
    }

    [Benchmark(Description = "Reconstruct one shard into own array")]
    public void ReconstructOneInto()
    {
        LoseShards();
        _codec.Reconstruct(_shards, _oneRebuiltArray);
    }

    [Benchmark(Description = "ReconstructData only")]
    public void ReconstructData()
    {
        LoseShards();
        _codec.ReconstructData(_shards);
    }
}
