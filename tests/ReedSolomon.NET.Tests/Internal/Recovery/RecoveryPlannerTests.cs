using ReedSolomon.NET.Internal.Arithmetic;
using ReedSolomon.NET.Internal.Recovery;
using ReedSolomon.NET.Internal.Shards;

namespace ReedSolomon.NET.Tests.Internal.Recovery;

public class RecoveryPlannerTests
{
    private const int DataShards = 4;
    private const int ParityShards = 3;

    [Fact]
    public void PresentShardsThatAreNotRead_ShareOnePlan()
    {
        var planner = CreatePlanner(ReedSolomonOptions.NoLimit);
        var wanted = new ShardSet().Add(0);

        // Shards 1 to 4 are enough to rebuild shard 0.
        var plan = planner.GetPlan(AllShardsExcept(0), wanted);

        planner
            .GetPlan(AllShardsExcept(0, 5), wanted)
            .ShouldBeSameAs(plan);

        planner
            .GetPlan(AllShardsExcept(0, 6), wanted)
            .ShouldBeSameAs(plan);

        planner.CachedPlanCount.ShouldBe(1);
    }

    [Fact]
    public void FullCache_StillRemembersNewPlans()
    {
        const int MaxCachedPlans = 2;
        var planner = CreatePlanner(MaxCachedPlans);
        for (var lostShard = 0; lostShard < DataShards; lostShard++)
        {
            var wanted = new ShardSet().Add(lostShard);
            var plan = planner.GetPlan(AllShardsExcept(lostShard), wanted);

            planner
                .GetPlan(AllShardsExcept(lostShard), wanted)
                .ShouldBeSameAs(plan);

            planner.CachedPlanCount.ShouldBeLessThanOrEqualTo(MaxCachedPlans);
        }
    }

    private static RecoveryPlanner CreatePlanner(int maxCachedPlans)
    {
        var codingMatrix = Matrix.BuildCodingMatrix(DataShards, totalShards: DataShards + ParityShards);

        return new RecoveryPlanner(codingMatrix, DataShards, maxCachedPlans);
    }

    private static ShardSet AllShardsExcept(params int[] lostShards)
        => Enumerable.Range(0, DataShards + ParityShards)
            .Except(lostShards)
            .Aggregate(new ShardSet(), (set, index) => set.Add(index));
}
