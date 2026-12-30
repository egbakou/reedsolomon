namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Holds its second read until it is released, and ignores the token.
/// </summary>
public sealed class GatedSecondReadStream(byte[] data) : MemoryStream(data, writable: false)
{
    private int _readCount;

    public TaskCompletionSource SecondReadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (++_readCount == 2)
        {
            SecondReadStarted.TrySetResult();
            await Release.Task;
        }

        return await base.ReadAsync(buffer, CancellationToken.None);
    }
}
