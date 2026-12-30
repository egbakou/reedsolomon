using BenchmarkDotNet.Attributes;
using ReedSolomon.NET.Benchmark.Scenarios;
using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark;

/// <summary>
/// Compares the stream operations, on streams in memory, with
/// <see cref="ReedSolomonCodec.Encode(byte[][])"/> on the same data.
/// </summary>
[Config(typeof(ThroughputConfig))]
public class StreamingBenchmarks
{
    private const int MissingShardCount = 2;

    public static IEnumerable<StreamingScenario> Scenarios()
        => [
            new(DataShards: 10, ParityShards: 4, FileSizeBytes: 16 * 1024 * 1024, ChunkSize: 64 * 1024),
            new(DataShards: 10, ParityShards: 4, FileSizeBytes: 64 * 1024 * 1024, ChunkSize: 256 * 1024),
            new(DataShards: 10, ParityShards: 4, FileSizeBytes: 256 * 1024 * 1024, ChunkSize: 256 * 1024),
        ];

    [ParamsSource(nameof(Scenarios))]
    public StreamingScenario Scenario { get; set; } = null!;

    private ReedSolomonCodec _codec = null!;
    private ReedSolomonStreamOptions _streamOptions = null!;
    private byte[] _sourceBytes = null!;
    private byte[][] _inMemoryShards = null!;
    private MemoryStream _destination = null!;
    private Stream[] _allReaders = null!;
    private Stream?[] _remainingReaders = null!;
    private Stream?[] _rebuiltWriters = null!;
    private MemoryStream[] _shardWriters = null!;

    // Everything is created here, so that the memory column shows only what the codec
    // allocates.
    [GlobalSetup]
    public async Task Setup()
    {
        _codec = new ReedSolomonCodec(Scenario.DataShards, Scenario.ParityShards);
        _streamOptions = new ReedSolomonStreamOptions { ChunkSize = Scenario.ChunkSize };
        _sourceBytes = BenchmarkData.RandomBytes(Scenario.FileSizeBytes, seed: 5);
        _inMemoryShards = _codec.Split(_sourceBytes);
        _codec.Encode(_inMemoryShards);

        // DecodeAsync needs the layout of EncodeAsync, which differs from that of Split.
        _shardWriters = [.. _inMemoryShards.Select(shard => new MemoryStream(capacity: shard.Length))];
        await StreamingEncode();
        _allReaders = [.. _shardWriters.Select(writer => new MemoryStream(writer.ToArray(), writable: false))];
        _remainingReaders = [.. _allReaders.Select((reader, index) => index < MissingShardCount ? null : reader)];
        _rebuiltWriters = [.. _shardWriters.Select((writer, index) => index < MissingShardCount ? writer : null)];
        _destination = new MemoryStream(capacity: Scenario.FileSizeBytes);
    }

    [Benchmark(Baseline = true, Description = "In-memory Encode")]
    public byte InMemoryEncode()
    {
        _codec.Encode(_inMemoryShards);

        return _inMemoryShards[Scenario.DataShards][0];
    }

    // The methods below rewind the streams themselves, which takes no measurable time.
    // IterationSetup would allow only one call per iteration.
    [Benchmark(Description = "EncodeAsync (single source)")]
    public async Task StreamingEncode()
    {
        Rewind(_shardWriters);

        await using var source = new MemoryStream(_sourceBytes);
        await _codec.EncodeAsync(source, _shardWriters, _streamOptions);
    }

    [Benchmark(Description = "DecodeAsync (2 missing data shards)")]
    public Task StreamingDecodeWithMissingShards()
    {
        Rewind(_allReaders);
        _destination.Position = 0;

        return _codec.DecodeAsync(_remainingReaders, _destination, _sourceBytes.LongLength, _streamOptions);
    }

    [Benchmark(Description = "ReconstructAsync (2 missing shards)")]
    public Task StreamingReconstruct()
    {
        Rewind(_allReaders);
        Rewind(_shardWriters);

        return _codec.ReconstructAsync(_remainingReaders, _rebuiltWriters, _streamOptions);
    }

    [Benchmark(Description = "VerifyAsync (all shards)")]
    public Task<bool> StreamingVerify()
    {
        Rewind(_allReaders);

        return _codec.VerifyAsync(_allReaders, _streamOptions);
    }

    private static void Rewind(Stream[] streams)
    {
        foreach (var stream in streams)
        {
            stream.Position = 0;
        }
    }
}
