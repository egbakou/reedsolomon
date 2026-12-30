namespace ReedSolomon.NET.Tests.Streaming;

/// <summary>
/// A failed operation must wait for the transfers that still use its pooled buffers.
/// Otherwise they would write into memory that another caller has rented.
/// </summary>
public class BufferOwnershipTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentWrites_DrainPendingWritesWhenDispatchThrows(bool reconstruct)
    {
        var codec = new ReedSolomonCodec(4, 2);
        var source = RandomBytes(1024, seed: 7005);
        var options = new ReedSolomonStreamOptions { ChunkSize = 4096, MaxConcurrentWrites = 2 };
        await using var pendingWriter = new GatedWriteStream();
        await using var failingWriter = new ThrowingWriteStream();
        var writers = new Stream[] { pendingWriter, failingWriter, Stream.Null, Stream.Null, Stream.Null, Stream.Null };
        var encoded = NewShardStreams(codec.TotalShards);

        await codec.EncodeAsync(new MemoryStream(source), encoded, options);

        var readers = OpenShardReaders(ToShardBytes(encoded), lostIndices: [0, 1]);
        var operation = reconstruct
            ? codec.ReconstructAsync(readers, rebuilt: [pendingWriter, failingWriter, null, null, null, null], options)
            : codec.EncodeAsync(new MemoryStream(source), writers, options);

        try
        {
            await failingWriter.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            operation.IsCompleted.ShouldBeFalse("the first writer still owns the pooled memory");
            pendingWriter.Buffer
                .ToArray()
                .ShouldBe(source, "seed: 7005");
        }
        finally
        {
            pendingWriter.Release.TrySetResult();

            var error = await Should.ThrowAsync<IOException>(() => operation);
            error.ShouldBeSameAs(failingWriter.Error);
            await pendingWriter.Finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }

        pendingWriter
            .ToArray()
            .ShouldBe(source, "seed: 7005");
    }

    [Fact]
    public async Task FailedWrite_WaitsForTheReadAhead()
    {
        const int ChunkSize = 1024;
        var codec = new ReedSolomonCodec(1, 1);
        await using var source = new GatedSecondReadStream(RandomBytes(2 * ChunkSize, seed: 7006));

        Stream[] writers = [new FailingWriteStream(), Stream.Null];
        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize };
        var operation = codec.EncodeAsync(source, writers, options);

        await source.SecondReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var finished = await Task.WhenAny(operation, Task.Delay(100));
        finished.ShouldNotBeSameAs(operation, "the read still owns the pooled memory");
        source.Release.TrySetResult();
        await Should.ThrowAsync<IOException>(() => operation.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
