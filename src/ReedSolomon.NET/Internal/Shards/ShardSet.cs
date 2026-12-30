namespace ReedSolomon.NET.Internal.Shards;

/// <summary>
/// An immutable set of shard indices from 0 to 255. Being a value, it can key a
/// dictionary without allocating.
/// </summary>
internal readonly record struct ShardSet
{
    private const int BitsPerHalf = 128;

    private readonly UInt128 _lowHalf;
    private readonly UInt128 _highHalf;

    private ShardSet(UInt128 lowHalf, UInt128 highHalf)
        => (_lowHalf, _highHalf) = (lowHalf, highHalf);

    public int Count => (int)(UInt128.PopCount(_lowHalf) + UInt128.PopCount(_highHalf));

    public bool Contains(int index)
        => index < BitsPerHalf
            ? (_lowHalf & (UInt128.One << index)) != 0
            : (_highHalf & (UInt128.One << (index - BitsPerHalf))) != 0;

    public ShardSet Add(int index)
        => index < BitsPerHalf
            ? new(_lowHalf | (UInt128.One << index), _highHalf)
            : new(_lowHalf, _highHalf | (UInt128.One << (index - BitsPerHalf)));

    public ShardSet TakeLowest(int count)
    {
        var lowest = this;
        for (var surplus = Count - count; surplus > 0; surplus--)
        {
            lowest = lowest.WithoutHighest();
        }

        return lowest;
    }

    public int[] ToSortedArray()
    {
        var indices = new int[Count];
        for (int index = 0, foundCount = 0; foundCount < indices.Length; index++)
        {
            if (Contains(index))
            {
                indices[foundCount++] = index;
            }
        }

        return indices;
    }

    private ShardSet WithoutHighest()
        => _highHalf == 0
            ? new(ClearHighestBit(_lowHalf), _highHalf)
            : new(_lowHalf, ClearHighestBit(_highHalf));

    private static UInt128 ClearHighestBit(UInt128 bits)
    {
        var highestBit = (int)UInt128.Log2(bits);

        return bits ^ (UInt128.One << highestBit);
    }
}
