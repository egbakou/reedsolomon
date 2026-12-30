using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark.Scenarios;

/// <summary>
/// The throughput counts only the changed shard, for the update and for the full encode, so
/// the two can be compared.
/// </summary>
public sealed record UpdateScenario(int DataShards, int ParityShards, int ShardSize) : IThroughputScenario
{
    public long BytesPerOp => ShardSize;

    public override string ToString()
        => $"K={DataShards} M={ParityShards} size={BenchmarkData.FormatSize(ShardSize)}";
}
