using System.Buffers;
using System.Runtime.ExceptionServices;

namespace ReedSolomon.NET.Internal.Streaming;

/// <summary>
/// Moves one streaming operation through two pooled chunks: while one is
/// processed, the next is read. Memory use depends on the chunk size and the
/// shard count, never on the stream length.
/// </summary>
/// <remarks>
/// A chunk is one array per shard. The arrays come from the shared pool and can
/// be longer than <see cref="ChunkSize"/>.
/// </remarks>
internal sealed class ShardStreamPipeline(
    int totalShards,
    ReedSolomonStreamOptions options,
    CancellationToken cancellationToken)
{
    // Canceled by the first failure, so that a transfer that waits for a slow
    // stream does not hide it from the caller.
    private CancellationTokenSource _stopSource = null!;
    private ExceptionDispatchInfo? _firstFailure;

    public int ChunkSize => options.ChunkSize;

    /// <param name="readAsync">
    /// Fills a chunk and returns the bytes per shard. Less than a full chunk
    /// means the input has ended.
    /// </param>
    /// <param name="processAsync">
    /// Handles a chunk of the given length. Returning false stops the operation.
    /// </param>
    public async Task RunAsync(
        Func<byte[][], ValueTask<int>> readAsync,
        Func<byte[][], int, ValueTask<bool>> processAsync)
    {
        using var stopSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _stopSource = stopSource;

        var currentChunk = RentChunk();
        var nextChunk = RentChunk();
        try
        {
            var shardLength = await readAsync(currentChunk)
                .ConfigureAwait(false);

            while (shardLength > 0)
            {
                var nextRead = shardLength == ChunkSize ? readAsync(nextChunk) : ValueTask.FromResult(0);
                var shouldContinue = false;
                try
                {
                    shouldContinue = await processAsync(currentChunk, shardLength)
                        .ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    RecordFailure(exception);
                    throw;
                }
                finally
                {
                    if (shouldContinue is false)
                    {
                        // The outcome of the read does not matter, only its end does:
                        // its buffer goes back to the pool.
                        await Task.WhenAll(stopSource.CancelAsync(), nextRead.AsTask())
                            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    }
                }

                if (shouldContinue is false)
                {
                    return;
                }

                shardLength = await nextRead.ConfigureAwait(false);
                (currentChunk, nextChunk) = (nextChunk, currentChunk);
            }
        }
        catch when (_firstFailure is not null)
        {
            _firstFailure.Throw();
            throw;
        }
        finally
        {
            ReturnChunk(currentChunk);
            ReturnChunk(nextChunk);
        }
    }

    public ValueTask<int> ReadShardsAsync(IReadOnlyList<Stream?> readers, int[] shardIndices, byte[][] chunk)
        => TransferShardsAsync(
            shardIndices,
            options.MaxConcurrentReads,
            index => FillShardAsync(readers[index]!, chunk[index]).AsTask());

    public async ValueTask WriteShardsAsync(
        IReadOnlyList<Stream?> writers,
        int[] shardIndices,
        byte[][] chunk,
        int length)
        => await TransferShardsAsync(
            shardIndices,
            options.MaxConcurrentWrites,
            index => WriteShardAsync(writers[index]!, chunk[index], length).AsTask())
            .ConfigureAwait(false);

    public async ValueTask<int> WriteShardAsync(Stream writer, byte[] shard, int length)
    {
        try
        {
            await writer
                .WriteAsync(shard.AsMemory(0, length), _stopSource.Token)
                .ConfigureAwait(false);

            return length;
        }
        catch (Exception exception)
        {
            StopAfterFailure(exception);
            throw;
        }
    }

    public async ValueTask<int> FillShardAsync(Stream reader, byte[] shard)
    {
        try
        {
            _stopSource.Token.ThrowIfCancellationRequested();

            var buffer = shard.AsMemory(0, ChunkSize);

            return await reader
                .ReadAtLeastAsync(
                    buffer,
                    minimumBytes: ChunkSize,
                    throwOnEndOfStream: false,
                    _stopSource.Token)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            StopAfterFailure(exception);
            throw;
        }
    }

    private void StopAfterFailure(Exception exception)
    {
        RecordFailure(exception);
        _stopSource.Cancel();
    }

    private void RecordFailure(Exception exception)
    {
        // Report the token that the caller knows, not the linked one.
        if (exception is OperationCanceledException canceled && canceled.CancellationToken == _stopSource.Token)
        {
            exception = new OperationCanceledException(exception.Message, exception, cancellationToken);
        }

        var failure = ExceptionDispatchInfo.Capture(exception);
        Interlocked.CompareExchange(ref _firstFailure, failure, comparand: null);
    }

    // transferShardAsync must report failures through the returned task, never by
    // throwing, or the transfers already started would be abandoned.
    private async ValueTask<int> TransferShardsAsync(
        int[] shardIndices,
        int maxConcurrency,
        Func<int, Task<int>> transferShardAsync)
    {
        int? commonLength = null;
        var pendingTransfers = new Task<int>[Math.Min(maxConcurrency, shardIndices.Length)];
        for (var batchStart = 0; batchStart < shardIndices.Length; batchStart += pendingTransfers.Length)
        {
            var batchSize = Math.Min(pendingTransfers.Length, shardIndices.Length - batchStart);
            for (var i = 0; i < batchSize; i++)
            {
                pendingTransfers[i] = transferShardAsync(shardIndices[batchStart + i]);
            }

            // Await all of them before reporting a failure. The buffers go back
            // to the pool afterward, and a transfer still running would then
            // touch memory that belongs to someone else.
            ExceptionDispatchInfo? failure = null;
            for (var i = 0; i < batchSize; i++)
            {
                try
                {
                    var length = await pendingTransfers[i].ConfigureAwait(false);
                    commonLength ??= length;
                    if (length != commonLength)
                    {
                        var mismatch = new InvalidDataException(
                            $"Shard {shardIndices[batchStart + i]} returned {length} bytes; expected {commonLength}.");
                        StopAfterFailure(mismatch);
                        throw mismatch;
                    }
                }
                catch (Exception exception)
                {
                    failure ??= ExceptionDispatchInfo.Capture(exception);
                }
            }

            failure?.Throw();
        }

        return commonLength ?? 0;
    }

    private byte[][] RentChunk()
    {
        var chunk = new byte[totalShards][];
        for (var i = 0; i < chunk.Length; i++)
        {
            chunk[i] = ArrayPool<byte>.Shared.Rent(ChunkSize);
        }

        return chunk;
    }

    private static void ReturnChunk(byte[][] chunk)
    {
        foreach (var shard in chunk)
        {
            ArrayPool<byte>.Shared.Return(shard, clearArray: true);
        }
    }
}
