using System.Security.Cryptography;
using ReedSolomon.NET.Sample.Storage;
using ReedSolomon.NET.Sample.Workflows;

namespace ReedSolomon.NET.Tests.Sample;

/// <summary>
/// Gives each test its own temporary directory.
/// </summary>
public abstract class ShardDirectoryTest : IDisposable
{
    protected const int DataShards = 4;
    protected const int ParityShards = 2;

    protected ShardDirectoryTest()
        => WorkingDirectory = Directory.CreateTempSubdirectory("reedsolomon-tests-").FullName;

    protected string WorkingDirectory { get; }

    public void Dispose()
    {
        Directory.Delete(WorkingDirectory, recursive: true);
        GC.SuppressFinalize(this);
    }

    protected async Task<(byte[] Source, ShardMetadata Metadata, string Shards)> EncodeFileAsync(int length = 5000)
    {
        var source = RandomBytes(length, seed: 7010);
        var sourceFile = await WriteFileAsync("source.bin", source);
        var shards = Path.Combine(WorkingDirectory, "shards");
        var metadata = await EncodeAsync(sourceFile, shards);

        return (source, metadata, shards);
    }

    protected static async Task<byte[][]> ReadShardsAsync(string directory, int totalShards)
    {
        var shards = new byte[totalShards][];
        for (var i = 0; i < totalShards; i++)
        {
            shards[i] = await File.ReadAllBytesAsync(Path.Combine(directory, $"shard.{i:D2}"));
        }

        return shards;
    }

    protected static Task<ShardMetadata> EncodeAsync(string sourceFile, string shardDirectory)
        => FileEncoder.EncodeAsync(sourceFile, shardDirectory, DataShards, ParityShards);

    /// <summary>
    /// Changes one byte of a chunk, like a disk that returns wrong data.
    /// </summary>
    protected static async Task DamageChunkAsync(string shardPath, int chunkIndex, int chunkSize)
    {
        var position = ShardHeader.Length + chunkIndex * (chunkSize + SHA256.HashSizeInBytes);
        await FlipByteAsync(shardPath, position);
    }

    protected static async Task FlipByteAsync(string path, int position)
    {
        var bytes = await File.ReadAllBytesAsync(path);
        bytes[position] ^= 0xFF;
        await File.WriteAllBytesAsync(path, bytes);
    }

    protected async Task<string> WriteFileAsync(string fileName, byte[] content)
    {
        var path = Path.Combine(WorkingDirectory, fileName);
        await File.WriteAllBytesAsync(path, content);

        return path;
    }
}
