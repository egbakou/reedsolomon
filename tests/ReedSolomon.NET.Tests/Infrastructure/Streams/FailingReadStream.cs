namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Delivers data for some reads, then fails.
/// </summary>
public sealed class FailingReadStream(byte[] data, int readsBeforeFailing) : MemoryStream(data, writable: false)
{
    private int _readCount;

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        => _readCount++ < readsBeforeFailing
            ? base.ReadAsync(buffer, cancellationToken)
            : ValueTask.FromException<int>(new IOException("Simulated shard-reader failure."));
}
