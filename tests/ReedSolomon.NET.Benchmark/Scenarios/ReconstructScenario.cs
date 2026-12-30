using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark.Scenarios;

/// <summary>
/// The throughput counts the data shards, however many of them are lost.
/// </summary>
public sealed record ReconstructScenario(
    int DataShards,
    int ParityShards,
    int ShardSize,
    int MissingDataShards,
    int MissingParityShards = 0) : IThroughputScenario
{
    public int TotalShards => DataShards + ParityShards;

    public long BytesPerOp => (long)ShardSize * DataShards;

    public override string ToString()
    {
        var size = BenchmarkData.FormatSize(ShardSize);
        var lostShards = $"lostData={MissingDataShards} lostParity={MissingParityShards}";

        return $"K={DataShards} M={ParityShards} size={size} {lostShards}";
    }
}
