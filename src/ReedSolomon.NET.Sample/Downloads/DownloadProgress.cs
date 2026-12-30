namespace ReedSolomon.NET.Sample.Downloads;

/// <summary>
/// A point-in-time download reading for progress reporting.
/// </summary>
public readonly record struct DownloadProgress(long ReceivedBytes, long TotalBytes);
