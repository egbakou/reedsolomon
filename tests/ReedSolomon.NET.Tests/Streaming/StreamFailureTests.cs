namespace ReedSolomon.NET.Tests.Streaming;

/// <summary>
/// A failure must reach the caller even while another stream waits, which can be forever.
/// </summary>
public class StreamFailureTests
{
    private const int DataShards = 4;
    private const int ParityShards = 2;
    private const int ChunkSize = 4 * 1024;
    private const int SourceLength = ChunkSize * DataShards * 4;
    private static readonly TimeSpan HangTimeout = TimeSpan.FromSeconds(10);
    private static readonly ReedSolomonStreamOptions Options = new() { ChunkSize = ChunkSize };

    [Fact]
    public async Task EncodeAsync_ReportsAFailedWriteWhileTheSourceIsWaiting()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);

        // The first chunk takes one read per data shard, so the read ahead of it waits forever.
        var sourceBytes = RandomBytes(SourceLength, seed: 632);
        var source = new BlockingAfterNReadsStream(sourceBytes, readsBeforeBlocking: DataShards);

        var writers = NewShardStreams(codec.TotalShards)
            .Cast<Stream>()
            .ToArray();
        writers[0] = new FailingWriteStream();

        var encoding = codec.EncodeAsync(source, writers, Options);
        await Should.ThrowAsync<IOException>(encoding.WaitAsync(HangTimeout));
    }

    [Fact]
    public async Task DecodeAsync_ReportsAFailedReadWhileAnotherShardIsWaiting()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var shardBytes = await EncodeToShardBytesAsync(codec);

        var readers = OpenShardReaders(shardBytes);
        readers[0] = new BlockingAfterNReadsStream(shardBytes[0], readsBeforeBlocking: 0);
        readers[1] = new FailingReadStream([], readsBeforeFailing: 0);

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize, MaxConcurrentReads = DataShards };

        var decoding = codec.DecodeAsync(readers, new MemoryStream(), SourceLength, options);
        await Should.ThrowAsync<IOException>(decoding.WaitAsync(HangTimeout));
    }

    [Fact]
    public async Task DecodeAsync_ReportsAFailedReadWhileTheDestinationIsWaiting()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var shardBytes = await EncodeToShardBytesAsync(codec);

        var readers = OpenShardReaders(shardBytes);
        readers[0] = new FailingReadStream(shardBytes[0], readsBeforeFailing: 1);

        var decoding = codec.DecodeAsync(readers, new BlockedWriteStream(), SourceLength, Options);
        await Should.ThrowAsync<IOException>(decoding.WaitAsync(HangTimeout));
    }

    [Fact]
    public async Task DecodeAsync_ReportsDifferentLengthsWhileAnotherShardIsWaiting()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var shardBytes = await EncodeToShardBytesAsync(codec);

        var readers = OpenShardReaders(shardBytes);
        readers[1] = new MemoryStream(shardBytes[1][..100]);
        readers[2] = new BlockingAfterNReadsStream(shardBytes[2], readsBeforeBlocking: 0);

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize, MaxConcurrentReads = DataShards };

        var decoding = codec.DecodeAsync(readers, new MemoryStream(), SourceLength, options);
        await Should.ThrowAsync<InvalidDataException>(decoding.WaitAsync(HangTimeout));
    }

    [Fact]
    public async Task DecodeAsync_ReportsAFailedDestinationWhileAShardIsWaiting()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var shardBytes = await EncodeToShardBytesAsync(codec);

        var readers = OpenShardReaders(shardBytes);
        readers[0] = new BlockingAfterNReadsStream(shardBytes[0], readsBeforeBlocking: 1);

        var decoding = codec.DecodeAsync(readers, new FailingWriteStream(), SourceLength, Options);
        await Should.ThrowAsync<IOException>(decoding.WaitAsync(HangTimeout));
    }

    [Fact]
    public async Task VerifyAsync_ReportsAMismatchWhileAShardIsWaiting()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var shardBytes = await EncodeToShardBytesAsync(codec);
        shardBytes[1][0] ^= 0xFF;

        var readers = OpenShardReaders(shardBytes)
            .Select(reader => reader!)
            .ToArray();
        readers[0] = new BlockingAfterNReadsStream(shardBytes[0], readsBeforeBlocking: 1);

        var matches = await codec
            .VerifyAsync(readers, Options)
            .WaitAsync(HangTimeout);

        matches.ShouldBeFalse();
    }

    private static async Task<byte[][]> EncodeToShardBytesAsync(ReedSolomonCodec codec)
    {
        var writers = NewShardStreams(codec.TotalShards);
        var source = new MemoryStream(RandomBytes(SourceLength, seed: 620));
        await codec.EncodeAsync(source, writers, Options);

        return ToShardBytes(writers);
    }
}
