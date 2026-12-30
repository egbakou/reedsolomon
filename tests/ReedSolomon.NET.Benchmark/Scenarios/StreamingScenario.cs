using ReedSolomon.NET.Benchmark.Throughput;

namespace ReedSolomon.NET.Benchmark.Scenarios;

/// <summary>
/// The throughput counts the file, not the parity.
/// </summary>
public sealed record StreamingScenario(
    int DataShards,
    int ParityShards,
    int FileSizeBytes,
    int ChunkSize) : IThroughputScenario
{
    public long BytesPerOp => FileSizeBytes;

    public override string ToString()
    {
        var fileSize = BenchmarkData.FormatSize(FileSizeBytes);
        var chunkSize = BenchmarkData.FormatSize(ChunkSize);

        return $"K={DataShards} M={ParityShards} file={fileSize} chunk={chunkSize}";
    }
}
