namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// The open shard files of a directory that belong to the same encoded file.
/// </summary>
public sealed class ShardSet : IDisposable
{
    private readonly ShardReader?[] _shards;
    private readonly StripeReader _stripeReader;

    private ShardSet(ShardMetadata metadata)
    {
        Metadata = metadata;
        States = new ShardState[metadata.TotalShards];
        Array.Fill(States, ShardState.Missing);
        _shards = new ShardReader?[metadata.TotalShards];
        _stripeReader = new StripeReader(metadata, _shards);
    }

    public ShardMetadata Metadata { get; }

    /// <summary>
    /// The state of each file, from its header only. A shard that is
    /// <see cref="ShardState.Ok"/> can still have damaged chunks, and one that is
    /// <see cref="ShardState.Corrupt"/> can have good ones.
    /// </summary>
    public ShardState[] States { get; }

    /// <summary>
    /// How many stripes the files contain. It is less than the metadata says when all
    /// files are cut off.
    /// </summary>
    internal long StoredStripes
    {
        get
        {
            var longestShard = _shards.Max(shard => shard?.CountChunks(Metadata.ChunkSize) ?? 0);

            return Math.Min(longestShard, Metadata.StripeCount);
        }
    }

    private int UsableShards => _shards.Count(shard => shard is not null);

    /// <exception cref="InvalidDataException">The directory has no shard with a good header.</exception>
    public static async Task<ShardSet> OpenAsync(string directory, CancellationToken cancellationToken = default)
    {
        var files = new List<OpenedShard>();
        ShardSet? set = null;
        try
        {
            foreach (var (index, path) in ShardDirectory.Enumerate(directory))
            {
                var file = await OpenedShard.OpenAsync(index, path, cancellationToken);
                files.Add(file);
            }

            var metadata = FindMetadata(directory, files);
            set = new ShardSet(metadata);
            foreach (var file in files.Where(file => file.Index < metadata.TotalShards))
            {
                set.Add(file);
            }

            return set;
        }
        finally
        {
            foreach (var file in files.Where(file => set is null || set.Uses(file) is false))
            {
                file.Reader?.Dispose();
            }
        }
    }

    /// <exception cref="InvalidOperationException">Too many shards are lost.</exception>
    internal void ThrowIfNotRecoverable()
    {
        if (HasEnoughShards is false)
        {
            throw new InvalidOperationException(
                $"Only {UsableShards} usable shards (need {Metadata.DataShards}): {DamageSummary.DescribeDamage(States)}.");
        }
    }

    internal bool HasEnoughShards => UsableShards >= Metadata.DataShards;

    /// <summary>
    /// Whether the chunks of a shard can be read. They can still be damaged.
    /// </summary>
    internal bool HasChunksOf(int shardIndex)
        => _shards[shardIndex] is not null;

    internal IAsyncEnumerable<Stripe> ReadStripesAsync(int wantedChunks, CancellationToken cancellationToken)
        => _stripeReader.ReadAsync(StoredStripes, wantedChunks, cancellationToken);

    public void Dispose()
    {
        foreach (var shard in _shards)
        {
            shard?.Dispose();
        }
    }

    private static ShardMetadata FindMetadata(string directory, List<OpenedShard> files)
    {
        if (files.Count == 0)
        {
            throw new InvalidDataException(
                $"No shards in '{directory}'. Encode a file first with the 'encode' command.");
        }

        // Files of another set can be in the directory, for example after a wrong copy.
        var largestSet = files
            .Where(file => file.Set is not null)
            .GroupBy(file => file.Set)
            .MaxBy(set => set.Count());

        return largestSet?.Key
            ?? throw new InvalidDataException(
                $"None of the {files.Count} shards in '{directory}' has a header that can be read.");
    }

    private void Add(OpenedShard file)
    {
        var belongsToAnotherSet = file.Set is not null && file.Set != Metadata;
        if (belongsToAnotherSet)
        {
            States[file.Index] = ShardState.Corrupt;

            return;
        }

        States[file.Index] = file.State;
        _shards[file.Index] = file.Reader;
    }

    private bool Uses(OpenedShard file)
        => file.Reader is not null && _shards.Contains(file.Reader);
}
