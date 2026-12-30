using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Workflows;

/// <summary>
/// Outcome of <see cref="FileDecoder.DecodeAsync"/>.
/// </summary>
/// <param name="Metadata">The set.</param>
/// <param name="States">The state of each shard file. Damaged chunks do not change it.</param>
/// <param name="RebuiltChunks">How many data chunks were lost or corrupt, and rebuilt from the others.</param>
/// <param name="OutputPath">The restored file.</param>
/// <param name="RecoveredSha256">The SHA-256 of the restored data.</param>
/// <param name="IntegrityVerified">
/// Whether it is the SHA-256 of the original. If not, the output file was not written.
/// </param>
public sealed record DecodeResult(
    ShardMetadata Metadata,
    ShardState[] States,
    long RebuiltChunks,
    string OutputPath,
    string RecoveredSha256,
    bool IntegrityVerified);
