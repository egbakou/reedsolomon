namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Delivers data for some reads, then blocks until it is canceled.
/// </summary>
public sealed class BlockingAfterNReadsStream(byte[] data, int readsBeforeBlocking) : Stream
{
    private readonly MemoryStream _inner = new(data, writable: false);
    private int _readsIssued;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _readsIssued) > readsBeforeBlocking)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken)
                .ConfigureAwait(false);
        }

        return await _inner
            .ReadAsync(buffer, cancellationToken)
            .ConfigureAwait(false);
    }

    public override int Read(byte[] buffer, int offset, int count)
        => throw new NotSupportedException("Async-only test stream.");

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin)
        => throw new NotSupportedException();

    public override void SetLength(long value)
        => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
        => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
