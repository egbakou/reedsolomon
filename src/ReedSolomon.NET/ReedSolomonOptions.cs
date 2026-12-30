namespace ReedSolomon.NET;

/// <summary>
/// Configures how a codec uses cores and memory.
/// </summary>
public sealed record ReedSolomonOptions
{
    internal const int NoLimit = -1;

    // Room for every loss of up to three shards with 10+4 (469 combinations),
    // and about 20 MB at most, with 128+128.
    private const int DefaultMaxCachedDecodeMatrices = 1024;

    /// <summary>
    /// All cores and up to 1024 cached decode matrices.
    /// </summary>
    public static ReedSolomonOptions Default { get; } = new();

    /// <summary>
    /// Most cores one operation may use. -1, the default, means all of them, and 1
    /// means none besides the calling thread.
    /// </summary>
    public int MaxDegreeOfParallelism { get; init; } = NoLimit;

    /// <summary>
    /// Most decode matrices to keep, one per combination of lost shards. Reusing one
    /// makes rebuilding small shards much faster. When the cache is full it starts
    /// over. -1 means no limit, 0 disables the cache. The default is 1024.
    /// </summary>
    public int MaxCachedDecodeMatrices { get; init; } = DefaultMaxCachedDecodeMatrices;

    internal int Workers => MaxDegreeOfParallelism == NoLimit
        ? Environment.ProcessorCount
        : Math.Min(MaxDegreeOfParallelism, Environment.ProcessorCount);

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfZero(MaxDegreeOfParallelism);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxDegreeOfParallelism, NoLimit);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxCachedDecodeMatrices, NoLimit);
    }
}
