namespace ReedSolomon.NET.Tests.Streaming;

public class StreamingDecodeTests
{
    [Theory, ClassData(typeof(ShardConfigCases))]
    public async Task RoundTripsSourceBytes_WithTwoShardsLost(ShardConfigCase testCase)
    {
        const int SourceLength = 200_000; // bigger than one chunk to exercise the loop
        const int ChunkSize = 64_000;

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize };

        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);
        var originalBytes = RandomBytes(SourceLength, seed: 70);

        var shardStreams = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(originalBytes), shardStreams, options);

        // Simulate the loss of two shards before decoding.
        var readers = OpenShardReaders(
            ToShardBytes(shardStreams),
            2,
            Math.Min(testCase.DataShards, codec.TotalShards - 1));

        var decoded = new MemoryStream();
        await codec.DecodeAsync(readers, decoded, originalBytes.LongLength, options);

        decoded
            .ToArray()
            .ShouldBe(originalBytes);
    }

    [Fact]
    public async Task DecodesLegacyPaddedShardSets()
    {
        // Older versions zero-padded every shard to a whole chunk on disk.
        // Parity over all-zero data positions is zero, so padding today's trimmed shards
        // with zeros reproduces the legacy on-disk bytes exactly. Such sets
        // must keep decoding - including through the reconstruction path.
        const int DataShards = 6;
        const int ParityShards = 3;
        const int ChunkSize = 16 * 1024;
        const int UnalignedTail = 4_321;
        const int SourceLength = ChunkSize * DataShards + UnalignedTail;

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize };

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var source = RandomBytes(SourceLength, seed: 500);

        var shardStreams = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(source), shardStreams, options);

        var legacyShards = ToShardBytes(shardStreams)
            .Select(shard =>
            {
                var paddedLength = (shard.Length + ChunkSize - 1) / ChunkSize * ChunkSize;
                var padded = new byte[paddedLength];
                shard.CopyTo(padded, 0);

                return padded;
            })
            .ToArray();

        // Lose two shards so the decode exercises reconstruction, not just reads.
        var readers = OpenShardReaders(legacyShards, 0, DataShards);
        var destination = new MemoryStream();
        await codec.DecodeAsync(readers, destination, source.LongLength, options);

        destination
            .ToArray()
            .ShouldBe(source, "legacy padded shard sets must keep decoding");
    }

    [Theory]
    [InlineData(5000, 1250, 0, false, 1)]
    [InlineData(5000, 1250, 0, true, 4)]
    [InlineData(1024, 256, 0, true, 1)]
    [InlineData(5000, 1250, 16384, false, 4)]
    [InlineData(5000, 0, 16384, false, 1)]
    public async Task RejectsTruncatedShardsBeforeWritingTheChunk(
        int tailLength,
        int truncatedTail,
        int prefixLength,
        bool missingData,
        int concurrentReads)
    {
        var codec = new ReedSolomonCodec(4, 2);
        var options = new ReedSolomonStreamOptions { ChunkSize = 4096, MaxConcurrentReads = concurrentReads };
        var source = RandomBytes(prefixLength + tailLength, seed: 7001);
        var writers = NewShardStreams(codec.TotalShards);

        await codec.EncodeAsync(new MemoryStream(source), writers, options);

        var truncatedLength = prefixLength / codec.DataShards + truncatedTail;
        var readers = writers
            .Select(writer => (Stream?)new NonSeekableReadOnlyStream(writer.ToArray()[..truncatedLength]))
            .ToArray();

        if (missingData)
        {
            readers[0] = null;
        }

        var destination = new MemoryStream();
        await Should.ThrowAsync<EndOfStreamException>(() =>
            codec.DecodeAsync(readers, destination, source.Length, options));

        destination
            .ToArray()
            .ShouldBe(source[..prefixLength], "seed: 7001");
    }
}
