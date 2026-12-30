namespace ReedSolomon.NET.Tests.Codec;

/// <summary>
/// The overload of <see cref="ReedSolomonCodec.Reconstruct(byte[][], byte[][])"/> that writes into
/// arrays of the caller.
/// </summary>
public class ReconstructIntoTests
{
    [Fact]
    public void EveryLossAndEveryChoice_WritesOnlyTheChosenShards()
    {
        const int ShardSize = 40;
        var codec = new ReedSolomonCodec(4, 3);
        var original = MakeEncodedShards(codec, ShardSize, seed: 60);
        var copy = DeepCopy(original);

        for (var lostCount = 1; lostCount <= codec.ParityShards; lostCount++)
        {
            foreach (var lostIndices in Combinations(codec.TotalShards, lostCount))
            {
                // Each bit says whether to rebuild one of the lost shards.
                for (var chosenBits = 0; chosenBits < 1 << lostCount; chosenBits++)
                {
                    var shards = WithoutShards(original, lostIndices);
                    var before = (byte[][])shards.Clone();
                    var rebuilt = new byte[codec.TotalShards][];

                    for (var i = 0; i < lostCount; i++)
                    {
                        if (IsChosen(chosenBits, i))
                        {
                            rebuilt[lostIndices[i]] = new byte[ShardSize];
                        }
                    }

                    codec.Reconstruct(shards, rebuilt);

                    shards.ShouldBe(before, "the shards must not be modified");

                    for (var i = 0; i < lostCount; i++)
                    {
                        var expected = IsChosen(chosenBits, i) ? original[lostIndices[i]] : null;
                        rebuilt[lostIndices[i]].ShouldBe(expected);
                    }
                }
            }
        }

        original.ShouldDeepEqual(copy);
    }

    private static bool IsChosen(int chosenBits, int position)
        => (chosenBits & 1 << position) != 0;

    // Serial, parallel by byte range, and parallel by output.
    [Theory]
    [InlineData(10, 4, 1)]
    [InlineData(10, 4, 1024 * 1024 + 7)]
    [InlineData(32, 16, 3001)]
    [InlineData(1, 1, 100)]
    public void LongerArrays_LeavesTheRestAlone(int dataShards, int parityShards, int shardSize)
    {
        const int ExtraLength = 100;
        const byte UntouchedByte = 0xEE;

        var codec = new ReedSolomonCodec(dataShards, parityShards);
        var original = MakeEncodedShards(codec, shardSize, seed: 61);
        int[] lostIndices = [.. Enumerable.Range(0, parityShards)];
        var rebuilt = new byte[codec.TotalShards][];

        foreach (var index in lostIndices)
        {
            rebuilt[index] = [.. Enumerable.Repeat(UntouchedByte, shardSize + ExtraLength)];
        }

        codec.Reconstruct(WithoutShards(original, lostIndices), rebuilt);

        foreach (var index in lostIndices)
        {
            rebuilt[index]
                .AsSpan(0, shardSize)
                .SequenceEqual(original[index])
                .ShouldBeTrue();

            rebuilt[index][shardSize..].ShouldAllBe(value => value == UntouchedByte);
        }
    }

    [Fact]
    public void SameArraysForSeveralSets_RebuildsEach()
    {
        var codec = new ReedSolomonCodec(5, 2);
        var rebuilt = new byte[codec.TotalShards][];
        rebuilt[1] = new byte[300];

        for (var seed = 0; seed < 3; seed++)
        {
            var original = MakeEncodedShards(codec, shardSize: 300, seed);

            codec.Reconstruct(WithoutShards(original, 1), rebuilt);

            rebuilt[1].ShouldBe(original[1]);
        }
    }

