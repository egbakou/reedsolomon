namespace ReedSolomon.NET;

/// <summary>
/// Configures the buffers and the concurrent I/O of one streaming operation.
/// </summary>
/// <example>
/// Larger chunks and overlapping I/O, for remote shards:
/// <code>
/// var options = new ReedSolomonStreamOptions
/// {
///     ChunkSize = 256 * 1024,
///     MaxConcurrentReads = 4,
///     MaxConcurrentWrites = 4,
/// };
/// </code>
/// </example>
public sealed record ReedSolomonStreamOptions
{
    // Never change it: shards encoded with the default could no longer be decoded with it.
    private const int DefaultChunkSize = 64 * 1024;

    /// <summary>
    /// 64 KB chunks, and one read and one write at a time.
    /// </summary>
    public static ReedSolomonStreamOptions Default { get; } = new();

    /// <summary>
    /// Bytes to read from each shard at a time. Larger chunks need fewer reads and
    /// writes, and more memory. The default is 64 KB.
    /// </summary>
    /// <remarks>
    /// <see cref="ReedSolomonCodec.EncodeAsync"/> also uses it to distribute the data.
    /// <see cref="ReedSolomonCodec.DecodeAsync"/> needs the same value, or it can write
    /// wrong data without an error, so store it with the shards. The other methods
    /// accept any value.
    /// </remarks>
    public int ChunkSize { get; init; } = DefaultChunkSize;

    /// <summary>
    /// Most shards to read at the same time. More than 1, the default, helps when
    /// each read waits for a disk or a network.
    /// </summary>
    public int MaxConcurrentReads { get; init; } = 1;

    /// <summary>
    /// Most shards to write at the same time. The default is 1. Decoding writes to
    /// one stream and does not use it.
    /// </summary>
    public int MaxConcurrentWrites { get; init; } = 1;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ChunkSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxConcurrentReads);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxConcurrentWrites);
    }
}
