using System.Security.Cryptography;
using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Workflows;

/// <summary>
/// Takes the data of the original out of the stripes, and checks its SHA-256 at the end.
/// </summary>
internal sealed class RestoredData(ShardMetadata metadata) : IDisposable
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private long _remainingLength = metadata.OriginalLength;

    /// <summary>
    /// Hashes the data of the next stripe while <paramref name="write"/> runs.
    /// </summary>
    public async Task ProcessAsync(Stripe stripe, Func<ReadOnlyMemory<byte>[], Task> write)
    {
        var data = TakeData(stripe);
        var hashing = Task.Run(() => Array.ForEach(data, part => _hash.AppendData(part.Span)));
        try
        {
            await write(data);
        }
        finally
        {
            // The next stripe reuses this memory.
            await hashing;
        }
    }

    /// <summary>
    /// Returns the SHA-256 of all the data, after the last stripe.
    /// </summary>
    public string GetSha256()
        => Convert.ToHexString(_hash.GetHashAndReset());

    /// <exception cref="InvalidDataException">The stripe has too few good chunks.</exception>
    public void ThrowIfNotRecoverable(int goodChunks)
    {
        if (goodChunks < metadata.DataShards)
        {
            var position = metadata.OriginalLength - _remainingLength;
            throw new InvalidDataException(
                $"Too much damage at byte {position} of the original: only {goodChunks} of the "
                + $"{metadata.DataShards} chunks that are needed are good.");
        }
    }

    /// <exception cref="InvalidDataException">The shards end before the data.</exception>
    public void ThrowIfIncomplete()
    {
        if (_remainingLength > 0)
        {
            ThrowIfNotRecoverable(goodChunks: 0);
        }
    }

    public void Dispose()
        => _hash.Dispose();

    /// <summary>
    /// The data chunks, without the zeros that pad the end of the last stripe.
    /// </summary>
    private ReadOnlyMemory<byte>[] TakeData(Stripe stripe)
    {
        var data = new ReadOnlyMemory<byte>[metadata.DataShards];
        for (var i = 0; i < data.Length; i++)
        {
            var length = (int)Math.Min(stripe[i].Length, _remainingLength);
            data[i] = stripe[i].AsMemory(0, length);
            _remainingLength -= length;
        }

        return data;
    }
}
