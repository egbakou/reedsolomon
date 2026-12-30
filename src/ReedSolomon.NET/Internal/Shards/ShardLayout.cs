namespace ReedSolomon.NET.Internal.Shards;

/// <summary>
/// Splits data into shards and joins it again. Each data shard holds one contiguous
/// part of the data.
/// </summary>
internal static class ShardLayout
{
    public static byte[][] Split(ReadOnlySpan<byte> data, int dataShards, int parityShards)
    {
        if (data.IsEmpty)
        {
            throw new ArgumentException("Data cannot be empty.", nameof(data));
        }

        // Rounded up in a way that does not overflow near 2 GB.
        var shardLength = (data.Length - 1) / dataShards + 1;
        var shards = new byte[dataShards + parityShards][];
        for (var i = 0; i < shards.Length; i++)
        {
            shards[i] = new byte[shardLength];
            if (i < dataShards)
            {
                var shardData = data[..Math.Min(shardLength, data.Length)];
                shardData.CopyTo(shards[i]);

                data = data[shardData.Length..];
            }
        }

        return shards;
    }

    public static void Join(byte[][] shards, int dataShards, Span<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(shards);

        for (var i = 0; i < dataShards && destination.IsEmpty is false; i++)
        {
            if (i >= shards.Length || shards[i] is not { Length: > 0 } shard)
            {
                throw new ArgumentException($"Data shard {i} is missing.", nameof(shards));
            }

            ShardValidation.ThrowIfWrongLength(
                shardIndex: i,
                actual: shard.Length,
                expected: shards[0].Length,
                nameof(shards));

            var shardData = shard.AsSpan(0, Math.Min(shard.Length, destination.Length));
            shardData.CopyTo(destination);

            destination = destination[shardData.Length..];
        }

        if (destination.IsEmpty is false)
        {
            throw new InvalidDataException(
                $"The data shards hold {destination.Length} bytes less than the requested length.");
        }
    }
}
