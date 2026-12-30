namespace ReedSolomon.NET.Tests.Streaming;

public class StreamingReconstructTests
{
    [Theory, ClassData(typeof(ShardConfigCases))]
    public async Task WritesRecoveredShardsToOutputStreams(ShardConfigCase testCase)
    {
        const int ChunkSize = 16_000;
        const int UnalignedTail = 4321;
        const int LostIndex = 0;

        var sourceLength = testCase.DataShards * ChunkSize + UnalignedTail;
        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize };

        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);
        var originalBytes = RandomBytes(sourceLength, seed: 90);

        var encoded = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(originalBytes), encoded, options);

        var shardBytes = ToShardBytes(encoded);
        var readers = OpenShardReaders(shardBytes, LostIndex);

        var writers = new Stream?[codec.TotalShards];
        writers[LostIndex] = new MemoryStream();

        await codec.ReconstructAsync(readers, writers, options);

        ((MemoryStream)writers[LostIndex]!)
            .ToArray()
            .ShouldBe(shardBytes[LostIndex]);
    }

    [Fact]
    public async Task StreamForPresentShard_Throws()
    {
        var codec = new ReedSolomonCodec(dataShards: 2, parityShards: 1);
        Stream?[] shards = [Stream.Null, Stream.Null, null];
        Stream?[] rebuilt = [Stream.Null, null, Stream.Null];

        var exception = await Should.ThrowAsync<ArgumentException>(() => codec.ReconstructAsync(shards, rebuilt));

        exception.ParamName.ShouldBe("rebuilt");
    }
}
