namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Throws from the call itself, not through the returned task.
/// </summary>
public sealed class ThrowingWriteStream : MemoryStream
{
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public IOException Error { get; } = new("Synchronous write failure.");

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        Started.TrySetResult();
        throw Error;
    }
}
