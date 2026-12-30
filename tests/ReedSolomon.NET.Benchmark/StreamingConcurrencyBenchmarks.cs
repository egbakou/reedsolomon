using BenchmarkDotNet.Attributes;
using ReedSolomon.NET.Benchmark.Scenarios;
using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark;

/// <summary>
/// Measures <see cref="ReedSolomonStreamOptions.MaxConcurrentReads"/> and
/// <see cref="ReedSolomonStreamOptions.MaxConcurrentWrites"/> on slow streams, which are
/// what they are for. On streams in memory they only cost time.
/// </summary>
[Config(typeof(ThroughputConfig))]
public class StreamingConcurrencyBenchmarks
{
    // Small sources, because the time is spent waiting.
    public static IEnumerable<ConcurrencyScenario> Scenarios()
        => [
            new(
                DataShards: 4,
                ParityShards: 2,
                ChunkSize: 64 * 1024,
                ChunkCount: 4,
                LatencyMilliseconds: 5,
                MaxConcurrentOperations: 1),
            new(
                DataShards: 4,
                ParityShards: 2,
                ChunkSize: 64 * 1024,
                ChunkCount: 4,
                LatencyMilliseconds: 5,
                MaxConcurrentOperations: 6),
        ];

    [ParamsSource(nameof(Scenarios))]
    public ConcurrencyScenario Scenario { get; set; } = null!;

    private ReedSolomonCodec _codec = null!;
    private ReedSolomonStreamOptions _options = null!;
    private byte[] _sourceBytes = null!;
    private byte[][] _encodedShards = null!;
    private LatencyStream[] _writers = null!;
    private MemoryStream _destination = null!;
    private Stream?[] _readers = null!;

    [GlobalSetup]
    public void Setup()
    {
        _codec = new ReedSolomonCodec(Scenario.DataShards, Scenario.ParityShards);
        _options = new ReedSolomonStreamOptions
        {
            ChunkSize = Scenario.ChunkSize,
            MaxConcurrentReads = Scenario.MaxConcurrentOperations,
            MaxConcurrentWrites = Scenario.MaxConcurrentOperations,
        };

        _sourceBytes = BenchmarkData.RandomBytes(Scenario.SourceLength, seed: 11);
        _encodedShards = _codec.Split(_sourceBytes);
        _codec.Encode(_encodedShards);

        _writers = new LatencyStream[Scenario.TotalShards];
        for (var i = 0; i < Scenario.TotalShards; i++)
        {
            _writers[i] = new LatencyStream(Scenario.LatencyMilliseconds);
        }

        _destination = new MemoryStream(capacity: Scenario.SourceLength);
        _readers = new Stream?[Scenario.TotalShards];
    }

    [IterationSetup(Target = nameof(EncodeToLatencyBoundWriters))]
    public void ResetWriters()
    {
        foreach (var writer in _writers)
        {
            writer.Reset();
        }
    }

    [Benchmark(Description = "EncodeAsync (latency-bound writers)")]
    public async Task EncodeToLatencyBoundWriters()
    {
        await using var source = new MemoryStream(_sourceBytes);
        await _codec.EncodeAsync(source, _writers, _options);
    }

    [IterationSetup(Target = nameof(DecodeFromLatencyBoundReaders))]
    public void ResetReaders()
    {
        _destination.Position = 0;
        _destination.SetLength(0);

        for (var i = 0; i < Scenario.TotalShards; i++)
        {
            _readers[i]?.Dispose();
            _readers[i] = new LatencyStream(_encodedShards[i], Scenario.LatencyMilliseconds);
        }
    }

    [Benchmark(Description = "DecodeAsync (latency-bound readers)")]
    public Task DecodeFromLatencyBoundReaders()
        => _codec.DecodeAsync(_readers, _destination, _sourceBytes.LongLength, _options);
}
