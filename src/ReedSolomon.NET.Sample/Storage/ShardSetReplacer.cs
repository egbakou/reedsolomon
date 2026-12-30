namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Moves a complete shard set into a directory. The files it replaces are set aside
/// first and put back when a move fails, for example because one is in use.
/// </summary>
internal sealed class ShardSetReplacer
{
    private readonly string _newDirectory;
    private readonly string _shardDirectory;
    private readonly string _previousDirectory;
    private readonly Stack<(string From, string To)> _moves = new();

    private ShardSetReplacer(string newDirectory, string shardDirectory)
    {
        _newDirectory = newDirectory;
        _shardDirectory = shardDirectory;
        _previousDirectory = TemporaryFiles.CreateDirectory(shardDirectory);
    }

    public static async Task ReplaceAsync(
        string newDirectory,
        string shardDirectory,
        int totalShards,
        CancellationToken cancellationToken)
    {
        var obsoleteShards = await FindObsoleteShardsAsync(shardDirectory, totalShards, cancellationToken);

        var replacer = new ShardSetReplacer(newDirectory, shardDirectory);
        try
        {
            foreach (var path in obsoleteShards)
            {
                replacer.SetAside(path);
            }

            for (var i = 0; i < totalShards; i++)
            {
                replacer.PutInPlace(shardIndex: i);
            }
        }
        catch (Exception exception)
        {
            replacer.UndoMoves(cause: exception);
            TemporaryFiles.TryDelete(replacer._previousDirectory);
            throw;
        }

        TemporaryFiles.TryDelete(replacer._previousDirectory);
    }

    /// <summary>
    /// Finds the shards that a larger set left behind. Together, they could look like the
    /// set to restore.
    /// </summary>
    private static async Task<List<string>> FindObsoleteShardsAsync(
        string directory,
        int totalShards,
        CancellationToken cancellationToken)
    {
        var obsoleteShards = new List<string>();
        foreach (var (index, path) in ShardDirectory.Enumerate(directory))
        {
            if (index < totalShards)
            {
                continue;
            }

            var file = await OpenedShard.OpenAsync(index, path, cancellationToken);
            file.Reader?.Dispose();
            if (file.State == ShardState.Ok)
            {
                obsoleteShards.Add(path);
            }
        }

        return obsoleteShards;
    }

    private void PutInPlace(int shardIndex)
    {
        var target = ShardDirectory.ShardPath(_shardDirectory, shardIndex);
        if (File.Exists(target))
        {
            SetAside(target);
        }

        var newShard = ShardDirectory.ShardPath(_newDirectory, shardIndex);
        Move(newShard, target);
    }

    private void SetAside(string path)
    {
        var fileName = Path.GetFileName(path);
        try
        {
            Move(path, Path.Combine(_previousDirectory, fileName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Cannot replace '{path}'. It may be in use or protected.", exception);
        }
    }

    private void Move(string from, string to)
    {
        // Without overwrite, a move of a protected file can leave a copy behind on macOS.
        File.Move(from, to, overwrite: true);
        _moves.Push((from, to));
    }

    private void UndoMoves(Exception cause)
    {
        try
        {
            foreach (var (from, to) in _moves)
            {
                File.Move(to, from);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException(
                $"{cause.Message} The previous shards could not all be put back. Look in '{_previousDirectory}'.",
                cause);
        }
    }
}
