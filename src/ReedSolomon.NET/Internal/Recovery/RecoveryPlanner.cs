using System.Collections.Concurrent;
using ReedSolomon.NET.Internal.Arithmetic;
using ReedSolomon.NET.Internal.Shards;

namespace ReedSolomon.NET.Internal.Recovery;

/// <summary>
/// Remembers its plans, because inverting the matrix costs more than rebuilding
/// small shards.
/// </summary>
internal sealed class RecoveryPlanner(byte[][] codingMatrix, int dataShards, int maxCachedPlans)
{
    private readonly ConcurrentDictionary<(ShardSet Inputs, ShardSet Wanted), RecoveryPlan> _cache = new();

    internal int CachedPlanCount => _cache.Count;

    /// <summary>
    /// Reads the lowest <paramref name="present"/> shards. Data shards come first, so
    /// parity is read only to replace lost data.
    /// </summary>
    public RecoveryPlan GetPlan(ShardSet present, ShardSet wanted)
    {
        if (present.Count < dataShards)
        {
            throw new ArgumentException($"Need at least {dataShards} present shards; got {present.Count}.");
        }

        // Present shards that are not read do not change the plan, so they are
        // not part of the key.
        var inputs = present.TakeLowest(dataShards);
        if (wanted.Count == 0)
        {
            return new RecoveryPlan(inputs.ToSortedArray(), [], []);
        }

        if (_cache.TryGetValue((inputs, wanted), out var cachedPlan))
        {
            return cachedPlan;
        }

        var plan = BuildPlan(inputs.ToSortedArray(), wanted.ToSortedArray());
        AddToCache(inputs, wanted, plan);

        return plan;
    }

    private void AddToCache(ShardSet inputs, ShardSet wanted, RecoveryPlan plan)
    {
        if (maxCachedPlans == 0)
        {
            return;
        }

        // Starting over keeps plans for old failures from filling the cache for
        // good. Concurrent misses can overshoot the limit by a few plans, which
        // does not matter: it is there to stop unbounded growth.
        if (maxCachedPlans != ReedSolomonOptions.NoLimit && _cache.Count >= maxCachedPlans)
        {
            _cache.Clear();
        }

        _cache.TryAdd((inputs, wanted), plan);
    }

    private RecoveryPlan BuildPlan(int[] inputIndices, int[] outputIndices)
    {
        var rows = SelectCodingRows(outputIndices);

        // Inputs are ascending, so this means every data shard is present and
        // the coding rows apply as they are.
        var onlyParityIsLost = inputIndices[^1] == dataShards - 1;
        if (onlyParityIsLost is false)
        {
            // The inverse turns the inputs back into data, and the coding rows
            // turn data into the outputs. Their product does both in one pass.
            var inputRows = SelectCodingRows(inputIndices);
            var dataFromInputs = Matrix.Invert(inputRows);
            rows = Matrix.Multiply(rows, dataFromInputs);
        }

        return new RecoveryPlan(inputIndices, outputIndices, rows);
    }

    private byte[][] SelectCodingRows(int[] shardIndices)
        => Array.ConvertAll(shardIndices, index => codingMatrix[index]);
}
