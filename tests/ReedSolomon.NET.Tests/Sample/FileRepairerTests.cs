using System.Security.Cryptography;
using ReedSolomon.NET.Sample.Storage;
using ReedSolomon.NET.Sample.Workflows;

namespace ReedSolomon.NET.Tests.Sample;

public sealed class FileRepairerTests : ShardDirectoryTest
{
    [Fact]
    public async Task Repair_RestoresEveryKindOfDamage()
    {
        const int TwoStripeFileLength = (ShardMetadata.MaxChunkSize + 1) * DataShards;
        var (_, metadata, shards) = await EncodeFileAsync(TwoStripeFileLength);
        var original = await ReadShardsAsync(shards, metadata.TotalShards);

        File.Delete(Path.Combine(shards, "shard.00"));
        await DamageChunkAsync(Path.Combine(shards, "shard.01"), chunkIndex: 0, metadata.ChunkSize);
        await DamageChunkAsync(Path.Combine(shards, "shard.02"), chunkIndex: 1, metadata.ChunkSize);
        await FlipByteAsync(Path.Combine(shards, "shard.05"), position: 100);

        var report = await ShardInspector.InspectAsync(shards);
        report.States.ShouldBe(
            [ShardState.Missing, ShardState.Corrupt, ShardState.Corrupt, ShardState.Ok, ShardState.Ok, ShardState.Corrupt]);
        report.DamagedChunks.ShouldBe([0, 1, 1, 0, 0, 0]);
        report.IsRecoverable.ShouldBeTrue();
        report.IsConsistent.ShouldBeTrue();

        (await FileRepairer.RepairAsync(shards)).ShouldBe([0, 1, 2, 5]);

        var repaired = await ReadShardsAsync(shards, metadata.TotalShards);
        for (var i = 0; i < original.Length; i++)
        {
            repaired[i].AsSpan().SequenceEqual(original[i]).ShouldBeTrue($"shard {i}");
        }

        (await FileRepairer.RepairAsync(shards)).ShouldBeEmpty();
        Directory.GetDirectories(shards)
            .ShouldBeEmpty();
    }

    // With one shard lost, the parity shows the wrong chunk. With two, only the SHA-256 does.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Repair_ReplacesNothingWhenAChunkIsWrongButHasAGoodChecksum(int lostShards)
    {
        var (_, metadata, shards) = await EncodeFileAsync();
        await ReplaceChunkAsync(Path.Combine(shards, "shard.00"));

        var remainingShards = metadata.TotalShards - lostShards;
        for (var i = remainingShards; i < metadata.TotalShards; i++)
        {
            File.Delete(Path.Combine(shards, $"shard.{i:D2}"));
        }

        var original = await ReadShardsAsync(shards, remainingShards);

        await Should.ThrowAsync<InvalidDataException>(() => FileRepairer.RepairAsync(shards));

        (await ReadShardsAsync(shards, remainingShards)).ShouldBe(original);
        Directory.GetFileSystemEntries(shards)
            .Length
            .ShouldBe(remainingShards);
    }

    [Fact]
    public async Task Repair_DoesNotReplaceALink()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows needs extra rights to create a link.");
        var (_, metadata, shards) = await EncodeFileAsync();

        var shard = Path.Combine(shards, "shard.03");
        var otherDisk = Path.Combine(WorkingDirectory, "shard.03");
        await DamageChunkAsync(shard, chunkIndex: 0, metadata.ChunkSize);
        File.Move(shard, otherDisk);
        File.CreateSymbolicLink(shard, otherDisk);

        await Should.ThrowAsync<IOException>(() => FileRepairer.RepairAsync(shards));

        new FileInfo(shard).LinkTarget.ShouldBe(otherDisk);
    }

    [Fact]
    public async Task Repair_FailsWhenTooManyShardsAreLost()
    {
        var (_, _, shards) = await EncodeFileAsync();
        for (var i = 0; i < 3; i++)
        {
            File.Delete(Path.Combine(shards, $"shard.{i:D2}"));
        }

        await Should.ThrowAsync<InvalidOperationException>(() => FileRepairer.RepairAsync(shards));
    }

    /// <summary>
    /// Changes the only chunk of a shard and its checksum too.
    /// </summary>
    private static async Task ReplaceChunkAsync(string path)
    {
        var bytes = await File.ReadAllBytesAsync(path);
        var chunkLength = bytes.Length - ShardHeader.Length - SHA256.HashSizeInBytes;
        var chunk = bytes.AsMemory(ShardHeader.Length, chunkLength);
        chunk.Span[0] ^= 0xFF;

        var checksum = SHA256.HashData(chunk.Span);
        checksum.CopyTo(bytes, ShardHeader.Length + chunkLength);
        await File.WriteAllBytesAsync(path, bytes);
    }
}
