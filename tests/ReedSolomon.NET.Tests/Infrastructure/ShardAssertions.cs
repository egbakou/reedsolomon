namespace ReedSolomon.NET.Tests.Infrastructure;

internal static class ShardAssertions
{
    public static void ShouldDeepEqual(this byte[][] actual, byte[][] expected)
    {
        actual.Length.ShouldBe(expected.Length);

        for (var i = 0; i < actual.Length; i++)
        {
            actual[i].ShouldBe(expected[i], $"Shard {i} differs");
        }
    }
}
