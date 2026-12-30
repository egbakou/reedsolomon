namespace ReedSolomon.NET.Benchmark;

/// <summary>
/// Waits before each read and write, like remote storage.
/// </summary>
/// <remarks>
/// A delay can take longer than requested, about 15 ms on Windows. Compare the results
/// with each other, not with the latency.
/// </remarks>
public sealed class LatencyStream : Stream
{
    private readonly MemoryStream _inner;
    private readonly int _latencyMilliseconds;

    /// <summary>
    /// A stream to read <paramref name="data"/> from.
    /// </summary>
    public LatencyStream(byte[] data, int latencyMilliseconds)
    {
        _inner = new MemoryStream(data, writable: false);
        _latencyMilliseconds = latencyMilliseconds;
    }

    /// <summary>
    /// An empty stream to write to.
    /// </summary>
    public LatencyStream(int latencyMilliseconds)
    {
        _inner = new MemoryStream();
        _latencyMilliseconds = latencyMilliseconds;
    }

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => _inner.CanWrite;
    public override long Length => _inner.Length;

    public override long Position
    {
        get => _inner.Position;
        set => _inner.Position = value;
    }

    public void Reset()
    {
        _inner.Position = 0;
        if (_inner.CanWrite)
        {
            _inner.SetLength(0);
        }
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await Task.Delay(_latencyMilliseconds, cancellationToken)
            .ConfigureAwait(false);

        return await _inner
            .ReadAsync(buffer, cancellationToken)
            .ConfigureAwait(false);
    }

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        await Task.Delay(_latencyMilliseconds, cancellationToken)
            .ConfigureAwait(false);

        await _inner
            .WriteAsync(buffer, cancellationToken)
            .ConfigureAwait(false);
    }

    public override int Read(byte[] buffer, int offset, int count)
        => throw new NotSupportedException("Async-only benchmark stream.");

    public override void Write(byte[] buffer, int offset, int count)
        => throw new NotSupportedException("Async-only benchmark stream.");

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin)
        => throw new NotSupportedException();

    public override void SetLength(long value)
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
