using System.Diagnostics;
using ReedSolomon.NET.Sample.Storage;
using ReedSolomon.NET.Sample.Workflows;

namespace ReedSolomon.NET.Sample.Demos;

/// <summary>
/// Encodes a file, deletes some of its shards, and restores it from the others.
/// </summary>
public static class StreamingRoundTrip
{
    private const int DemoFileSeed = 0xC0FFEE;

    public static async Task<RoundTripResult> RunAsync(
        string sourcePath,
        string workingDirectory,
        int dataShards,
        int parityShards,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var metadata = await FileEncoder.EncodeAsync(
            sourceFile: sourcePath,
            shardDirectory: workingDirectory,
            dataShards,
            parityShards,
            cancellationToken: cancellationToken);

        var encodeTime = stopwatch.Elapsed;

        var droppedShards = PickDroppedShards(dataShards, parityShards);
        foreach (var index in droppedShards)
        {
            File.Delete(ShardDirectory.ShardPath(workingDirectory, index));
        }

        var reconstructedPath = Path.Combine(workingDirectory, $"reconstructed-{metadata.OriginalFileName}");

        stopwatch.Restart();
        var decoded = await FileDecoder.DecodeAsync(workingDirectory, reconstructedPath, cancellationToken);

        return new RoundTripResult(
            Path.GetFullPath(sourcePath),
            metadata,
            droppedShards,
            encodeTime,
            DecodeTime: stopwatch.Elapsed,
            ReconstructedHash: decoded.RecoveredSha256,
            reconstructedPath);
    }

    public static async Task GenerateRandomFileAsync(
        string destinationPath,
        long lengthInBytes,
        CancellationToken cancellationToken = default)
    {
        var random = new Random(DemoFileSeed);
        var buffer = new byte[1024 * 1024];

        await using var output = File.Create(destinationPath);
        var remainingBytes = lengthInBytes;
        while (remainingBytes > 0)
        {
            random.NextBytes(buffer);

            var chunkLength = (int)Math.Min(buffer.Length, remainingBytes);
            await output.WriteAsync(buffer.AsMemory(0, chunkLength), cancellationToken);
            remainingBytes -= chunkLength;
        }
    }

    private static int[] PickDroppedShards(int dataShards, int parityShards)
    {
        var count = Random.Shared.Next(1, parityShards + 1);
        var indices = Enumerable.Range(0, dataShards + parityShards)
            .ToArray();
        Random.Shared.Shuffle(indices);

        return indices
            .Take(count)
            .Order()
            .ToArray();
    }
}
