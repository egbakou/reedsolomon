using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Reads the chunks of a shard file that <see cref="ShardWriter"/> wrote, and checks them.
/// </summary>
internal sealed class ShardReader(SafeFileHandle file) : IDisposable
{
    /// <exception cref="InvalidDataException">The header is damaged.</exception>
    public async Task<ShardHeader> ReadHeaderAsync(CancellationToken cancellationToken)
    {
        var bytes = new byte[ShardHeader.Length];
        if (await TryFillAsync(bytes, fileOffset: 0, cancellationToken) is false)
        {
            throw new InvalidDataException("The file is too short for a shard.");
        }

        return ShardHeader.Parse(bytes);
    }

    /// <returns>False when the chunk is cut off, cannot be read, or has the wrong checksum.</returns>
    public async Task<bool> TryReadChunkAsync(
        byte[] chunk,
        long chunkIndex,
        int chunkSize,
        CancellationToken cancellationToken)
    {
        var offset = ShardHeader.Length + chunkIndex * (chunkSize + SHA256.HashSizeInBytes);
        var checksum = new byte[SHA256.HashSizeInBytes];
        try
        {
            var isComplete = await TryFillAsync(chunk, offset, cancellationToken)
                && await TryFillAsync(checksum, offset + chunk.Length, cancellationToken);

            return isComplete && Hashing.Matches(chunk, checksum);
        }
        catch (IOException)
        {
            // A bad place on the disk costs this chunk, not the whole shard.
            return false;
        }
    }

    /// <summary>
    /// How many chunks the file has, including a last one that is cut off.
    /// </summary>
    public long CountChunks(int chunkSize)
    {
        var chunkLength = chunkSize + SHA256.HashSizeInBytes;
        var chunksLength = Math.Max(RandomAccess.GetLength(file) - ShardHeader.Length, 0);

        return (chunksLength + chunkLength - 1) / chunkLength;
    }

    public void Dispose()
        => file.Dispose();

    private async Task<bool> TryFillAsync(Memory<byte> buffer, long fileOffset, CancellationToken cancellationToken)
    {
        while (buffer.IsEmpty is false)
        {
            var read = await RandomAccess.ReadAsync(file, buffer, fileOffset, cancellationToken);
            if (read == 0)
            {
                return false;
            }

            buffer = buffer[read..];
            fileOffset += read;
        }

        return true;
    }
}
