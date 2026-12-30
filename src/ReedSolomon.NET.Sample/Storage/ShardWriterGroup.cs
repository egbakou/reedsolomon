namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Writes several shard files at the same time.
/// </summary>
internal sealed class ShardWriterGroup : IAsyncDisposable
{
    private readonly int[] _shardIndices;
    private readonly List<ShardWriter> _writers = [];

    public ShardWriterGroup(string directory, int[] shardIndices, int chunkSize)
    {
        _shardIndices = shardIndices;
        try
        {
            foreach (var index in shardIndices)
            {
                var path = ShardDirectory.ShardPath(directory, index);
                _writers.Add(new ShardWriter(path, chunkSize));
            }
        }
        catch
        {
            _writers.ForEach(writer => writer.Dispose());
            throw;
        }
    }

    public IReadOnlyList<Stream> Streams => _writers;

    /// <summary>
    /// Writes the chunks of these shards.
    /// </summary>
    public Task WriteAsync(Stripe stripe, CancellationToken cancellationToken)
        => ForEachWriterAsync(
            async (writer, shardIndex, token) => await writer.WriteAsync(stripe[shardIndex], token),
            cancellationToken);

    /// <summary>
    /// Writes the headers and waits until the files are on the disk.
    /// </summary>
    public Task CompleteAsync(ShardMetadata metadata, CancellationToken cancellationToken)
        => ForEachWriterAsync(
            (writer, shardIndex, token) => writer.CompleteAsync(new ShardHeader(shardIndex, metadata), token),
            cancellationToken);

    public async ValueTask DisposeAsync()
    {
        foreach (var writer in _writers)
        {
            await writer.DisposeAsync();
        }
    }

    private Task ForEachWriterAsync(
        Func<ShardWriter, int, CancellationToken, Task> action,
        CancellationToken cancellationToken)
        => Parallel.ForAsync(
            0,
            _writers.Count,
            cancellationToken,
            async (i, token) => await action(_writers[i], _shardIndices[i], token));
}
