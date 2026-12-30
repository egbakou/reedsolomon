using System.Security.Cryptography;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Read-only pass-through stream that computes the SHA-256 of everything read and
/// reports the running byte count - so encoding can hash and drive a progress bar
/// in a single pass over the source.
/// </summary>
internal sealed class HashingReadStream(Stream inner, Action<long>? onBytesRead = null) : Stream
{
    private readonly IncrementalHash _sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private long _bytesRead;
    private string? _hex;

    /// <summary>
    /// Hex SHA-256 of everything read so far (finalized once, then cached).
    /// </summary>
    public string Sha256Hex => _hex ??= Convert.ToHexString(_sha256.GetHashAndReset());

    public override int Read(Span<byte> buffer)
    {
        var read = inner.Read(buffer);
        Observe(buffer[..read]);

        return read;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadAsync(buffer, cancellationToken);
        Observe(buffer.Span[..read]);

        return read;
    }

    public override int Read(byte[] buffer, int offset, int count)
        => Read(buffer.AsSpan(offset, count));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => ReadAsync(buffer.AsMemory(offset, count), cancellationToken)
            .AsTask();

    private void Observe(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            return;
        }

        _sha256.AppendData(data);
        _bytesRead += data.Length;
        onBytesRead?.Invoke(_bytesRead);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sha256.Dispose();
        }

        base.Dispose(disposing);
    }

    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => inner.Length;
    public override long Position { get => inner.Position; set => inner.Position = value; }

    public override void Flush()
        => inner.Flush();

    public override long Seek(long offset, SeekOrigin origin)
        => inner.Seek(offset, origin);

    public override void SetLength(long value)
        => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
        => throw new NotSupportedException();
}
