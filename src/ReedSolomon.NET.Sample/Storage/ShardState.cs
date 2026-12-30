namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Per-shard verification result: valid, absent, bit-rotted, or present but impossible to read.
/// </summary>
public enum ShardState
{
    Ok,
    Missing,
    Corrupt,
    Unreadable,
}
