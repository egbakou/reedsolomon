namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Ignores the token, so the codec has to check it.
/// </summary>
public sealed class TokenIgnoringStream(byte[] data, Action onRead) : MemoryStream(data, writable: false)
{
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        onRead();

        return base.ReadAsync(buffer, CancellationToken.None);
    }
}
