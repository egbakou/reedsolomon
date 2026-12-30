namespace ReedSolomon.NET.Tests.Streaming;

/// <summary>
/// Tests of <see cref="ReedSolomonCodec.EncodeParityAsync"/>, for data that is already split.
/// </summary>
public class StreamingEncodeParityTests
{
    [Theory, ClassData(typeof(ShardConfigCases))]
    public async Task ProducesSameParityAsInMemoryEncode(ShardConfigCase testCase)
    {
        const int ShardSize = 32_768;
        const int ChunkSize = 8_192;

        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);

        var dataShards = Enumerable
            .Range(0, testCase.DataShards)
            .Select(i => RandomBytes(ShardSize, seed: 80 + i))
            .ToArray();

        // Baseline: encode in memory using the byte[][] API.
        var inMemory = new byte[testCase.TotalShards][];
        for (var i = 0; i < testCase.DataShards; i++)
        {
            inMemory[i] = (byte[])dataShards[i].Clone();
        }

        for (var i = testCase.DataShards; i < testCase.TotalShards; i++)
        {
            inMemory[i] = new byte[ShardSize];
        }

        codec.Encode(inMemory);

        var dataReaders = dataShards
            .Select(b => (Stream)new MemoryStream(b))
            .ToArray();

        var parityWriters = NewShardStreams(codec.ParityShards);
        await codec.EncodeParityAsync(
            dataReaders,
            parityWriters,
            new ReedSolomonStreamOptions { ChunkSize = ChunkSize });

        for (var i = 0; i < codec.ParityShards; i++)
        {
            parityWriters[i]
                .ToArray()
                .ShouldBe(
                    inMemory[codec.DataShards + i],
                    $"Streaming parity shard {i} differs from in-memory encode");
        }
    }

    [Theory]
    [InlineData(500, 400)]
    [InlineData(400, 500)]
    [InlineData(1024, 0)]
    public async Task RejectsUnequalLengths(int firstLength, int secondLength)
    {
        var codec = new ReedSolomonCodec(2, 1);
        Stream[] data = [new MemoryStream(new byte[firstLength]), new MemoryStream(new byte[secondLength])];

        await Should.ThrowAsync<InvalidDataException>(() => codec.EncodeParityAsync(data, [Stream.Null]));
    }
}
