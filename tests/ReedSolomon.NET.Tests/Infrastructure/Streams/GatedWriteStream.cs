namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Holds its writes until it is released, and ignores the token.
/// </summary>
public sealed class GatedWriteStream : MemoryStream
{
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public ReadOnlyMemory<byte> Buffer { get; private set; }

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        Buffer = buffer;
        await Release.Task;

        // The other writer's failure cancels the token. This one stands for a
        // stream that ignores it, which the codec has to wait for.
        await base.WriteAsync(buffer, CancellationToken.None);
        Finished.TrySetResult();
    }
}
