namespace ReedSolomon.NET.Internal.Recovery;

/// <summary>
/// How to rebuild lost shards: multiply <paramref name="Rows"/> by the shards at
/// <paramref name="InputIndices"/> to get the shards at <paramref name="OutputIndices"/>.
/// Both are in ascending order, and there is one input per data shard.
/// </summary>
internal sealed record RecoveryPlan(int[] InputIndices, int[] OutputIndices, byte[][] Rows);
