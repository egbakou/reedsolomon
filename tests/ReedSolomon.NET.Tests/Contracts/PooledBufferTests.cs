using ReedSolomon.NET.Internal.Multiplication;

namespace ReedSolomon.NET.Tests.Contracts;

/// <summary>
/// Every pooled buffer must go back to the pool. One that does not changes no result,
/// so only counting them shows it.
/// </summary>
[Collection(nameof(AllocationTestCollection))]
public class PooledBufferTests
{
    /// <summary>
    /// A leak grows with the number of calls. That sets it apart from the few buffers
    /// that the runtime and the test runner may hold at the same time.
    /// </summary>
    private const int CallCount = 50;

    private const int DataShards = 4;
    private const int ParityShards = 2;
    private const int ChunkSize = 1024;
    private const int ChunkCount = 4;
    private const int SourceLength = ChunkSize * DataShards * ChunkCount;

    private static readonly ReedSolomonStreamOptions StreamOptions = new()
    {
        ChunkSize = ChunkSize,
        MaxConcurrentReads = 2,
        MaxConcurrentWrites = 2
    };

    private readonly ReedSolomonCodec _codec = new(DataShards, ParityShards);

    [Fact]
    public async Task Verify_ReturnsEveryBuffer()
    {
        var shards = MakeEncodedShards(_codec, shardSize: 4 * 1024, seed: 800);

        await AssertReturnsEveryBufferAsync(() => Task.FromResult(_codec.Verify(shards)));
    }

    [Fact]
    public async Task Encode_ReturnsEveryBuffer_ForShardsLargerThanTheCaches()
    {
        Assert.SkipUnless(TileBuffer.IsSupported, "Only CPUs with AVX2 use pooled buffers to encode.");

        // Enough shards and bytes to buffer both the inputs and the outputs.
        const int DataShards = 24;
        const int ParityShards = 7;
        const int ShardSize = 32 * 1024 * 1024 / DataShards;

        var codec = new ReedSolomonCodec(
            DataShards,
            ParityShards,
            new ReedSolomonOptions { MaxDegreeOfParallelism = 2 });

        var shards = MakeShards(DataShards, ParityShards, ShardSize, seed: 801);

        await AssertReturnsEveryBufferAsync(() =>
        {
            codec.Encode(shards);

            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StreamMethods_ReturnEveryBuffer(bool readFails)
    {
        var source = RandomBytes(SourceLength, seed: 802);
        var encoded = NewShardStreams(_codec.TotalShards);
        await _codec.EncodeAsync(new MemoryStream(source), encoded, StreamOptions);

        var shardBytes = ToShardBytes(encoded);

        await AssertStreamMethodAsync(() => _codec.EncodeAsync(
            OpenReader(source, readFails),
            NewShardStreams(_codec.TotalShards),
            StreamOptions));

        await AssertStreamMethodAsync(() => _codec.EncodeParityAsync(
            OpenReaders(shardBytes[..DataShards], readFails)!,
            NewShardStreams(ParityShards),
            StreamOptions));

        await AssertStreamMethodAsync(() => _codec.VerifyAsync(
            OpenReaders(shardBytes, readFails)!,
            StreamOptions));

        await AssertStreamMethodAsync(() => _codec.DecodeAsync(
            OpenReaders(shardBytes, readFails, lostIndices: [0, 1]),
            new MemoryStream(),
            SourceLength,
            StreamOptions));

        await AssertStreamMethodAsync(() => _codec.ReconstructAsync(
            OpenReaders(shardBytes, readFails, lostIndices: [0]),
            [new MemoryStream(), null, null, null, null, null],
            StreamOptions));

        return;

        Task AssertStreamMethodAsync(Func<Task> callAsync)
            => readFails
                ? AssertReturnsEveryBufferAsync(() => Should.ThrowAsync<IOException>(callAsync()))
                : AssertReturnsEveryBufferAsync(callAsync);
    }

    [Fact]
    public async Task EncodeAsync_ReturnsEveryBuffer_WhenAWriteFails()
    {
        var source = RandomBytes(SourceLength, seed: 803);

        await AssertReturnsEveryBufferAsync(() =>
        {
            Stream[] writers = [.. NewShardStreams(_codec.TotalShards)];
            writers[1] = new FailingWriteStream();

            var encoding = _codec.EncodeAsync(new MemoryStream(source), writers, StreamOptions);

            return Should.ThrowAsync<IOException>(encoding);
        });
    }

    [Fact]
    public async Task EncodeAsync_ReturnsEveryBuffer_WhenCanceled()
    {
        var sourceBytes = RandomBytes(SourceLength, seed: 804);

        await AssertReturnsEveryBufferAsync(async () =>
        {
            using var cancellationSource = new CancellationTokenSource();
            var source = new TokenIgnoringStream(sourceBytes, onRead: cancellationSource.Cancel);
            var encoding = _codec.EncodeAsync(
                source,
                NewShardStreams(_codec.TotalShards),
                StreamOptions,
                cancellationSource.Token);

            await Should.ThrowAsync<OperationCanceledException>(encoding);
        });
    }

    private static Stream?[] OpenReaders(byte[][] shardBytes, bool readFails, params int[] lostIndices)
    {
        const int FailingIndex = 2;
        var readers = OpenShardReaders(shardBytes, lostIndices);
        readers[FailingIndex] = OpenReader(shardBytes[FailingIndex], readFails);

        return readers;
    }

    // Fails at the second chunk, while the first is processed.
    private static MemoryStream OpenReader(byte[] content, bool readFails)
        => readFails
            ? new FailingReadStream(content, readsBeforeFailing: 1)
            : new MemoryStream(content, writable: false);

    private static async Task AssertReturnsEveryBufferAsync(Func<Task> callAsync)
    {
        using var counter = new PooledBufferCounter();

        for (var i = 0; i < CallCount; i++)
        {
            await callAsync();
        }

        counter.RentedCount.ShouldBeGreaterThanOrEqualTo(CallCount, "the call must rent buffers to prove anything");

        // Below zero, a buffer went back twice, and two callers could then get the same one.
        counter.MissingCount.ShouldBeInRange(-CallCount + 1, CallCount - 1, $"missing buffers after {CallCount} calls");
    }
}
