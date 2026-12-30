namespace ReedSolomon.NET.Tests.Infrastructure;

public sealed record ShardSizeCase(int DataShards, int ParityShards, int ShardSize)
{
    public override string ToString()
        => $"{DataShards} + {ParityShards} shards of {ShardSize} bytes";
}
