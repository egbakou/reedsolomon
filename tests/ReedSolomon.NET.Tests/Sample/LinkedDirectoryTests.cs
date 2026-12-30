using ReedSolomon.NET.Sample.Workflows;

namespace ReedSolomon.NET.Tests.Sample;

public sealed class LinkedDirectoryTests : ShardDirectoryTest
{
    [Fact]
    public async Task ShardSet_IsProtectedWhenALinkNamesItsDirectory()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows needs extra rights to create a link.");
        var (_, metadata, shards) = await EncodeFileAsync();

        var original = await ReadShardsAsync(shards, metadata.TotalShards);
        var link = Path.Combine(WorkingDirectory, "link");
        Directory.CreateSymbolicLink(link, shards);

        var shardThroughLink = Path.Combine(link, "shard.00");

        await Should.ThrowAsync<IOException>(() => FileDecoder.DecodeAsync(shards, shardThroughLink));
        await Should.ThrowAsync<IOException>(() => EncodeAsync(shardThroughLink, shards));

        var linkToShard = Path.Combine(WorkingDirectory, "alias.bin");
        File.CreateSymbolicLink(linkToShard, Path.Combine(shards, "shard.00"));
        await Should.ThrowAsync<IOException>(() => EncodeAsync(linkToShard, shards));

        (await ReadShardsAsync(shards, metadata.TotalShards)).ShouldBe(original);
        Directory.GetFileSystemEntries(shards, ".reedsolomon-*.tmp")
            .ShouldBeEmpty();
    }
}
