namespace ReedSolomon.NET.Sample.Downloads;

/// <summary>
/// What the server says about a file before it is downloaded.
/// </summary>
public sealed record RemoteFileProbe(string? FileName, long FileSize, bool SupportsRange);
