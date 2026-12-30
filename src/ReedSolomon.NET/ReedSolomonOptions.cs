namespace ReedSolomon.NET;

/// <summary>
/// Configures how a codec uses cores and memory.
/// </summary>
public sealed record ReedSolomonOptions
{
    internal const int NoLimit = -1;

    /// <summary>
    /// All cores.
    /// </summary>
    public static ReedSolomonOptions Default { get; } = new();

    /// <summary>
    /// Most cores one operation may use. -1, the default, means all of them, and 1
    /// means none besides the calling thread.
    /// </summary>
    public int MaxDegreeOfParallelism { get; init; } = NoLimit;

    internal int Workers => MaxDegreeOfParallelism == NoLimit
        ? Environment.ProcessorCount
        : Math.Min(MaxDegreeOfParallelism, Environment.ProcessorCount);

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfZero(MaxDegreeOfParallelism);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxDegreeOfParallelism, NoLimit);
    }
}
