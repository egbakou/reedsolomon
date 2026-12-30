using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Sample.Workflows;

/// <summary>
/// Reads a whole shard set to find out which shards are good. The codec cannot tell which
/// shard is corrupt, so each chunk is compared with its SHA-256.
/// </summary>
public static class ShardInspector
{
    public static async Task<InspectionReport> InspectAsync(
        string shardDirectory,
        CancellationToken cancellationToken = default)
    {
        using var set = await ShardSet.OpenAsync(shardDirectory, cancellationToken);

        return await InspectAsync(set, cancellationToken);
    }

    internal static async Task<InspectionReport> InspectAsync(ShardSet set, CancellationToken cancellationToken)
    {
        var metadata = set.Metadata;
        var codec = new ReedSolomonCodec(metadata.DataShards, metadata.ParityShards);
        ShardState[] states = [.. set.States];
        var damagedChunks = new long[metadata.TotalShards];
        long inconsistentStripes = 0;

        // Without enough files, reading them cannot change the result.
        if (set.HasEnoughShards is false)
        {
            return new InspectionReport(
                metadata,
                states,
                damagedChunks,
                UnrecoverableStripes: Math.Max(metadata.StripeCount, 1),
                InconsistentStripes: 0);
        }

        // The stripes that no file contains are lost, so there is nothing to read.
        var unrecoverableStripes = metadata.StripeCount - set.StoredStripes;

        await foreach (var stripe in set.ReadStripesAsync(wantedChunks: metadata.TotalShards, cancellationToken))
        {
            CountDamagedChunks(stripe, set, damagedChunks);

            if (stripe.GoodChunks < metadata.DataShards)
            {
                unrecoverableStripes++;
                continue;
            }

            stripe.Rebuild(codec, metadata.TotalShards);
            if (stripe.Verify(codec) is false)
            {
                inconsistentStripes++;
            }
        }

        for (var i = 0; i < states.Length; i++)
        {
            if (damagedChunks[i] > 0)
            {
                states[i] = ShardState.Corrupt;
            }
        }

        return new InspectionReport(
            metadata,
            states,
            damagedChunks,
            unrecoverableStripes,
            inconsistentStripes);
    }

    private static void CountDamagedChunks(Stripe stripe, ShardSet set, long[] damagedChunks)
    {
        for (var i = 0; i < damagedChunks.Length; i++)
        {
            if (set.HasChunksOf(i) && stripe[i].Length == 0)
            {
                damagedChunks[i]++;
            }
        }
    }
}
