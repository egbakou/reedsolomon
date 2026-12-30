namespace ReedSolomon.NET.Tests.Infrastructure;

public sealed class ShardConfigCases : TheoryData<ShardConfigCase>
{
    internal static readonly ShardConfigCase[] All = [new(5, 5), new(10, 3), new(17, 3), new(32, 16), new(64, 4)];

    public ShardConfigCases()
        => AddRange(All);
}
