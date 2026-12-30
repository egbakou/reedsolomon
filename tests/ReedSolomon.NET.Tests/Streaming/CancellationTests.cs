namespace ReedSolomon.NET.Tests.Streaming;

public class CancellationTests
{
    private const int DataShards = 4;
    private const int ParityShards = 2;
    private const int ChunkSize = 4 * 1024;
    private const int SourceLength = ChunkSize * DataShards * 4;

    /// <summary>
    /// Any value works: the blocked stream never lets the operation finish by itself.
    /// </summary>
    private const int CancelDelayMilliseconds = 50;

    private static readonly ReedSolomonStreamOptions Options = new() { ChunkSize = ChunkSize };

    [Fact]
    public async Task DecodeAsync_CanceledWhileReading_ThrowsOperationCanceled()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var shardBytes = await EncodeToShardBytesAsync(codec);

        var readers = OpenShardReaders(shardBytes);
        readers[1] = new BlockingAfterNReadsStream(shardBytes[1], readsBeforeBlocking: 0);

        using var cancellationSource = new CancellationTokenSource(CancelDelayMilliseconds);
        var destination = new MemoryStream();

        var decoding = codec.DecodeAsync(
            readers,
            destination,
            SourceLength,
            Options,
            cancellationSource.Token);

        await Should.ThrowAsync<OperationCanceledException>(decoding);
    }

    [Fact]
    public async Task EncodeAsync_ReportsTheTokenOfTheCaller()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var sourceBytes = RandomBytes(SourceLength, seed: 630);
        var source = new BlockingAfterNReadsStream(sourceBytes, readsBeforeBlocking: 1);
        using var cancellationSource = new CancellationTokenSource(CancelDelayMilliseconds);

        var encoding = codec.EncodeAsync(
            source,
            NewShardStreams(codec.TotalShards),
            Options,
            cancellationSource.Token);

        var exception = await Should.ThrowAsync<OperationCanceledException>(encoding);
        exception.CancellationToken.ShouldBe(cancellationSource.Token);
    }

    [Fact]
    public async Task EncodeAsync_StopsWhenTheStreamsIgnoreTheToken()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        using var cancellationSource = new CancellationTokenSource();
        var writers = NewShardStreams(codec.TotalShards);
        var sourceBytes = RandomBytes(SourceLength, seed: 631);
        var source = new TokenIgnoringStream(sourceBytes, onRead: cancellationSource.Cancel);

        var encoding = codec.EncodeAsync(source, writers, Options, cancellationSource.Token);

        await Should.ThrowAsync<OperationCanceledException>(encoding);
    }

    [Fact]
    public async Task Codec_RemainsFullyUsable_AfterACanceledOperation()
    {
        var codec = new ReedSolomonCodec(DataShards, ParityShards);

        var blockedSourceBytes = RandomBytes(SourceLength, seed: 610);
        var blockedSource = new BlockingAfterNReadsStream(blockedSourceBytes, readsBeforeBlocking: 1);
        using (var cancellationSource = new CancellationTokenSource(CancelDelayMilliseconds))
        {
            var encoding = codec.EncodeAsync(
                blockedSource,
                NewShardStreams(codec.TotalShards),
                Options,
                cancellationSource.Token);
            await Should.ThrowAsync<OperationCanceledException>(encoding);
        }

        var source = RandomBytes(SourceLength, seed: 611);
        var writers = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(source), writers, Options);

        var readers = OpenShardReaders(ToShardBytes(writers), 0);
        var destination = new MemoryStream();
        await codec.DecodeAsync(readers, destination, source.LongLength, Options);

        destination
            .ToArray()
            .ShouldBe(source);
    }

    private static async Task<byte[][]> EncodeToShardBytesAsync(ReedSolomonCodec codec)
    {
        var writers = NewShardStreams(codec.TotalShards);
        var source = new MemoryStream(RandomBytes(SourceLength, seed: 620));
        await codec.EncodeAsync(source, writers, Options);

        return ToShardBytes(writers);
    }
}