    // Otherwise a reused array would keep the shard of another set, without an error.
    [Fact]
    public void ArrayForAPresentShard_Throws()
    {
        var codec = new ReedSolomonCodec(3, 2);
        var original = MakeEncodedShards(codec, shardSize: 64, seed: 65);
        var shards = WithoutShards(original, 0);

        var rebuilt = new byte[codec.TotalShards][];
        rebuilt[0] = new byte[64];
        rebuilt[4] = new byte[64];

        Should.Throw<ArgumentException>(() => codec.Reconstruct(shards, rebuilt)).ParamName
            .ShouldBe("rebuilt");

        rebuilt[0].ShouldBe(new byte[64]);
    }

    [Fact]
    public void EmptyArrays_MeanLostAndNotNeeded()
    {
        var codec = new ReedSolomonCodec(3, 2);
        var original = MakeEncodedShards(codec, shardSize: 64, seed: 62);

        var shards = DeepCopy(original);
        shards[2] = [];
        shards[4] = [];

        byte[][] rebuilt = [[], [], new byte[64], [], []];

        codec.Reconstruct(shards, rebuilt);

        rebuilt[2].ShouldBe(original[2]);
        rebuilt[4].ShouldBeEmpty();
        shards[2].ShouldBeEmpty();
    }

    [Fact]
    public void SharedArray_ThrowsAndWritesNothing()
    {
        var codec = new ReedSolomonCodec(4, 3);
        var original = MakeEncodedShards(codec, shardSize: 64, seed: 63);
        var shards = WithoutShards(original, 0, 1);
        var copy = DeepCopy([.. shards.OfType<byte[]>()]);
        var lastShard = codec.TotalShards - 1;
        var sameTwice = new byte[64];

        // The last shard is present, but not among the shards that are read.
        (byte[] First, byte[] Second)[] invalidPairs =
        [
            (sameTwice, sameTwice),
            (shards[2], new byte[64]),
            (new byte[64], shards[lastShard]),
        ];

        foreach (var (first, second) in invalidPairs)
        {
            var rebuilt = new byte[codec.TotalShards][];
            rebuilt[0] = first;
            rebuilt[1] = second;

            Should.Throw<ArgumentException>(() => codec.Reconstruct(shards, rebuilt)).ParamName
                .ShouldBe("rebuilt");
        }

        shards
            .OfType<byte[]>()
            .ToArray()
            .ShouldDeepEqual(copy);

        sameTwice.ShouldBe(new byte[64]);
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        var codec = new ReedSolomonCodec(3, 2);
        var original = MakeEncodedShards(codec, shardSize: 64, seed: 64);
        var shards = WithoutShards(original, 0);
        var rebuilt = new byte[codec.TotalShards][];
        var tooManyRebuilt = new byte[codec.TotalShards + 1][];

        Should.Throw<ArgumentNullException>(() => codec.Reconstruct(null!, rebuilt)).ParamName
            .ShouldBe("shards");

        Should.Throw<ArgumentNullException>(() => codec.Reconstruct(shards, null!)).ParamName
            .ShouldBe("rebuilt");

        Should.Throw<ArgumentException>(() => codec.Reconstruct(shards[1..], rebuilt)).ParamName
            .ShouldBe("shards");

        Should.Throw<ArgumentException>(() => codec.Reconstruct(shards, rebuilt[1..])).ParamName
            .ShouldBe("rebuilt");

        Should.Throw<ArgumentException>(() => codec.Reconstruct(shards, tooManyRebuilt)).ParamName
            .ShouldBe("rebuilt");

        rebuilt[0] = new byte[63];
        Should.Throw<ArgumentException>(() => codec.Reconstruct(shards, rebuilt)).ParamName
            .ShouldBe("rebuilt");

        rebuilt[0] = new byte[64];
        shards[1] = new byte[65];
        Should.Throw<ArgumentException>(() => codec.Reconstruct(shards, rebuilt)).ParamName
            .ShouldBe("shards");

        shards[1] = shards[2] = null!;
        Should.Throw<ArgumentException>(() => codec.Reconstruct(shards, rebuilt));
        rebuilt[0].ShouldBe(new byte[64]);
    }
}
