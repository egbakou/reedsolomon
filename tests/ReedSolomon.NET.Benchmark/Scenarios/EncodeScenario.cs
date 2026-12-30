using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark.Scenarios;

/// <summary>
/// The throughput counts the data shards, not the parity.
/// </summary>
public sealed record EncodeScenario(int DataShards, int ParityShards, int ShardSize) : IThroughputScenario
{
    public long BytesPerOp => (long)ShardSize * DataShards;

    public override string ToString()
        => $"K={DataShards} M={ParityShards} size={BenchmarkData.FormatSize(ShardSize)}";
}
