namespace ReedSolomon.NET.Sample.Demos;

/// <summary>
/// Source facts and erasure-code layout reported by the in-memory demo.
/// </summary>
public sealed record InMemorySummary(
    int DataShards,
    int ParityShards,
    int OriginalBytes,
    int ShardBytes,
    string SourceSha256,
    string RecoveredSha256);
