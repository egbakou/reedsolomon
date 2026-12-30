namespace ReedSolomon.NET.Sample.Downloads;

/// <summary>
/// What a completed download produced.
/// </summary>
public sealed record DownloadResult(long Bytes, TimeSpan Elapsed)
{
    public double AverageBytesPerSecond => Bytes / Math.Max(Elapsed.TotalSeconds, 1e-6);
}
