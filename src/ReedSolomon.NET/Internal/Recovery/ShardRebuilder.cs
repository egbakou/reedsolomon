using ReedSolomon.NET.Internal.Multiplication;
using ReedSolomon.NET.Internal.Shards;

namespace ReedSolomon.NET.Internal.Recovery;

/// <summary>
/// Rebuilds lost shards from the ones that are present.
/// </summary>
internal sealed class ShardRebuilder(RecoveryPlanner planner, ShardMultiplier multiplier, int totalShards)
{
    internal int CachedPlanCount => planner.CachedPlanCount;

    /// <summary>
    /// Rebuilds the lost shards before <paramref name="endIndex"/> into new arrays.
    /// </summary>
    public void RebuildInPlace(byte[][] shards, int endIndex)
    {
        var (plan, shardLength) = PlanRecovery(shards, isWanted: index => index < endIndex);

        var rebuilt = Array.ConvertAll(
            plan.OutputIndices,
            _ => GC.AllocateUninitializedArray<byte>(shardLength));
        Rebuild(plan, shards, outputs: rebuilt, shardLength);

        for (var i = 0; i < rebuilt.Length; i++)
        {
            shards[plan.OutputIndices[i]] = rebuilt[i];
        }
    }

    /// <summary>
    /// Rebuilds the lost shards that have an array in <paramref name="rebuilt"/>.
    /// </summary>
    public void RebuildInto(byte[][] shards, byte[][] rebuilt)
    {
        ArgumentNullException.ThrowIfNull(rebuilt);
        ShardValidation.ThrowIfWrongCount(rebuilt.Length, totalShards, nameof(rebuilt));

        var (plan, shardLength) = PlanRecovery(shards, isWanted: index => rebuilt[index] is { Length: > 0 });
        ShardValidation.ValidateRebuiltArrays(shards, rebuilt, shardLength);

        var outputs = Array.ConvertAll(plan.OutputIndices, index => rebuilt[index]);
        Rebuild(plan, shards, outputs, shardLength);
    }

    /// <summary>
    /// Rebuilds the outputs of a plan inside a chunk, which has an array for every shard.
    /// </summary>
    public void RebuildChunk(RecoveryPlan plan, byte[][] chunk, int shardLength)
    {
        var outputs = Array.ConvertAll(plan.OutputIndices, index => chunk[index]);
        Rebuild(plan, shards: chunk, outputs, shardLength);
    }

    public RecoveryPlan PlanRecovery(IReadOnlyList<Stream?> shards, Func<int, bool> isWanted)
    {
        ArgumentNullException.ThrowIfNull(shards);
        ShardValidation.ThrowIfWrongCount(shards.Count, totalShards, nameof(shards));

        return PlanRecovery(isPresent: index => shards[index] is not null, isWanted);
    }

    private (RecoveryPlan Plan, int ShardLength) PlanRecovery(byte[][] shards, Func<int, bool> isWanted)
    {
        ArgumentNullException.ThrowIfNull(shards);
        ShardValidation.ThrowIfWrongCount(shards.Length, totalShards, nameof(shards));

        var shardLength = GetLengthOfPresentShards(shards);
        var plan = PlanRecovery(isPresent: index => shards[index] is { Length: > 0 }, isWanted);

        return (plan, shardLength);
    }

    private RecoveryPlan PlanRecovery(Func<int, bool> isPresent, Func<int, bool> isWanted)
    {
        var present = new ShardSet();
        var wanted = new ShardSet();
        for (var i = 0; i < totalShards; i++)
        {
            if (isPresent(i))
            {
                present = present.Add(i);
            }
            else if (isWanted(i))
            {
                wanted = wanted.Add(i);
            }
        }

        return planner.GetPlan(present, wanted);
    }

    private static int GetLengthOfPresentShards(byte[][] shards)
    {
        var shardLength = 0;
        for (var i = 0; i < shards.Length; i++)
        {
            if (shards[i] is { Length: > 0 } shard)
            {
                if (shardLength == 0)
                {
                    shardLength = shard.Length;
                }

                ShardValidation.ThrowIfWrongLength(
                    shardIndex: i,
                    actual: shard.Length,
                    expected: shardLength,
                    nameof(shards));
            }
        }

        return shardLength;
    }

    private void Rebuild(RecoveryPlan plan, byte[][] shards, byte[][] outputs, int shardLength)
    {
        if (outputs.Length == 0)
        {
            return;
        }

        var inputs = Array.ConvertAll(plan.InputIndices, index => shards[index]);
        var product = new ShardProduct(plan.Rows, inputs, outputs);
        multiplier.Multiply(product, shardLength);
    }
}
