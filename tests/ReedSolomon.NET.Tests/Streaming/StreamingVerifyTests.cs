namespace ReedSolomon.NET.Tests.Streaming;

public class StreamingVerifyTests
{
    [Theory, ClassData(typeof(ShardConfigCases))]
    public async Task ReturnsTrue_ForConsistentShards(ShardConfigCase testCase)
    {
        const int SourceLength = 200_000;
        const int EncodeChunkSize = 64_000;
        const int VerifyChunkSize = 16_384;

        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);
        var originalBytes = RandomBytes(SourceLength, seed: 110);

        var shardStreams = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(
            new MemoryStream(originalBytes),
            shardStreams,
            new ReedSolomonStreamOptions { ChunkSize = EncodeChunkSize });

        // Shards hold no chunk size, so verifying with another one must work too.
        var verified = await codec.VerifyAsync(
            OpenShardReaders(ToShardBytes(shardStreams))!,
            new ReedSolomonStreamOptions { ChunkSize = VerifyChunkSize });

        verified.ShouldBeTrue();
    }

    [Theory, ClassData(typeof(ShardConfigCases))]
    public async Task ReturnsFalse_WhenAParityShardIsCorrupted(ShardConfigCase testCase)
    {
        const int SourceLength = 128_000;
        const int ChunkSize = 32_000;

        var options = new ReedSolomonStreamOptions { ChunkSize = ChunkSize };

        var codec = new ReedSolomonCodec(testCase.DataShards, testCase.ParityShards);
        var originalBytes = RandomBytes(SourceLength, seed: 120);

        var shardStreams = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(originalBytes), shardStreams, options);

        var shardBytes = ToShardBytes(shardStreams);
        shardBytes[testCase.DataShards][0] ^= 0xFF;

        var verified = await codec.VerifyAsync(OpenShardReaders(shardBytes)!, options);

        verified.ShouldBeFalse();
    }
}
