namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Describes the states of a shard set in words.
/// </summary>
internal static class DamageSummary
{
    private static readonly ShardState[] DamagedStates =
        [ShardState.Missing, ShardState.Corrupt, ShardState.Unreadable];

    /// <summary>
    /// For example: "2 missing, 1 corrupt, 0 unreadable".
    /// </summary>
    public static string DescribeDamage(ShardState[] states)
    {
        var counts = DamagedStates.Select(damagedState =>
        {
            var count = states.Count(state => state == damagedState);
            var name = damagedState.ToString();

            return $"{count} {name.ToLowerInvariant()}";
        });

        return string.Join(", ", counts);
    }
}
