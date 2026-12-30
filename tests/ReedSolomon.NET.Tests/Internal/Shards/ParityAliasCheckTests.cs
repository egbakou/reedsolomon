using ReedSolomon.NET.Internal.Shards;

namespace ReedSolomon.NET.Tests.Internal.Shards;

public class ParityAliasCheckTests
{
    // The smallest set, both sides of the change from pairs to hashes, and the widest sets.
    public static TheoryData<int, int> Shapes => new()
    {
        { 1, 1 }, { 10, 4 }, { 28, 4 }, { 28, 5 }, { 128, 128 }, { 1, 255 }, { 255, 1 },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void SeparateArrays_AreAccepted(int dataShards, int parityShards)
    {
        var shards = NewShards(dataShards + parityShards);

        ParityAliasCheck.IndexOfSharedParity(shards, dataShards)
            .ShouldBe(-1);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void SharedDataShards_AreAccepted(int dataShards, int parityShards)
    {
        var shards = NewShards(dataShards + parityShards);
        shards
            .AsSpan(0, dataShards)
            .Fill(shards[0]);

        ParityAliasCheck.IndexOfSharedParity(shards, dataShards)
            .ShouldBe(-1);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void EverySharedParityShard_IsFound(int dataShards, int parityShards)
    {
        var shards = NewShards(dataShards + parityShards);
        for (var parityIndex = dataShards; parityIndex < shards.Length; parityIndex++)
        {
            var original = shards[parityIndex];

            for (var otherIndex = 0; otherIndex < parityIndex; otherIndex++)
            {
                shards[parityIndex] = shards[otherIndex];
                ParityAliasCheck.IndexOfSharedParity(shards, dataShards)
                    .ShouldBeOneOf(otherIndex < dataShards ? [parityIndex] : [parityIndex, otherIndex]);
            }

            shards[parityIndex] = original;
        }
    }

    private static byte[][] NewShards(int count)
        => Enumerable.Range(0, count)
            .Select(_ => new byte[1])
            .ToArray();
}
