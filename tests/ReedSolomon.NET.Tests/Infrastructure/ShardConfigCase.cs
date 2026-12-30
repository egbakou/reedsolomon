namespace ReedSolomon.NET.Tests.Infrastructure;

/// <summary>
/// A shard configuration for theories that do not depend on the shard size.
/// </summary>
public sealed record ShardConfigCase(int DataShards, int ParityShards)
{
    public int TotalShards => DataShards + ParityShards;

    public override string ToString()
        => $"{DataShards} + {ParityShards} shards";
}
