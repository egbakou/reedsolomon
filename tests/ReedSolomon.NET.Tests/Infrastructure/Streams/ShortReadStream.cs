namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Returns a few bytes per read, as a network stream does.
/// </summary>
public sealed class ShortReadStream(byte[] data, int maxBytesPerRead) : MemoryStream(data, writable: false)
{
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await Task.Yield();

        return await base.ReadAsync(buffer[..Math.Min(buffer.Length, maxBytesPerRead)], cancellationToken);
    }
}
