namespace ReedSolomon.NET.Tests.Streaming;

/// <summary>
/// Tests of <see cref="ReedSolomonCodec.EncodeAsync"/>, which encodes a single source.
/// </summary>
public class StreamingEncodeTests
{
    // The layout is a storage format: shards on disk depend on it.
    [Fact]
    public async Task SingleSource_DealsTheDataOutChunkByChunk()
    {
        var codec = new ReedSolomonCodec(2, 1);
        var source = Enumerable.Range(1, 14)
            .Select(value => (byte)value)
            .ToArray();

        var shards = NewShardStreams(codec.TotalShards);

        await codec.EncodeAsync(new MemoryStream(source), shards, new ReedSolomonStreamOptions { ChunkSize = 4 });

        shards[0]
            .ToArray()
            .ShouldBe([1, 2, 3, 4, 9, 10, 11, 12]);

        shards[1]
            .ToArray()
            .ShouldBe([5, 6, 7, 8, 13, 14, 0, 0]);
    }

    // Padding to a whole chunk would waste space, and the lengths would differ from those
    // of shards that ReconstructAsync writes.
    [Fact]
    public async Task SingleSource_TrimsTheFinalChunk()
    {
        const int DataShards = 10;
        const int ParityShards = 4;
        const int ChunkSize = 64 * 1024;
        const int SourceLength = 1024;

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var shardStreams = NewShardStreams(codec.TotalShards);

        await codec.EncodeAsync(
            new MemoryStream(RandomBytes(SourceLength, seed: 140)),
            shardStreams,
            new ReedSolomonStreamOptions { ChunkSize = ChunkSize });

        foreach (var stream in shardStreams)
        {
            stream.Length.ShouldBe(SourceLength);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(1000)]
    public async Task ShortReads_DoNotEndTheStreamEarly(int maxBytesPerRead)
    {
        var codec = new ReedSolomonCodec(4, 2);
        var options = new ReedSolomonStreamOptions { ChunkSize = 1024, MaxConcurrentReads = 2 };
        var source = RandomBytes(10_000, seed: 90);
        var shards = NewShardStreams(codec.TotalShards);

        var length = await codec.EncodeAsync(new ShortReadStream(source, maxBytesPerRead), shards, options);
        length.ShouldBe(source.Length);

        var readers = ToShardBytes(shards)
            .Select((shard, index) => index is 1 or 4 ? null : (Stream)new ShortReadStream(shard, maxBytesPerRead))
            .ToArray();

        var restored = new MemoryStream();
        await codec.DecodeAsync(readers, restored, length, options);
        restored
            .ToArray()
            .ShouldBe(source);
    }

    [Fact]
    public async Task RoundTrips_ThroughNonSeekableStream()
    {
        const int SourceLength = 84_321;
        var codec = new ReedSolomonCodec(6, 3);
        var sourceBytes = RandomBytes(SourceLength, seed: 23);

        var shardStreams = NewShardStreams(codec.TotalShards);
        var options = new ReedSolomonStreamOptions { ChunkSize = 32 * 1024 };

        var originalLength = await codec.EncodeAsync(
            new NonSeekableReadOnlyStream(sourceBytes),
            shardStreams,
            options);
        originalLength.ShouldBe(SourceLength);

        var readers = OpenShardReaders(ToShardBytes(shardStreams));
        var destination = new MemoryStream();
        await codec.DecodeAsync(readers, destination, originalLength, options);

        destination
            .ToArray()
            .ShouldBe(sourceBytes);
    }

    // Decoding reads parity only for lost shards, so a round trip could miss wrong parity.
    [Fact]
    public async Task ConcurrentWrites_ProduceTheSameShardsAsSequentialWrites()
    {
        const int ChunkSize = 8 * 1024;
        const int UnalignedTail = 123;

        var codec = new ReedSolomonCodec(5, 3);
        var source = RandomBytes(codec.DataShards * ChunkSize * 3 + UnalignedTail, seed: 17);
        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize };

        var sequentialShards = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(source), sequentialShards, options with { MaxConcurrentWrites = 1 });

        var concurrentShards = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(source), concurrentShards, options with { MaxConcurrentWrites = 8 });

        ToShardBytes(concurrentShards)
            .ShouldDeepEqual(ToShardBytes(sequentialShards));
    }

    [Fact]
    public async Task NullWriterEntry_ThrowsBeforeWritingAnything()
    {
        const int DataShards = 4;
        const int ParityShards = 2;
        const int NullWriterIndex = 3;
        const int SourceLength = 1024;

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var writers = NewShardStreams(codec.TotalShards)
            .Cast<Stream>()
            .ToArray();
        writers[NullWriterIndex] = null!;

        await Should.ThrowAsync<ArgumentException>(async () =>
            await codec.EncodeAsync(new MemoryStream(RandomBytes(SourceLength, seed: 170)), writers));

        // Fail-fast contract: nothing may reach the remaining writers.
        writers
            .OfType<MemoryStream>()
            .ShouldAllBe(w => w.Length == 0, "a null writer must be rejected before any shard bytes are written");
    }

    [Theory]
    [InlineData(1)] // sequential writes
    [InlineData(6)] // concurrent writes - the fault must be observed across the whole batch
    public async Task FailingWriter_SurfacesTheFault_AndLeavesTheCodecUsable(int maxConcurrentWrites)
    {
        const int DataShards = 4;
        const int ParityShards = 2;
        const int ChunkSize = 4 * 1024;
        const int FailingIndex = 2;
        const int SourceLength = ChunkSize * DataShards * 3; // several chunk loops

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize, MaxConcurrentWrites = maxConcurrentWrites };

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var writers = NewShardStreams(codec.TotalShards)
            .Cast<Stream>()
            .ToArray();
        writers[FailingIndex] = new FailingWriteStream();

        var exception = await Record.ExceptionAsync(async () =>
            await codec.EncodeAsync(new MemoryStream(RandomBytes(SourceLength, seed: 180)), writers, options));

        exception.ShouldBeOfType<IOException>();

        // The failure must not poison the codec or the buffer pool: a clean
        // round-trip on the same instance must still succeed.
        var source = RandomBytes(SourceLength, seed: 181);
        var healthyWriters = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(source), healthyWriters, options);

        var destination = new MemoryStream();
        await codec.DecodeAsync(
            shards: OpenShardReaders(ToShardBytes(healthyWriters), 0),
            destination,
            source.LongLength,
            options);

        destination
            .ToArray()
            .ShouldBe(source);
    }
}
