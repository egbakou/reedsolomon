namespace ReedSolomon.NET.Tests.Streaming;

public class StreamArgumentTests
{
    [Fact]
    public async Task StreamingMethods_RejectInvalidArguments()
    {
        var codec = new ReedSolomonCodec(2, 1);
        var source = Stream.Null;
        Stream[] data = [Stream.Null, Stream.Null];
        Stream[] shards = [Stream.Null, Stream.Null, Stream.Null];
        Stream?[] tooFewPresent = [Stream.Null, null, null];

        await Should.ThrowAsync<ArgumentNullException>(() => codec.EncodeAsync((Stream)null!, shards));
        await Should.ThrowAsync<ArgumentException>(() => codec.EncodeAsync(source, data));
        await Should.ThrowAsync<ArgumentException>(() => codec.EncodeParityAsync(shards, [Stream.Null]));
        await Should.ThrowAsync<ArgumentException>(() => codec.EncodeParityAsync(data, shards));
        await Should.ThrowAsync<ArgumentException>(() => codec.EncodeParityAsync([Stream.Null, null!], [Stream.Null]));
        await Should.ThrowAsync<ArgumentException>(() => codec.EncodeParityAsync(data, [null!]));
        await Should.ThrowAsync<ArgumentNullException>(() => codec.DecodeAsync(shards, destination: null!, length: 0));
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => codec.DecodeAsync(shards, source, length: -1));
        await Should.ThrowAsync<ArgumentException>(() => codec.DecodeAsync(data, source, length: 0));
        await Should.ThrowAsync<ArgumentException>(() => codec.DecodeAsync(tooFewPresent, source, length: 0));
        await Should.ThrowAsync<ArgumentException>(() => codec.ReconstructAsync(shards, data));
        await Should.ThrowAsync<ArgumentException>(() => codec.ReconstructAsync(tooFewPresent, shards));
        await Should.ThrowAsync<ArgumentException>(() => codec.VerifyAsync(data));
        await Should.ThrowAsync<ArgumentException>(() => codec.VerifyAsync([Stream.Null, null!, Stream.Null]));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1024, 0, 1)]
    [InlineData(1024, 1, 0)]
    public async Task InvalidStreamOptions_Throw(int chunkSize, int maxConcurrentReads, int maxConcurrentWrites)
    {
        var codec = new ReedSolomonCodec(1, 1);
        var options = new ReedSolomonStreamOptions
        {
            ChunkSize = chunkSize,
            MaxConcurrentReads = maxConcurrentReads,
            MaxConcurrentWrites = maxConcurrentWrites,
        };

        await Should.ThrowAsync<ArgumentOutOfRangeException>(
            () => codec.VerifyAsync([Stream.Null, Stream.Null], options));
    }
}
