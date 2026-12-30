using ReedSolomon.NET.Sample.Storage;
using ReedSolomon.NET.Sample.Workflows;

namespace ReedSolomon.NET.Tests.Sample;

public sealed class FileEncoderTests : ShardDirectoryTest
{
    [Fact]
    public async Task Encode_ReplacesALargerSet()
    {
        var shards = Path.Combine(WorkingDirectory, "shards");
        var previousSource = await WriteFileAsync("previous.bin", RandomBytes(5000, seed: 7017));
        await FileEncoder.EncodeAsync(previousSource, shards, dataShards: 10, parityShards: 4);

        var source = RandomBytes(9000, seed: 7012);
        var replacement = await WriteFileAsync("replacement.bin", source);

        await EncodeAsync(replacement, shards);

        Directory.GetFileSystemEntries(shards)
            .Length
            .ShouldBe(DataShards + ParityShards);

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        (await FileDecoder.DecodeAsync(shards, output)).IntegrityVerified.ShouldBeTrue();
        (await File.ReadAllBytesAsync(output)).ShouldBe(source);
    }

    [Fact]
    public async Task Encode_ThatDoesNotFinishPreservesTheExistingSet()
    {
        var (source, _, shards) = await EncodeFileAsync();

        var replacement = await WriteFileAsync("replacement.bin", RandomBytes(9000, seed: 7011));

        await Should.ThrowAsync<OperationCanceledException>(() => EncodeAndCancelAsync(replacement, shards));

        Directory.GetDirectories(shards)
            .ShouldBeEmpty();

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        await FileDecoder.DecodeAsync(shards, output);
        (await File.ReadAllBytesAsync(output)).ShouldBe(source);
    }

    [Fact]
    public async Task Encode_PutsTheExistingSetBackWhenAFileCannotBeReplaced()
    {
        var (_, metadata, shards) = await EncodeFileAsync();

        var lastShard = metadata.TotalShards - 1;
        var original = await ReadShardsAsync(shards, lastShard);
        var replacement = await WriteFileAsync("replacement.bin", RandomBytes(9000, seed: 7014));

        // A directory cannot be replaced by a file, on any system.
        var blocked = Path.Combine(shards, $"shard.{lastShard:D2}");
        File.Delete(blocked);
        Directory.CreateDirectory(blocked);

        var exception = await Should.ThrowAsync<Exception>(() => EncodeAsync(replacement, shards));

        (exception is IOException or UnauthorizedAccessException).ShouldBeTrue();

        (await ReadShardsAsync(shards, lastShard)).ShouldBe(original);
        Directory.GetDirectories(shards, ".reedsolomon-*.tmp")
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task Encode_CannotReplaceItsSource()
    {
        var (_, _, shards) = await EncodeFileAsync();

        var source = Path.Combine(shards, "shard.01");
        var original = await File.ReadAllBytesAsync(source);

        await Should.ThrowAsync<IOException>(() => EncodeAsync(source, shards));

        (await File.ReadAllBytesAsync(source)).ShouldBe(original);
    }

    [Fact]
    public async Task Encode_ReadsTheFileThatTheSystemFindsThroughLinks()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows needs extra rights to create a link.");

        var source = RandomBytes(5000, seed: 7015);
        var deep = Directory.CreateDirectory(Path.Combine(WorkingDirectory, "real", "deep")).FullName;
        await WriteFileAsync(Path.Combine("real", "data.bin"), source);
        await WriteFileAsync("data.bin", [1, 2, 3]);
        File.CreateSymbolicLink(Path.Combine(deep, "alias.bin"), "../data.bin");
        Directory.CreateSymbolicLink(Path.Combine(WorkingDirectory, "link"), deep);

        var shards = Path.Combine(WorkingDirectory, "shards");

        var linkedSource = Path.Combine(WorkingDirectory, "link", "alias.bin");
        await EncodeAsync(linkedSource, shards);

        var output = Path.Combine(WorkingDirectory, "recovered.bin");
        await FileDecoder.DecodeAsync(shards, output);
        (await File.ReadAllBytesAsync(output)).ShouldBe(source);
    }

    [Fact]
    public async Task Encode_AcceptsNamesThatOnlyUnixAllows()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows cannot create such a file.");

        var source = await WriteFileAsync("backup 12:30\\a?.tar", RandomBytes(5000, seed: 7013));
        var shards = Path.Combine(WorkingDirectory, "shards");

        var metadata = await EncodeAsync(source, shards);

        metadata.OriginalFileName.ShouldBe("backup 12_30_a_.tar");
    }

    [Fact]
    public async Task Encode_ReadsAFileThatAnotherProgramHasOpen()
    {
        var source = await WriteFileAsync("open.bin", RandomBytes(5000, seed: 7018));
        await using var otherProgram = File.Open(source, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        var metadata = await EncodeAsync(source, Path.Combine(WorkingDirectory, "shards"));

        metadata.OriginalLength.ShouldBe(5000);
    }

    [Fact]
    public async Task Encode_FailsWhenTheSourceChanges()
    {
        var source = await WriteFileAsync("changing.bin", RandomBytes(5000, seed: 7019));
        var shards = Path.Combine(WorkingDirectory, "shards");

        var encoding = FileEncoder.EncodeAsync(
            source,
            shards,
            DataShards,
            ParityShards,
            onBytesRead: _ => File.SetLastWriteTimeUtc(source, DateTime.UnixEpoch));
        await Should.ThrowAsync<IOException>(encoding);

        Directory.GetFileSystemEntries(shards)
            .ShouldBeEmpty();
    }

    private static Task<ShardMetadata> EncodeAndCancelAsync(string sourceFile, string shardDirectory)
    {
        var cancellationSource = new CancellationTokenSource();

        return FileEncoder.EncodeAsync(
            sourceFile,
            shardDirectory,
            DataShards,
            ParityShards,
            onBytesRead: _ => cancellationSource.Cancel(),
            cancellationSource.Token);
    }
}
