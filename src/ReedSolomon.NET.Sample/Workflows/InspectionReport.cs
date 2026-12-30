using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Workflows;

/// <summary>
/// What <see cref="ShardInspector"/> found.
/// </summary>
/// <param name="Metadata">The set.</param>
/// <param name="States">The state of each shard.</param>
/// <param name="DamagedChunks">How many chunks of each shard are damaged. Zero for a shard that is missing.</param>
/// <param name="UnrecoverableStripes">How many stripes have too few good chunks to restore their data.</param>
/// <param name="InconsistentStripes">
/// How many stripes have good checksums, but parity that does not match the data.
/// </param>
public sealed record InspectionReport(
    ShardMetadata Metadata,
    ShardState[] States,
    long[] DamagedChunks,
    long UnrecoverableStripes,
    long InconsistentStripes)
{
    /// <summary>
    /// The shards that need a repair.
    /// </summary>
    public int[] DamagedShards => Enumerable.Range(0, States.Length)
        .Where(index => States[index] != ShardState.Ok)
        .ToArray();

    public bool IsRecoverable => UnrecoverableStripes == 0;

    public bool IsConsistent => InconsistentStripes == 0;
}
