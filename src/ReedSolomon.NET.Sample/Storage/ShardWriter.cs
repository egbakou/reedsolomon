using System.Security.Cryptography;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Writes a shard file: the header, then each chunk followed by its SHA-256.
/// </summary>
internal sealed class ShardWriter : Stream
{
    private readonly FileStream _file;
    private readonly int _chunkSize;
    private readonly IncrementalHash _chunkHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private readonly byte[] _checksum = new byte[SHA256.HashSizeInBytes];
    private int _writtenOfChunk;

    public ShardWriter(string path, int chunkSize)
    {
        _file = File.Create(path);
        _file.Position = ShardHeader.Length;
        _chunkSize = chunkSize;
    }

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        while (buffer.IsEmpty is false)
        {
            var length = Math.Min(buffer.Length, _chunkSize - _writtenOfChunk);
            var part = buffer[..length];
            await WriteAndHashAsync(part, cancellationToken);
            _writtenOfChunk += length;

            if (_writtenOfChunk == _chunkSize)
            {
                await FinishChunkAsync(cancellationToken);
            }

            buffer = buffer[length..];
        }
    }

    /// <summary>
    /// Writes the header, which is known only after all the data, and waits until the
    /// file is on the disk.
    /// </summary>
    public async Task CompleteAsync(ShardHeader header, CancellationToken cancellationToken)
    {
        if (_writtenOfChunk > 0)
        {
            await FinishChunkAsync(cancellationToken);
        }

        _file.Position = 0;
        await _file.WriteAsync(header.ToBytes(), cancellationToken);
        TemporaryFiles.FlushToDisk(_file);
    }

    private async Task WriteAndHashAsync(ReadOnlyMemory<byte> part, CancellationToken cancellationToken)
    {
        // Not on this thread: the codec starts the writes of all shards from it, one after the other.
        var hashing = Task.Run(() => _chunkHash.AppendData(part.Span), CancellationToken.None);
        try
        {
            await _file.WriteAsync(part, cancellationToken);
        }
        finally
        {
            // The caller reuses this memory.
            await hashing;
        }
    }

    private async Task FinishChunkAsync(CancellationToken cancellationToken)
    {
        _chunkHash.GetHashAndReset(_checksum);
        await _file.WriteAsync(_checksum, cancellationToken);
        _writtenOfChunk = 0;
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => WriteAsync(buffer.AsMemory(offset, count), cancellationToken)
            .AsTask();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _file.Dispose();
            _chunkHash.Dispose();
        }

        base.Dispose(disposing);
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
        => _file.Flush();

    public override void Write(byte[] buffer, int offset, int count)
        => throw new NotSupportedException();

    public override int Read(byte[] buffer, int offset, int count)
        => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin)
        => throw new NotSupportedException();

    public override void SetLength(long value)
        => throw new NotSupportedException();
}
