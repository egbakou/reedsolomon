using System.Runtime.CompilerServices;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Reads a shard set stripe by stripe. It reads the next stripe while the caller works on
/// the current one.
/// </summary>
internal sealed class StripeReader(ShardMetadata metadata, IReadOnlyList<ShardReader?> shards)
{
    // Checking the SHA-256 takes longer than reading from a fast disk.
    private const int ConcurrentChunks = 8;

    // Kept for the next call, because they can hold more than 100 MB.
    private readonly Stripe _firstStripe = new(metadata.TotalShards);
    private readonly Stripe _secondStripe = new(metadata.TotalShards);

    /// <remarks>
    /// Finish reading before the next call, which uses the same memory.
    /// </remarks>
    /// <param name="stripeCount">How many stripes to read.</param>
    /// <param name="wantedChunks">
    /// How many good chunks to read of each stripe, starting with the data. A stripe has
    /// fewer when too many are lost.
    /// </param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <returns>The stripes in order. Each one is valid until the next one is requested.</returns>
    public async IAsyncEnumerable<Stripe> ReadAsync(
        long stripeCount,
        int wantedChunks,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (stripeCount == 0)
        {
            yield break;
        }

        var spare = _secondStripe;
        var reading = ReadStripeAsync(_firstStripe, stripeIndex: 0, wantedChunks, cancellationToken);
        try
        {
            for (long nextIndex = 1; nextIndex < stripeCount; nextIndex++)
            {
                var stripe = await reading;
                reading = ReadStripeAsync(spare, nextIndex, wantedChunks, cancellationToken);

                yield return stripe;

                spare = stripe;
            }

            yield return await reading;
        }
        finally
        {
            // The caller may stop early, and then closes the files that this read uses.
            await ((Task)reading).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task<Stripe> ReadStripeAsync(
        Stripe stripe,
        long stripeIndex,
        int wantedChunks,
        CancellationToken cancellationToken)
    {
        stripe.Reset(metadata.GetChunkLength(stripeIndex));
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = ConcurrentChunks,
            CancellationToken = cancellationToken,
        };

        // Each round replaces the chunks that were lost in the round before.
        var firstShard = 0;
        while (firstShard < shards.Count && stripe.GoodChunks < wantedChunks)
        {
            var missingChunks = wantedChunks - stripe.GoodChunks;
            var endShard = Math.Min(firstShard + missingChunks, shards.Count);
            await Parallel.ForAsync(
                firstShard,
                endShard,
                options,
                async (shardIndex, token) => await ReadChunkAsync(stripe, stripeIndex, shardIndex, token));

            firstShard = endShard;
        }

        return stripe;
    }

    private async Task ReadChunkAsync(
        Stripe stripe,
        long stripeIndex,
        int shardIndex,
        CancellationToken cancellationToken)
    {
        if (shards[shardIndex] is not { } shard)
        {
            return;
        }

        var isGood = await shard.TryReadChunkAsync(
            stripe.GetBuffer(shardIndex),
            stripeIndex,
            metadata.ChunkSize,
            cancellationToken);
        if (isGood)
        {
            stripe.MarkGood(shardIndex);
        }
    }
}
