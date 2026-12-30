using ReedSolomon.NET.Internal.Shards;

namespace ReedSolomon.NET.Tests.Internal.Shards;

public class ShardSetTests
{
    [Fact]
    public void HoldsIndicesAcrossTheWholeRange()
    {
        // Both ends of each 128-bit half.
        int[] indices = [0, 64, 127, 128, 200, 255];

        var shardSet = indices
            .AsEnumerable()
            .Reverse()
            .Aggregate(new ShardSet(), (set, index) => set.Add(index));

        shardSet.Count.ShouldBe(indices.Length);
        shardSet
            .ToSortedArray()
            .ShouldBe(indices);

        shardSet
            .TakeLowest(3)
            .ToSortedArray()
            .ShouldBe([0, 64, 127]);

        shardSet
            .TakeLowest(4)
            .ToSortedArray()
            .ShouldBe([0, 64, 127, 128]);

        shardSet
            .TakeLowest(indices.Length)
            .ShouldBe(shardSet);

        Enumerable.Range(0, 256)
            .Where(shardSet.Contains)
            .ShouldBe(indices);
    }

    [Fact]
    public void ComparesByContent()
    {
        new ShardSet()
            .Add(3)
            .Add(130)
            .ShouldBe(new ShardSet()
                .Add(130)
                .Add(3));

        new ShardSet()
            .Add(3)
            .ShouldNotBe(new ShardSet().Add(131));
    }
}
