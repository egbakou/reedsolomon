namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Reports every async read and write to a <see cref="ConcurrencyTracker"/>.
/// </summary>
public sealed class TrackingMemoryStream : MemoryStream
{
    private readonly ConcurrencyTracker _tracker;

    public TrackingMemoryStream(byte[] data, ConcurrencyTracker tracker)
        : base(data, writable: false)
        => _tracker = tracker;

    public TrackingMemoryStream(ConcurrencyTracker tracker)
        => _tracker = tracker;

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await _tracker
            .EnterAsync()
            .ConfigureAwait(false);

        try
        {
            return await base
                .ReadAsync(buffer, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _tracker.Exit();
        }
    }

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        await _tracker
            .EnterAsync()
            .ConfigureAwait(false);

        try
        {
            await base
                .WriteAsync(buffer, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _tracker.Exit();
        }
    }
}
