namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// The chunks that all shards have at one position. They were encoded together, so
/// enough good ones restore the others.
/// </summary>
internal sealed class Stripe(int totalShards)
{
    private readonly byte[][] _buffers = CreateEmptyChunks(totalShards);
    private readonly byte[][] _chunks = CreateEmptyChunks(totalShards);
    private int _chunkLength;

    public int GoodChunks => _chunks.Count(chunk => chunk.Length > 0);

    /// <summary>
    /// The chunk of a shard, or an empty array when it is lost or was not read.
    /// </summary>
    public byte[] this[int shardIndex] => _chunks[shardIndex];

    /// <summary>
    /// Forgets the chunks, so that the same memory can hold those of another position.
    /// </summary>
    public void Reset(int chunkLength)
    {
        Array.Fill(_chunks, []);
        _chunkLength = chunkLength;
    }

    /// <summary>
    /// Returns the memory for a chunk. It counts as lost until <see cref="MarkGood"/> is called.
    /// </summary>
    public byte[] GetBuffer(int shardIndex)
    {
        if (_buffers[shardIndex].Length != _chunkLength)
        {
            _buffers[shardIndex] = new byte[_chunkLength];
        }

        return _buffers[shardIndex];
    }

    public void MarkGood(int shardIndex)
        => _chunks[shardIndex] = _buffers[shardIndex];

    /// <summary>
    /// Rebuilds the lost chunks of the first shards.
    /// </summary>
    /// <returns>How many chunks it rebuilt.</returns>
    public int Rebuild(ReedSolomonCodec codec, int shardCount)
    {
        var lostShards = Enumerable.Range(0, shardCount)
            .Where(index => _chunks[index].Length == 0)
            .ToArray();
        if (lostShards.Length == 0)
        {
            return 0;
        }

        var rebuilt = CreateEmptyChunks(totalShards);
        foreach (var index in lostShards)
        {
            rebuilt[index] = GetBuffer(index);
        }

        codec.Reconstruct(_chunks, rebuilt);

        foreach (var index in lostShards)
        {
            MarkGood(index);
        }

        return lostShards.Length;
    }

    /// <summary>
    /// Checks that the parity matches the data. No chunk may be lost.
    /// </summary>
    public bool Verify(ReedSolomonCodec codec)
        => codec.Verify(_chunks);

    private static byte[][] CreateEmptyChunks(int count)
    {
        var chunks = new byte[count][];
        Array.Fill(chunks, []);

        return chunks;
    }
}
