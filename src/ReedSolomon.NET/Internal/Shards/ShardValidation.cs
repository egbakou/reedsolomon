namespace ReedSolomon.NET.Internal.Shards;

/// <summary>
/// The checks on shards and streams that callers pass in. All of them run before
/// anything is written.
/// </summary>
internal static class ShardValidation
{
    /// <summary>
    /// Checks a complete shard array and returns the shard length.
    /// </summary>
    public static int GetShardLength(byte[][] shards, int expectedCount)
    {
        ArgumentNullException.ThrowIfNull(shards);
        ThrowIfWrongCount(shards.Length, expectedCount, nameof(shards));

        for (var i = 0; i < shards.Length; i++)
        {
            if (shards[i] is not { Length: > 0 } shard)
            {
                throw new ArgumentException($"Shard {i} is null or empty.", nameof(shards));
            }

            ThrowIfWrongLength(shardIndex: i, actual: shard.Length, expected: shards[0].Length, nameof(shards));
        }

        return shards[0].Length;
    }

    public static void ThrowIfWrongCount(int actual, int expected, string parameterName)
    {
        if (actual != expected)
        {
            throw new ArgumentException($"Expected {expected} shards, got {actual}.", parameterName);
        }
    }

    public static void ThrowIfWrongLength(int shardIndex, int actual, int expected, string parameterName)
    {
        if (actual != expected)
        {
            throw new ArgumentException($"Shard {shardIndex} has length {actual}; expected {expected}.", parameterName);
        }
    }

    /// <summary>
    /// Rejects an array that is used twice when that would destroy data, such as
    /// one empty array repeated for every parity shard.
    /// </summary>
    public static void ThrowIfParityIsShared(byte[][] shards, int dataShards)
    {
        var sharedIndex = ParityAliasCheck.IndexOfSharedParity(shards, dataShards);
        if (sharedIndex >= 0)
        {
            throw new ArgumentException($"Parity shard {sharedIndex} must not alias another shard.", nameof(shards));
        }
    }

    /// <summary>
    /// Checks the new content of one data shard. The shards must already be valid.
    /// </summary>
    public static void ValidateNewData(byte[][] shards, int dataShards, int shardIndex, ReadOnlySpan<byte> newData)
    {
        var oldData = shards[shardIndex];
        if (newData.Length != oldData.Length)
        {
            throw new ArgumentException($"Expected {oldData.Length} bytes, got {newData.Length}.", nameof(newData));
        }

        if (newData.Overlaps(oldData))
        {
            throw new ArgumentException("The new data must not alias the shard it replaces.", nameof(newData));
        }

        foreach (var parityShard in shards.AsSpan(dataShards))
        {
            if (newData.Overlaps(parityShard))
            {
                throw new ArgumentException("The new data must not alias a parity shard.", nameof(newData));
            }
        }

        for (var i = 0; i < dataShards; i++)
        {
            // Writing the new data would change that shard too, without its parity.
            if (i != shardIndex && ReferenceEquals(shards[i], oldData))
            {
                throw new ArgumentException($"Data shard {i} must not alias the shard being replaced.", nameof(shards));
            }
        }
    }
}
