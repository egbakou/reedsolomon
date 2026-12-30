using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark.Scenarios;

/// <summary>
/// The throughput counts the source, not the parity.
/// </summary>
public sealed record ConcurrencyScenario(
    int DataShards,
    int ParityShards,
    int ChunkSize,
    int ChunkCount,
    int LatencyMilliseconds,
    int MaxConcurrentOperations) : IThroughputScenario
{
    public int TotalShards => DataShards + ParityShards;

    public int SourceLength => ChunkSize * DataShards * ChunkCount;

    public long BytesPerOp => SourceLength;

    public override string ToString()
        => $"K={DataShards} M={ParityShards} latency={LatencyMilliseconds}ms concurrency={MaxConcurrentOperations}";
}
