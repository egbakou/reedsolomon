using ReedSolomon.NET.Sample.Storage;
using ReedSolomon.NET.Sample.Workflows;

namespace ReedSolomon.NET.Tests.Sample;

public sealed class FileDecoderTests : ShardDirectoryTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Decode_PublishesOnlyVerifiedOutput(bool invalidHash)
    {
        var (source, metadata, shards) = await EncodeFileAsync();

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        byte[] previousOutput = [1, 2, 3];
        await File.WriteAllBytesAsync(output, previousOutput);
        File.Delete(Path.Combine(shards, "shard.00"));

        if (invalidHash)
        {
            var wrongMetadata = metadata with { Sha256 = new string('0', 64) };
            await ReplaceHeadersAsync(shards, wrongMetadata, firstShard: 1);
        }

        var result = await FileDecoder.DecodeAsync(shards, output);

        result.IntegrityVerified.ShouldBe(invalidHash is false);
        (await File.ReadAllBytesAsync(output)).ShouldBe(invalidHash ? previousOutput : source);
        Directory.GetFiles(WorkingDirectory, ".reedsolomon-*.tmp")
            .ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(16384)]
    public async Task Decode_RestoresFilesOfAnyLength(int length)
    {
        var (source, _, shards) = await EncodeFileAsync(length);

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        File.Delete(Path.Combine(shards, "shard.00"));

        (await FileDecoder.DecodeAsync(shards, output)).IntegrityVerified.ShouldBeTrue();

        (await File.ReadAllBytesAsync(output)).ShouldBe(source);
    }

    [Fact]
    public async Task Decode_UsesTheGoodChunksOfDamagedShards()
    {
        const int TwoStripeFileLength = (ShardMetadata.MaxChunkSize + 1) * DataShards;
        var (source, metadata, shards) = await EncodeFileAsync(TwoStripeFileLength);

        // More shards than the parity can replace, but only two in each stripe.
        for (var i = 0; i < DataShards; i++)
        {
            await DamageChunkAsync(Path.Combine(shards, $"shard.{i:D2}"), chunkIndex: i / 2, metadata.ChunkSize);
        }

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        var result = await FileDecoder.DecodeAsync(shards, output);

        result.RebuiltChunks.ShouldBe(4);
        (await File.ReadAllBytesAsync(output)).AsSpan().SequenceEqual(source).ShouldBeTrue();
    }

    [Fact]
    public async Task Decode_UsesTheChunksBehindDamagedHeaders()
    {
        var (source, _, shards) = await EncodeFileAsync();

        // One good header is enough for the whole set.
        for (var i = 0; i < DataShards + ParityShards - 1; i++)
        {
            await FlipByteAsync(Path.Combine(shards, $"shard.{i:D2}"), position: 100);
        }

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        await FileDecoder.DecodeAsync(shards, output);

        (await File.ReadAllBytesAsync(output)).ShouldBe(source);
    }

    [Fact]
    public async Task Decode_IgnoresShardsThatDoNotBelong()
    {
        var (source, _, shards) = await EncodeFileAsync();

        var otherFile = await WriteFileAsync("other.bin", RandomBytes(5000, seed: 7016));
        var otherShards = Path.Combine(WorkingDirectory, "other");
        await EncodeAsync(otherFile, otherShards);

        File.Copy(Path.Combine(otherShards, "shard.01"), Path.Combine(shards, "shard.01"), overwrite: true);
        File.Copy(Path.Combine(shards, "shard.00"), Path.Combine(shards, "shard.02"), overwrite: true);

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        var result = await FileDecoder.DecodeAsync(shards, output);

        result.States[1].ShouldBe(ShardState.Corrupt);
        result.States[2].ShouldBe(ShardState.Corrupt);
        (await File.ReadAllBytesAsync(output)).ShouldBe(source);
    }

    [Fact]
    public async Task Decode_TooMuchDamagePreservesExistingOutputAndDeletesTemporaryFile()
    {
        var (_, _, shards) = await EncodeFileAsync();

        for (var i = 0; i <= ParityShards; i++)
        {
            var path = Path.Combine(shards, $"shard.{i:D2}");
            var truncated = (await File.ReadAllBytesAsync(path))[..^1];
            await File.WriteAllBytesAsync(path, truncated);
        }

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        await File.WriteAllTextAsync(output, "existing output");

        await Should.ThrowAsync<InvalidDataException>(() => FileDecoder.DecodeAsync(shards, output));

        (await ShardInspector.InspectAsync(shards)).IsRecoverable.ShouldBeFalse();
        (await File.ReadAllTextAsync(output)).ShouldBe("existing output");
        Directory.GetFiles(WorkingDirectory, ".reedsolomon-*.tmp")
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task Decode_CannotOverwriteItsShardSet()
    {
        var (_, _, shards) = await EncodeFileAsync();

        var output = Path.Combine(shards, "shard.00");
        var original = await File.ReadAllBytesAsync(output);

        await Should.ThrowAsync<IOException>(() => FileDecoder.DecodeAsync(shards, output));

        (await File.ReadAllBytesAsync(output)).ShouldBe(original);
    }

    [Fact]
    public async Task Decode_CancellationPreservesExistingOutput()
    {
        var (_, _, shards) = await EncodeFileAsync();

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        await File.WriteAllTextAsync(output, "existing output");

        await Should.ThrowAsync<OperationCanceledException>(() =>
            FileDecoder.DecodeAsync(shards, output, new CancellationToken(canceled: true)));

        (await File.ReadAllTextAsync(output)).ShouldBe("existing output");
        Directory.GetFiles(WorkingDirectory, ".reedsolomon-*.tmp")
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task Decode_CreatesTheOutputDirectory()
    {
        var (source, _, shards) = await EncodeFileAsync();

        var output = Path.Combine(WorkingDirectory, "new", "folder", "recovered.bin");

        await FileDecoder.DecodeAsync(shards, output);

        (await File.ReadAllBytesAsync(output)).ShouldBe(source);
    }

    [Fact]
    public async Task Decode_TreatsAnUnreadableShardAsLost()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "File locks are advisory on Unix.");
        var (source, _, shards) = await EncodeFileAsync();

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        var lockedShard = Path.Combine(shards, "shard.01");
        await using var lockingStream = File.Open(lockedShard, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var result = await FileDecoder.DecodeAsync(shards, output);

        result.States[1].ShouldBe(ShardState.Unreadable);
        (await File.ReadAllBytesAsync(output)).ShouldBe(source);
    }

    private static async Task ReplaceHeadersAsync(string directory, ShardMetadata metadata, int firstShard)
    {
        for (var i = firstShard; i < metadata.TotalShards; i++)
        {
            await using var shard = File.OpenWrite(Path.Combine(directory, $"shard.{i:D2}"));
            var header = new ShardHeader(i, metadata);
            await shard.WriteAsync(header.ToBytes());
        }
    }
}
