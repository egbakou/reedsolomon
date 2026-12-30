using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Demos;

/// <summary>
/// Measurements from one encode -> drop -> reconstruct -> verify round-trip.
/// Both times include the checksums.
/// </summary>
public sealed record RoundTripResult(
    string SourcePath,
    ShardMetadata Metadata,
    int[] DroppedShards,
    TimeSpan EncodeTime,
    TimeSpan DecodeTime,
    string ReconstructedHash,
    string ReconstructedPath)
{
    private const double BytesPerMegabyte = 1024 * 1024;

    public TimeSpan TotalTime => EncodeTime + DecodeTime;

    public bool Recovered => string.Equals(Metadata.Sha256, ReconstructedHash, StringComparison.OrdinalIgnoreCase);

    public double EncodeThroughputMBps => MegabytesPerSecond(EncodeTime);

    public double DecodeThroughputMBps => MegabytesPerSecond(DecodeTime);

    private double MegabytesPerSecond(TimeSpan elapsed)
        => Metadata.OriginalLength / BytesPerMegabyte / elapsed.TotalSeconds;
}
