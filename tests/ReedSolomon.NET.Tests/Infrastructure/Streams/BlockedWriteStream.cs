namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Never finishes a write until it is canceled.
/// </summary>
public sealed class BlockedWriteStream : MemoryStream
{
    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default)
        => await Task.Delay(Timeout.Infinite, cancellationToken);
}
